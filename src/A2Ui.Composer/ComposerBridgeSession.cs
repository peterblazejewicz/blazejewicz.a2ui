using System.Buffers;
using System.Text;
using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Coordinates the A2UI Composer iframe bridge protocol over an <see cref="IComposerBridgeTransport"/>
/// and a <see cref="SurfaceManager"/>.
/// </summary>
public sealed partial class ComposerBridgeSession(
    SurfaceManager surfaceManager,
    IComposerBridgeTransport transport,
    IOptions<A2UiComposerOptions> options,
    ILogger<ComposerBridgeSession>? logger = null
) : IAsyncDisposable
{
    private readonly SurfaceManager _surfaceManager = surfaceManager ?? throw new ArgumentNullException(nameof(surfaceManager));
    private readonly IComposerBridgeTransport _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    private readonly A2UiComposerOptions _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
    private readonly ILogger<ComposerBridgeSession> _logger = logger ?? NullLogger<ComposerBridgeSession>.Instance;
    private readonly HashSet<string> _activeSurfaceIds = new(StringComparer.Ordinal);
    private readonly List<string> _activeSurfaceOrder = [];

    private bool _started;
    private bool _suppressDataModelEcho;
    private bool _disposed;

    /// <summary>Gets or sets the active theme name (<c>"light"</c> or <c>"dark"</c>).</summary>
    public string CurrentTheme { get; private set; } = options.Value.DefaultTheme;

    /// <summary>
    /// Gets or sets whether <see cref="ComposerMessageTypes.SurfaceResize"/> is emitted automatically
    /// after a successful <see cref="ComposerMessageTypes.RenderA2Ui"/> batch.
    /// UI hosts (Blazor, Avalonia) set this to <see langword="false"/> and call
    /// <see cref="ReportLayoutReadyAsync"/> immediately after the rendered frame commits.
    /// </summary>
    public bool AutoReportResizeOnRender { get; set; } = true;

    /// <summary>Gets the ordered list of currently active surfaces managed by this session.</summary>
    public IReadOnlyList<Surface> GetActiveSurfaces()
    {
        var result = new List<Surface>(this._activeSurfaceOrder.Count);
        foreach (string surfaceId in this._activeSurfaceOrder)
        {
            if (this._surfaceManager.GetSurface(surfaceId) is { } surface)
            {
                result.Add(surface);
            }
        }

        return result;
    }

    /// <summary>Raised when the set of active surfaces changes (created, replaced, or deleted).</summary>
    public event EventHandler? SurfacesChanged;

    /// <summary>Raised after a <see cref="ComposerMessageTypes.RenderA2Ui"/> batch completes.</summary>
    public event EventHandler<ComposerRenderCompletedEventArgs>? RenderCompleted;

    /// <summary>Raised when Composer requests a theme change.</summary>
    public event EventHandler<ComposerThemeChangedEventArgs>? ThemeChanged;

    /// <summary>Raised when Composer requests highlighting a component.</summary>
    public event EventHandler<ComposerHighlightEventArgs>? HighlightRequested;

    /// <summary>
    /// Attaches the inbound message listener and then emits <see cref="ComposerMessageTypes.RendererReady"/>.
    /// Safe to call multiple times; subsequent calls are no-ops.
    /// </summary>
    public async ValueTask StartAsync(CancellationToken cancellationToken = default)
    {
        if (this._disposed || this._started)
        {
            return;
        }

        this._started = true;
        IReadOnlyList<string> allowedOrigins = this._options.GetNormalizedAllowedOrigins();
        await this._transport
            .InitializeAsync(
                allowedOrigins,
                this._options.MaxInboundMessageBytes,
                this.HandleInboundMessageJsonAsync,
                cancellationToken
            )
            .ConfigureAwait(false);

        await this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.RendererReady,
                SupportsRenderId = true,
                SupportsHighlight = this._options.SupportsHighlight ? true : null,
            },
            cancellationToken
        ).ConfigureAwait(false);
    }

    /// <summary>
    /// Parses and dispatches a single inbound JSON message from Composer.
    /// </summary>
    public async ValueTask HandleInboundMessageJsonAsync(string messageJson)
    {
        if (this._disposed || string.IsNullOrWhiteSpace(messageJson))
        {
            return;
        }

        if (Encoding.UTF8.GetByteCount(messageJson) > this._options.MaxInboundMessageBytes)
        {
            ComposerSessionLog.InboundMessageRejectedSize(this._logger, this._options.MaxInboundMessageBytes);
            return;
        }

        ComposerBridgeMessage? message;
        try
        {
            message = JsonSerializer.Deserialize(messageJson, ComposerJsonContext.Default.ComposerBridgeMessage);
        }
        catch (JsonException ex)
        {
            ComposerSessionLog.InboundMessageParseFailed(this._logger, ex);
            return;
        }

        if (message is null || string.IsNullOrWhiteSpace(message.Type))
        {
            return;
        }

        switch (message.Type)
        {
            case ComposerMessageTypes.GetCatalog:
                await this.HandleGetCatalogAsync().ConfigureAwait(false);
                break;

            case ComposerMessageTypes.GetDemos:
                await this.HandleGetDemosAsync().ConfigureAwait(false);
                break;

            case ComposerMessageTypes.GetComponentUsages:
                await this.HandleGetComponentUsagesAsync().ConfigureAwait(false);
                break;

            case ComposerMessageTypes.RenderA2Ui:
                await this.HandleRenderA2UiAsync(message).ConfigureAwait(false);
                break;

            case ComposerMessageTypes.DataModelChange:
                this.HandleInboundDataModelChange(message.Payload);
                break;

            case ComposerMessageTypes.SetTheme:
                await this.HandleSetThemeAsync(message.Payload).ConfigureAwait(false);
                break;

            case ComposerMessageTypes.HighlightComponent:
                this.HandleHighlightComponent(message.Payload);
                break;

            default:
                break;
        }
    }

    /// <summary>
    /// Sends the current root data model snapshot for the edited surface back to Composer.
    /// Suppressed automatically while applying an inbound <see cref="ComposerMessageTypes.DataModelChange"/>.
    /// </summary>
    public async ValueTask NotifyDataModelChangedAsync(
        DataModelChangedEventArgs args,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(args);
        if (this._disposed || this._suppressDataModelEcho)
        {
            return;
        }

        Surface? surface = this._surfaceManager.GetSurface(args.SurfaceId);
        if (surface is null)
        {
            return;
        }

        using var modelDoc = JsonDocument.Parse(surface.DataModel.ToJson());
        JsonElement payload = BuildDataModelChangePayload(args.SurfaceId, modelDoc.RootElement);
        await this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.DataModelChange,
                Payload = payload,
            },
            cancellationToken
        ).ConfigureAwait(false);
    }

    /// <summary>
    /// Serializes a user action using <see cref="A2UiActionSerializer"/> and posts it to Composer
    /// as <see cref="ComposerMessageTypes.SendToServer"/>.
    /// </summary>
    public async ValueTask NotifyUserActionAsync(
        UserActionEventArgs args,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(args);
        if (this._disposed)
        {
            return;
        }

        Surface? surface = this._surfaceManager.GetSurface(args.SurfaceId);
        if (surface is null)
        {
            return;
        }

        string serialized = A2UiActionSerializer.Serialize(args, surface);
        using var doc = JsonDocument.Parse(serialized);
        await this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.SendToServer,
                Payload = doc.RootElement.Clone(),
            },
            cancellationToken
        ).ConfigureAwait(false);
    }

    /// <summary>
    /// Emits <see cref="ComposerMessageTypes.SurfaceResize"/> with <c>contentReady: true</c>
    /// and optional explicit content dimensions.
    /// </summary>
    public ValueTask ReportLayoutReadyAsync(
        int? explicitHeight = null,
        int? explicitWidth = null,
        CancellationToken cancellationToken = default
    )
    {
        if (this._disposed)
        {
            return ValueTask.CompletedTask;
        }

        return this._transport.ReportSurfaceResizeAsync(
            contentReady: true,
            explicitHeight,
            explicitWidth,
            cancellationToken
        );
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return ValueTask.CompletedTask;
        }

        this._disposed = true;
        return this._transport.DisposeAsync();
    }

    /// <summary>
    /// Builds Composer's <c>A2UI_CATALOG</c> payload from an ordered list of schema JSON objects:
    /// empty <c>{}</c> when none are supplied, the schema directly when one is supplied, or
    /// <c>{ ...primary, "catalog": primary, "catalogs": all }</c> when multiple are supplied.
    /// </summary>
    /// <param name="catalogs">Ordered catalog schema JSON objects (primary schema first).</param>
    /// <returns>A cloned <see cref="JsonElement"/> representing the wire payload.</returns>
    public static JsonElement BuildCatalogPayload(IReadOnlyList<JsonElement> catalogs)
    {
        ArgumentNullException.ThrowIfNull(catalogs);

        if (catalogs.Count == 0)
        {
            using var emptyDoc = JsonDocument.Parse("{}");
            return emptyDoc.RootElement.Clone();
        }

        if (catalogs.Count == 1)
        {
            return catalogs[0].Clone();
        }

        JsonElement primary = catalogs[0];
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            if (primary.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in primary.EnumerateObject())
                {
                    if (prop.Name is "catalog" or "catalogs")
                    {
                        continue;
                    }

                    prop.WriteTo(writer);
                }
            }

            writer.WritePropertyName("catalog");
            primary.WriteTo(writer);

            writer.WritePropertyName("catalogs");
            writer.WriteStartArray();
            foreach (JsonElement schema in catalogs)
            {
                schema.WriteTo(writer);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        using var doc = JsonDocument.Parse(buffer.WrittenMemory);
        return doc.RootElement.Clone();
    }

    private ValueTask HandleGetCatalogAsync()
    {
        JsonElement payload = BuildCatalogPayload(this._options.Catalogs.ToArray());
        return this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.A2UiCatalog,
                Payload = payload,
            }
        );
    }

    private async ValueTask HandleGetDemosAsync()
    {
        IReadOnlyList<ComposerDemo> demos = this._options.Demos.ToArray();
        JsonElement payload = JsonSerializer.SerializeToElement(
            demos,
            ComposerJsonContext.Default.IReadOnlyListComposerDemo
        );
        await this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.Demos,
                Payload = payload,
            }
        ).ConfigureAwait(false);
    }

    private async ValueTask HandleGetComponentUsagesAsync()
    {
        IReadOnlyDictionary<string, ComposerComponentUsage> usages =
            new Dictionary<string, ComposerComponentUsage>(this._options.ComponentUsages, StringComparer.Ordinal);
        JsonElement payload = JsonSerializer.SerializeToElement(
            usages,
            ComposerJsonContext.Default.IReadOnlyDictionaryStringComposerComponentUsage
        );
        await this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.ComponentUsages,
                Payload = payload,
            }
        ).ConfigureAwait(false);
    }

    private async ValueTask HandleRenderA2UiAsync(ComposerBridgeMessage message)
    {
        if (message.Payload is not { } payload || payload.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object))
        {
            const string ErrorMessage = "RENDER_A2UI payload must be an array or object.";
            await this.SendRenderErrorAsync(message.RenderId, ErrorMessage).ConfigureAwait(false);
            this.RenderCompleted?.Invoke(this, new ComposerRenderCompletedEventArgs(message.RenderId, succeeded: false, ErrorMessage));
            return;
        }

        var items = new List<JsonElement>();
        if (payload.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in payload.EnumerateArray())
            {
                items.Add(item);
            }
        }
        else
        {
            items.Add(payload);
        }

        bool isStreaming = message.IsStreaming == true;
        bool containsCreateSurface = false;
        foreach (JsonElement item in items)
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("createSurface", out _))
            {
                containsCreateSurface = true;
                break;
            }
        }

        bool surfacesMutated = false;
        if (!isStreaming && containsCreateSurface && this._activeSurfaceOrder.Count > 0)
        {
            foreach (string existingId in this._activeSurfaceOrder.ToArray())
            {
                this._surfaceManager.TryProcess(new A2UiOperation.DeleteSurface { SurfaceId = existingId });
            }

            this._activeSurfaceIds.Clear();
            this._activeSurfaceOrder.Clear();
            surfacesMutated = true;
        }

        foreach (JsonElement item in items)
        {
            A2UiProcessResult result = this._surfaceManager.TryProcess(item);
            if (!result.Succeeded)
            {
                if (surfacesMutated)
                {
                    this.SurfacesChanged?.Invoke(this, EventArgs.Empty);
                }

                string errorMessage = result.Diagnostics.Count > 0
                    ? result.Diagnostics[0].Message
                    : "Failed to process A2UI message.";
                await this.SendRenderErrorAsync(message.RenderId, errorMessage).ConfigureAwait(false);
                this.RenderCompleted?.Invoke(this, new ComposerRenderCompletedEventArgs(message.RenderId, succeeded: false, errorMessage));
                return;
            }

            if (item.ValueKind == JsonValueKind.Object)
            {
                if (
                    item.TryGetProperty("createSurface", out JsonElement cs)
                    && cs.ValueKind == JsonValueKind.Object
                    && cs.TryGetProperty("surfaceId", out JsonElement csId)
                    && csId.GetString() is { Length: > 0 } createdId
                    && this._activeSurfaceIds.Add(createdId)
                )
                {
                    this._activeSurfaceOrder.Add(createdId);
                    surfacesMutated = true;
                }
                else if (
                    item.TryGetProperty("deleteSurface", out JsonElement ds)
                    && ds.ValueKind == JsonValueKind.Object
                    && ds.TryGetProperty("surfaceId", out JsonElement dsId)
                    && dsId.GetString() is { Length: > 0 } deletedId
                    && this._activeSurfaceIds.Remove(deletedId)
                )
                {
                    this._activeSurfaceOrder.Remove(deletedId);
                    surfacesMutated = true;
                }
            }
        }

        if (surfacesMutated)
        {
            this.SurfacesChanged?.Invoke(this, EventArgs.Empty);
        }

        await this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.RenderSuccess,
                RenderId = message.RenderId,
            }
        ).ConfigureAwait(false);

        this.RenderCompleted?.Invoke(this, new ComposerRenderCompletedEventArgs(message.RenderId, succeeded: true));

        if (this.AutoReportResizeOnRender)
        {
            await this.ReportLayoutReadyAsync().ConfigureAwait(false);
        }
    }

    private void HandleInboundDataModelChange(JsonElement? payload)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } root)
        {
            return;
        }

        if (!root.TryGetProperty("updateDataModel", out JsonElement update) || update.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (
            !update.TryGetProperty("surfaceId", out JsonElement surfaceIdProp)
            || surfaceIdProp.ValueKind != JsonValueKind.String
            || surfaceIdProp.GetString() is not { Length: > 0 } surfaceId
        )
        {
            return;
        }

        Surface? surface = this._surfaceManager.GetSurface(surfaceId);
        if (surface is null)
        {
            return;
        }

        string? path = update.TryGetProperty("path", out JsonElement pathProp) && pathProp.ValueKind == JsonValueKind.String
            ? pathProp.GetString()
            : null;
        JsonElement? value = update.TryGetProperty("value", out JsonElement valueProp)
            ? valueProp.Clone()
            : null;
        bool isNullVal = value is null || value.Value.ValueKind == JsonValueKind.Null;
        bool deleteOnNull = surface.Version == A2UiProtocolVersion.V10 && isNullVal && !string.IsNullOrEmpty(path) && path != "/";

        this._suppressDataModelEcho = true;
        try
        {
            this._surfaceManager.TryProcess(
                new A2UiOperation.UpdateDataModel
                {
                    SurfaceId = surfaceId,
                    Path = path,
                    Value = value,
                    DeleteOnNull = deleteOnNull,
                    Version = surface.Version,
                }
            );
        }
        finally
        {
            this._suppressDataModelEcho = false;
        }
    }

    private async ValueTask HandleSetThemeAsync(JsonElement? payload)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } obj)
        {
            return;
        }

        if (!obj.TryGetProperty("theme", out JsonElement themeProp) || themeProp.ValueKind != JsonValueKind.String)
        {
            return;
        }

        string? requested = themeProp.GetString();
        if (requested is not ("light" or "dark"))
        {
            return;
        }

        this.CurrentTheme = requested;
        await this._transport.SetDocumentThemeAsync(requested).ConfigureAwait(false);
        this.ThemeChanged?.Invoke(this, new ComposerThemeChangedEventArgs(requested));
    }

    private void HandleHighlightComponent(JsonElement? payload)
    {
        if (payload is not { ValueKind: JsonValueKind.Object } obj)
        {
            this.HighlightRequested?.Invoke(this, new ComposerHighlightEventArgs(null, null));
            return;
        }

        string? surfaceId = obj.TryGetProperty("surfaceId", out JsonElement s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
        string? componentId = obj.TryGetProperty("componentId", out JsonElement c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
        string? label = obj.TryGetProperty("label", out JsonElement l) && l.ValueKind == JsonValueKind.String ? l.GetString() : null;

        this.HighlightRequested?.Invoke(this, new ComposerHighlightEventArgs(surfaceId, componentId, label));
    }

    private async ValueTask SendRenderErrorAsync(string? renderId, string errorMessage)
    {
        string errorJson = BuildErrorObjectJson(errorMessage);
        using var payloadDoc = JsonDocument.Parse($"{{\"error\":{errorJson}}}");

        await this.PostAsync(
            new ComposerBridgeMessage
            {
                Type = ComposerMessageTypes.RenderError,
                RenderId = renderId,
                Error = errorJson,
                Payload = payloadDoc.RootElement.Clone(),
            }
        ).ConfigureAwait(false);

        await this.ReportLayoutReadyAsync().ConfigureAwait(false);
    }

    private ValueTask PostAsync(ComposerBridgeMessage message, CancellationToken cancellationToken = default)
    {
        string json = JsonSerializer.Serialize(message, ComposerJsonContext.Default.ComposerBridgeMessage);
        return this._transport.PostMessageAsync(json, cancellationToken);
    }

    private static string BuildErrorObjectJson(string message)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("message", message);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static JsonElement BuildDataModelChangePayload(string surfaceId, JsonElement rootValue)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WritePropertyName("updateDataModel");
            writer.WriteStartObject();
            writer.WriteString("surfaceId", surfaceId);
            writer.WritePropertyName("value");
            rootValue.WriteTo(writer);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        using var doc = JsonDocument.Parse(buffer.WrittenMemory);
        return doc.RootElement.Clone();
    }
}

internal static partial class ComposerSessionLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Dropped inbound Composer message exceeding {MaxBytes} byte limit"
    )]
    public static partial void InboundMessageRejectedSize(ILogger logger, int maxBytes);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Failed to deserialize inbound Composer message"
    )]
    public static partial void InboundMessageParseFailed(ILogger logger, Exception exception);
}
