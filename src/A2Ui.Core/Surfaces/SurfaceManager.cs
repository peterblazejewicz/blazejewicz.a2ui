using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Manages the lifecycle of A2UI surfaces and their component trees.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Parse(string)"/>, <see cref="Parse(JsonElement)"/>, and
/// <see cref="Parse(ReadOnlySpan{byte})"/> are stateless and thread-safe for concurrent execution on
/// background or worker threads.
/// </para>
/// <para>
/// Although <see cref="SurfaceManager"/> synchronizes its internal surface registry and fires lifecycle events
/// outside the lock, <see cref="Surface"/> and <see cref="DataModel"/> instances are not thread-safe. In UI hosts,
/// <see cref="Process(A2UiOperation)"/> (and its convenience overloads) as well as all <see cref="Surface"/>
/// and <see cref="DataModel"/> mutations and reads must be serialized onto the owning host/UI thread
/// (for example, Avalonia <c>Dispatcher.UIThread</c> or Blazor <c>InvokeAsync</c>).
/// </para>
/// </remarks>
/// <param name="loggerFactory">Optional logger factory for structured logging.</param>
/// <param name="options">
/// Optional policy controlling how spec-MUST violations are handled. Defaults to
/// strict upstream validation (<see cref="SurfaceManagerOptions.ErrorHandlingMode"/> = <see cref="A2UiErrorHandlingMode.ThrowOnError"/>).
/// </param>
public sealed class SurfaceManager(ILoggerFactory? loggerFactory = null, SurfaceManagerOptions? options = null)
{
    private static readonly string[] s_surfaceIdEnvelopeOps =
    [
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface",
        "callRendererFunction",
    ];

    private readonly Dictionary<string, Surface> _surfaces = [];

    private readonly Lock _lock = new();
    private readonly ILogger<SurfaceManager> _logger = (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<SurfaceManager>();
    private readonly SurfaceManagerOptions _options = options ?? new SurfaceManagerOptions();

    /// <summary>Raised when a new surface is created.</summary>
    public event EventHandler<SurfaceCreatedEventArgs>? SurfaceCreated;

    /// <summary>Raised when a surface is deleted.</summary>
    public event EventHandler<SurfaceDeletedEventArgs>? SurfaceDeleted;

    /// <summary>Raised when components are updated on a surface.</summary>
    public event EventHandler<ComponentsUpdatedEventArgs>? ComponentsUpdated;

    /// <summary>Raised when the data model is updated on a surface.</summary>
    public event EventHandler<DataModelUpdatedEventArgs>? DataModelUpdated;

    /// <summary>Raised when an inbound callRendererFunction message is received.</summary>
    public event EventHandler<A2UiOperation.CallRendererFunction>? CallRendererFunctionReceived;

    /// <summary>Raised when an inbound agentFunctionResponse message is received.</summary>
    public event EventHandler<A2UiOperation.AgentFunctionResponse>? AgentFunctionResponseReceived;

    /// <summary>Raised when a protocol or operational error occurs during message processing.</summary>
    public event EventHandler<RendererToAgentMessage>? ErrorReported;

    /// <summary>Raised with a version-neutral diagnostic when parsing or processing fails.</summary>
    public event EventHandler<A2UiDiagnostic>? DiagnosticReported;

    /// <summary>
    /// Statelessly parses, validates, and adapts a raw JSON envelope string into a version-neutral
    /// <see cref="A2UiOperation"/>. Safe to call concurrently from background worker threads.
    /// </summary>
    /// <param name="json">The raw JSON envelope string.</param>
    /// <returns>The validated, version-neutral <see cref="A2UiOperation"/>.</returns>
    public static A2UiOperation Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var doc = JsonDocument.Parse(json);
        return Parse(doc.RootElement);
    }

    /// <summary>
    /// Statelessly validates and adapts a JSON element envelope into a version-neutral
    /// <see cref="A2UiOperation"/>. Safe to call concurrently from background worker threads.
    /// </summary>
    /// <param name="element">The root JSON element of the envelope.</param>
    /// <returns>The validated, version-neutral <see cref="A2UiOperation"/>.</returns>
    public static A2UiOperation Parse(JsonElement element)
    {
        IVersionAdapter adapter = VersionAdapterFactory.GetAdapter(element);
        return adapter.Adapt(element);
    }

    /// <summary>
    /// Statelessly parses, validates, and adapts a UTF-8 JSON envelope span into a version-neutral
    /// <see cref="A2UiOperation"/>. Safe to call concurrently from background worker threads.
    /// </summary>
    /// <param name="utf8Json">The UTF-8 encoded JSON envelope bytes.</param>
    /// <returns>The validated, version-neutral <see cref="A2UiOperation"/>.</returns>
    public static A2UiOperation Parse(ReadOnlySpan<byte> utf8Json)
    {
        var reader = new Utf8JsonReader(utf8Json);
        using var doc = JsonDocument.ParseValue(ref reader);
        if (reader.Read())
        {
            throw new JsonException("Expected end of JSON after single A2UI envelope.");
        }

        return Parse(doc.RootElement);
    }

    /// <summary>
    /// Attempts to parse, validate, and adapt a raw JSON envelope string into an <see cref="A2UiOperation"/>
    /// without throwing protocol or JSON exceptions.
    /// </summary>
    public static bool TryParse(
        string json,
        [NotNullWhen(true)] out A2UiOperation? operation,
        [NotNullWhen(false)] out A2UiDiagnostic? error
    )
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var doc = JsonDocument.Parse(json);
            return TryParse(doc.RootElement, out operation, out error);
        }
        catch (JsonException ex)
        {
            operation = null;
            error = CreateValidationDiagnostic(ex, "", A2UiProtocolVersion.V10);
            return false;
        }
    }

    /// <summary>
    /// Attempts to validate and adapt a JSON element envelope into an <see cref="A2UiOperation"/>
    /// without throwing protocol or JSON exceptions.
    /// </summary>
    public static bool TryParse(
        JsonElement element,
        [NotNullWhen(true)] out A2UiOperation? operation,
        [NotNullWhen(false)] out A2UiDiagnostic? error
    )
    {
        try
        {
            operation = Parse(element);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is A2UiMessageValidationException or JsonException)
        {
            operation = null;
            error = CreateValidationDiagnostic(ex, element);
            return false;
        }
    }

    /// <summary>
    /// Attempts to parse and process a raw JSON envelope string without throwing protocol or JSON exceptions.
    /// </summary>
    public A2UiProcessResult TryProcess(string json)
    {
        if (!TryParseWithStrictMode(json, this._options.StrictMode, out A2UiOperation? op, out A2UiDiagnostic? error))
        {
            RecordActivityError(Activity.Current, error.Message, error.Cause);
            this.EmitDiagnostic(error);
            return A2UiProcessResult.Fail(error);
        }

        return this.TryProcess(op);
    }

    /// <summary>
    /// Attempts to validate and process a raw JSON element envelope without throwing protocol or JSON exceptions.
    /// </summary>
    public A2UiProcessResult TryProcess(JsonElement element)
    {
        if (!TryParseWithStrictMode(element, this._options.StrictMode, out A2UiOperation? op, out A2UiDiagnostic? error))
        {
            RecordActivityError(Activity.Current, error.Message, error.Cause);
            this.EmitDiagnostic(error);
            return A2UiProcessResult.Fail(error);
        }

        return this.TryProcess(op);
    }

    private static bool TryParseWithStrictMode(
        string json,
        bool strictMode,
        [NotNullWhen(true)] out A2UiOperation? operation,
        [NotNullWhen(false)] out A2UiDiagnostic? error
    )
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            using var doc = JsonDocument.Parse(json);
            return TryParseWithStrictMode(doc.RootElement, strictMode, out operation, out error);
        }
        catch (JsonException ex)
        {
            operation = null;
            error = CreateValidationDiagnostic(ex, "", A2UiProtocolVersion.V10);
            return false;
        }
    }

    private static bool TryParseWithStrictMode(
        JsonElement element,
        bool strictMode,
        [NotNullWhen(true)] out A2UiOperation? operation,
        [NotNullWhen(false)] out A2UiDiagnostic? error
    )
    {
        try
        {
            operation = VersionAdapterFactory.GetAdapter(element, strictMode).Adapt(element);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is A2UiMessageValidationException or JsonException)
        {
            operation = null;
            error = CreateValidationDiagnostic(ex, element);
            return false;
        }
    }

    /// <summary>
    /// Attempts to process an <see cref="A2UiOperation"/> without throwing protocol exceptions.
    /// </summary>
    public A2UiProcessResult TryProcess(A2UiOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return this.DispatchOperation(operation, suppressThrow: true);
    }

    /// <summary>
    /// Processes a v1.0 agent-to-renderer message.
    /// </summary>
    public void Process(AgentToRendererMessage message)
    {
        A2UiOperation op;
        try
        {
            var adapter = (V10VersionAdapter)VersionAdapterFactory.GetAdapter(A2UiProtocol.Version10, this._options.StrictMode);
            op = adapter.Adapt(message);
        }
        catch (A2UiMessageValidationException ex)
        {
            string surfaceId =
                message.CreateSurface?.SurfaceId
                ?? message.UpdateComponents?.SurfaceId
                ?? message.UpdateDataModel?.SurfaceId
                ?? message.DeleteSurface?.SurfaceId
                ?? message.CallRendererFunction?.SurfaceId
                ?? "";
            if (!this.ReportValidationFailure(ex, surfaceId, A2UiProtocolVersion.V10))
            {
                throw;
            }
            return;
        }

        this.Process(op);
    }

    /// <summary>
    /// Processes a raw JSON envelope string, automatically adapting between protocol versions.
    /// </summary>
    public void Process(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            if (!this.ReportValidationFailure(ex, "", A2UiProtocolVersion.V10))
            {
                throw;
            }
            return;
        }

        using (doc)
        {
            this.Process(doc.RootElement);
        }
    }

    /// <summary>
    /// Processes a raw JSON element envelope, automatically adapting between protocol versions.
    /// </summary>
    public void Process(JsonElement element)
    {
        A2UiOperation op;
        try
        {
            op = VersionAdapterFactory.GetAdapter(element, this._options.StrictMode).Adapt(element);
        }
        catch (Exception ex) when (ex is A2UiMessageValidationException or JsonException)
        {
            if (!this.ReportValidationFailure(ex, element))
            {
                throw;
            }
            return;
        }

        this.Process(op);
    }

    /// <summary>
    /// Processes a version-neutral <see cref="A2UiOperation"/>, updating internal state and raising events.
    /// </summary>
    public void Process(A2UiOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        this.DispatchOperation(operation, suppressThrow: false);
    }

    private A2UiProcessResult DispatchOperation(A2UiOperation operation, bool suppressThrow)
    {
        string messageType = GetSpanOperationName(operation);
        string surfaceId = operation.TargetSurfaceId ?? "(surface-independent)";
        SurfaceManagerLog.MessageDispatched(this._logger, messageType, surfaceId);

        using Activity? activity = Diagnostics.Source.StartActivity($"Surface.{messageType}", ActivityKind.Internal);
        activity?.SetTag("a2ui.surface_id", surfaceId);
        activity?.SetTag("a2ui.message_type", messageType);

        using IDisposable? logScope = this._logger.BeginScope(
            new Dictionary<string, object> { ["SurfaceId"] = surfaceId, ["MessageType"] = messageType }
        );

        return this.ExecuteOperationCore(operation, suppressThrow, activity);
    }

    private static string GetSpanOperationName(A2UiOperation operation) =>
        operation switch
        {
            A2UiOperation.CreateSurface => "CreateSurface",
            A2UiOperation.UpdateComponents => "UpdateComponents",
            A2UiOperation.UpdateDataModel => "UpdateDataModel",
            A2UiOperation.DeleteSurface => "DeleteSurface",
            A2UiOperation.CallRendererFunction => "CallRendererFunction",
            A2UiOperation.AgentFunctionResponse => "AgentFunctionResponse",
            _ => operation.OperationType,
        };

    private A2UiProcessResult ExecuteOperationCore(
        A2UiOperation operation,
        bool suppressThrow = false,
        Activity? activity = null
    )
    {
        SurfaceCreatedEventArgs? createdArgs = null;
        SurfaceDeletedEventArgs? deletedArgs = null;
        ComponentsUpdatedEventArgs? componentsArgs = null;
        DataModelUpdatedEventArgs? dataModelArgs = null;
        A2UiDiagnostic? diagnostic = null;
        A2UiMessageValidationException? pendingException = null;
        string createdPrimaryColor = "(default)";
        string createdAgentDisplayName = "(default)";
        string componentsRootId = "(none)";
        string componentsRootType = "(none)";
        int dataModelPathCount = 0;
        string dataModelTopLevelKeys = string.Empty;
        A2UiErrorHandlingMode mode = this._options.ErrorHandlingMode;

        lock (this._lock)
        {
            switch (operation)
            {
                case A2UiOperation.CreateSurface cs:
                    if (this._surfaces.TryGetValue(cs.SurfaceId, out var existingSurface))
                    {
                        SurfaceManagerLog.DuplicateCreate(this._logger, cs.SurfaceId);
                        string msg = $"Duplicate createSurface for surface '{cs.SurfaceId}' — surface already exists.";
                        A2UiProtocolVersion errVersion = existingSurface.Version;
                        diagnostic = new A2UiDiagnostic
                        {
                            Code = A2UiErrorCodes.IntegrityError,
                            SurfaceId = cs.SurfaceId,
                            Message = msg,
                            Version = errVersion,
                        };
                        if (mode != A2UiErrorHandlingMode.ReportOnly
                            && (mode == A2UiErrorHandlingMode.ThrowOnError || cs.EnforceUniqueness))
                        {
                            pendingException = new A2UiMessageValidationException(msg);
                        }
                        break;
                    }

                    if (
                        this._options.RegisteredCatalogIds is { } regCats
                        && !string.IsNullOrEmpty(cs.CatalogId)
                        && !regCats.Contains(cs.CatalogId)
                    )
                    {
                        string msg = $"Catalog not found: '{cs.CatalogId}' for surface '{cs.SurfaceId}'.";
                        diagnostic = new A2UiDiagnostic
                        {
                            Code = A2UiErrorCodes.CatalogNotFound,
                            SurfaceId = cs.SurfaceId,
                            Message = msg,
                            Version = cs.Version,
                        };
                        if (mode != A2UiErrorHandlingMode.ReportOnly)
                        {
                            pendingException = new A2UiMessageValidationException(msg);
                        }
                        break;
                    }

                    var surface = new Surface(cs.SurfaceId, cs.CatalogId)
                    {
                        Theme = cs.Theme,
                        SendDataModel = cs.SendDataModel,
                        Metadata = cs.Metadata,
                        SupportedCatalogIds = cs.SupportedCatalogIds,
                        Version = cs.Version,
                    };
                    if (cs.DataModel is { } dm)
                    {
                        surface.DataModel.SetSnapshot(dm);
                    }
                    if (cs.Components is { } comps && comps.Count > 0)
                    {
                        if (surface.ComponentConstraints?.Count > 0)
                        {
                            var errors = CompositionValidator.Validate(
                                cs.SurfaceId,
                                comps,
                                surface.ComponentConstraints
                            );
                            if (errors.Count > 0)
                            {
                                string msg =
                                    $"Composition validation failed for surface '{cs.SurfaceId}': {errors[0].Message}";
                                diagnostic = new A2UiDiagnostic
                                {
                                    Code = errors[0].Code,
                                    SurfaceId = cs.SurfaceId,
                                    Message = msg,
                                    Path = errors[0].Path,
                                    Version = cs.Version,
                                };
                                if (mode != A2UiErrorHandlingMode.ReportOnly)
                                {
                                    pendingException = new A2UiMessageValidationException(msg);
                                }
                                break;
                            }
                        }

                        surface.UpdateComponents(comps);
                    }
                    this._surfaces[cs.SurfaceId] = surface;
                    Diagnostics.ActiveSurfaces.Add(1);
                    createdArgs = new(surface);
                    (createdPrimaryColor, createdAgentDisplayName) = ExtractThemeFields(surface.Theme);
                    break;

                case A2UiOperation.DeleteSurface ds:
                    deletedArgs = this.HandleDelete(ds);
                    break;

                case A2UiOperation.UpdateComponents uc:
                    componentsArgs = this.HandleUpdateComponents(uc, out diagnostic, out pendingException);
                    if (
                        componentsArgs is not null
                        && componentsArgs.Surface.Components.TryGetValue("root", out var root)
                    )
                    {
                        componentsRootId = root.Id;
                        componentsRootType = root.Component;
                    }
                    break;

                case A2UiOperation.UpdateDataModel ud:
                    dataModelPathCount =
                        ud.Path?.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries).Length ?? 0;
                    if (!this._surfaces.TryGetValue(ud.SurfaceId, out var s))
                    {
                        SurfaceManagerLog.UnknownSurfaceOp(this._logger, "updateDataModel", ud.SurfaceId);
                        string msg = $"updateDataModel references unknown surface '{ud.SurfaceId}'.";
                        diagnostic = new A2UiDiagnostic
                        {
                            Code = A2UiErrorCodes.IntegrityError,
                            SurfaceId = ud.SurfaceId,
                            Message = msg,
                            Version = ud.Version,
                        };
                        if (mode == A2UiErrorHandlingMode.ThrowOnError)
                        {
                            pendingException = new A2UiMessageValidationException(msg);
                        }
                        break;
                    }
                    try
                    {
                        s.DataModel.Apply(ud.Path, ud.Value, deleteOnNull: ud.DeleteOnNull);
                    }
                    catch (Exception ex) when (ex is JsonException or FormatException)
                    {
                        SurfaceManagerLog.DataModelApplyFailed(this._logger, ud.SurfaceId, ud.Path ?? "/", ex.Message);
                        string msg =
                            $"updateDataModel for surface '{ud.SurfaceId}' failed at path '{ud.Path ?? "/"}': {ex.Message}";
                        A2UiProtocolVersion errVersion = s.Version;
                        diagnostic = new A2UiDiagnostic
                        {
                            Code = A2UiErrorCodes.DataError,
                            SurfaceId = ud.SurfaceId,
                            Message = msg,
                            Path = ud.Path,
                            Version = errVersion,
                            Cause = ex,
                        };
                        if (mode == A2UiErrorHandlingMode.ThrowOnError)
                        {
                            pendingException = new A2UiMessageValidationException(msg, ex);
                        }
                        break;
                    }
                    dataModelArgs = new(s, ud.Path is null or "" or "/" ? null : ud.Path);
                    dataModelTopLevelKeys = string.Join(",", s.DataModel.TopLevelKeys);
                    break;

                case A2UiOperation.CallRendererFunction:
                    break;

                case A2UiOperation.AgentFunctionResponse:
                    break;
            }
        }

        Diagnostics.SurfaceOperations.Add(
            1,
            new KeyValuePair<string, object?>("a2ui.operation.type", operation.OperationType),
            new KeyValuePair<string, object?>("a2ui.status", diagnostic is null ? "ok" : "error")
        );

        if (diagnostic is not null)
        {
            Exception? activityException = !suppressThrow && pendingException is not null
                ? pendingException
                : diagnostic.Cause;
            RecordActivityError(activity ?? Activity.Current, diagnostic.Message, activityException);
            this.EmitDiagnostic(diagnostic);
        }
        else if (pendingException is not null)
        {
            RecordActivityError(
                activity ?? Activity.Current,
                pendingException.Message,
                suppressThrow ? null : pendingException
            );
        }

        if (pendingException is not null && !suppressThrow)
        {
            throw pendingException;
        }

        if (createdArgs is not null)
        {
            SurfaceManagerLog.SurfaceCreated(
                this._logger,
                createdArgs.Surface.SurfaceId,
                createdArgs.Surface.CatalogId ?? "(none)",
                createdPrimaryColor,
                createdAgentDisplayName
            );
            this.SurfaceCreated?.Invoke(this, createdArgs);
        }
        if (deletedArgs is not null)
        {
            SurfaceManagerLog.SurfaceDeleted(this._logger, deletedArgs.Surface.SurfaceId);
            this.SurfaceDeleted?.Invoke(this, deletedArgs);
        }
        if (componentsArgs is not null)
        {
            SurfaceManagerLog.ComponentsUpdated(
                this._logger,
                componentsArgs.Surface.SurfaceId,
                componentsArgs.Updated.Count,
                componentsRootId,
                componentsRootType
            );
            this.ComponentsUpdated?.Invoke(this, componentsArgs);
            componentsArgs.Surface.NotifyChanged();
        }
        if (dataModelArgs is not null)
        {
            SurfaceManagerLog.DataModelUpdated(
                this._logger,
                dataModelArgs.Surface.SurfaceId,
                dataModelPathCount,
                dataModelTopLevelKeys
            );
            this.DataModelUpdated?.Invoke(this, dataModelArgs);
            dataModelArgs.Surface.NotifyChanged();
        }
        if (operation is A2UiOperation.CallRendererFunction crfOp)
        {
            this.CallRendererFunctionReceived?.Invoke(this, crfOp);
        }
        if (operation is A2UiOperation.AgentFunctionResponse afrOp)
        {
            this.AgentFunctionResponseReceived?.Invoke(this, afrOp);
        }

        return diagnostic is null ? A2UiProcessResult.Ok : A2UiProcessResult.Fail(diagnostic);
    }

    /// <summary>
    /// Processes a single A2UI message, updating internal state and raising events.
    /// </summary>
    /// <param name="message">The validated A2UI message to process.</param>
    /// <exception cref="A2UiMessageValidationException">Thrown when the message is invalid.</exception>
    public void Process(A2UiMessage message)
    {
        string messageType = message.Operation?.ToString() ?? "(empty)";
        string surfaceId =
            message.CreateSurface?.SurfaceId
            ?? message.DeleteSurface?.SurfaceId
            ?? message.UpdateComponents?.SurfaceId
            ?? message.UpdateDataModel?.SurfaceId
            ?? "(unknown)";
        SurfaceManagerLog.MessageDispatched(this._logger, messageType, surfaceId);

        using Activity? activity = Diagnostics.Source.StartActivity($"Surface.{messageType}", ActivityKind.Internal);
        activity?.SetTag("a2ui.surface_id", surfaceId);
        activity?.SetTag("a2ui.message_type", messageType);

        using IDisposable? logScope = this._logger.BeginScope(
            new Dictionary<string, object> { ["SurfaceId"] = surfaceId, ["MessageType"] = messageType }
        );

        var adapter = (V09VersionAdapter)VersionAdapterFactory.GetAdapter(A2UiProtocol.LatestV09);
        A2UiOperation op;
        try
        {
            op = adapter.Adapt(message);
        }
        catch (Exception ex) when (ex is A2UiMessageValidationException or JsonException)
        {
            SurfaceManagerLog.ValidationFailed(this._logger, messageType, ex.Message);
            string errorSurfaceId =
                message.CreateSurface?.SurfaceId
                ?? message.DeleteSurface?.SurfaceId
                ?? message.UpdateComponents?.SurfaceId
                ?? message.UpdateDataModel?.SurfaceId
                ?? "";
            string errorVersion = A2UiProtocol.IsSupportedVersion(message.Version)
                ? message.Version!
                : A2UiProtocol.LatestV09;
            A2UiProtocolVersion parsedVersion = A2UiProtocolVersionExtensions.Parse(errorVersion);
            if (!this.ReportValidationFailure(ex, errorSurfaceId, parsedVersion, activity))
            {
                throw;
            }
            return;
        }

        this.ExecuteOperationCore(op, activity: activity);
    }

    /// <summary>
    /// Extracts theme fields from the catalog theme object for telemetry.
    /// Spec schema (basic_catalog.json #/$defs/theme) defines primaryColor,
    /// iconUrl, and agentDisplayName. We surface primaryColor and
    /// agentDisplayName as they're the most human-meaningful for run comparison.
    /// </summary>
    private static (string PrimaryColor, string AgentDisplayName) ExtractThemeFields(JsonElement? theme)
    {
        if (theme is null || theme.Value.ValueKind != JsonValueKind.Object)
        {
            return ("(default)", "(default)");
        }

        string color =
            theme.Value.TryGetProperty("primaryColor", out var c) && c.ValueKind == JsonValueKind.String
                ? (c.GetString() ?? "(default)")
                : "(default)";
        string agent =
            theme.Value.TryGetProperty("agentDisplayName", out var a) && a.ValueKind == JsonValueKind.String
                ? (a.GetString() ?? "(default)")
                : "(default)";
        return (color, agent);
    }

    /// <summary>
    /// Removes all tracked surfaces and fires <see cref="SurfaceDeleted"/> for each.
    /// Used when a new prompt is sent and old surfaces should be discarded.
    /// </summary>
    public void Clear()
    {
        List<Surface> cleared;
        lock (this._lock)
        {
            cleared = [.. this._surfaces.Values];
            this._surfaces.Clear();
        }

        foreach (var surface in cleared)
        {
            SurfaceManagerLog.SurfaceDeleted(this._logger, surface.SurfaceId);
            SurfaceDeleted?.Invoke(this, new SurfaceDeletedEventArgs(surface));
        }

        if (cleared.Count > 0)
        {
            Diagnostics.ActiveSurfaces.Add(-cleared.Count);
            SurfaceManagerLog.SurfacesCleared(this._logger, cleared.Count);
        }
    }

    /// <summary>Gets the surface with the specified identifier, or <see langword="null"/> if not found.</summary>
    /// <param name="surfaceId">The surface identifier to look up.</param>
    /// <returns>The surface, or <see langword="null"/>.</returns>
    public Surface? GetSurface(string surfaceId)
    {
        lock (this._lock)
        {
            return this._surfaces.GetValueOrDefault(surfaceId);
        }
    }

    /// <summary>Gets a snapshot of all currently active surfaces.</summary>
    /// <returns>A read-only list of active surfaces.</returns>
    public IReadOnlyList<Surface> GetSurfaces()
    {
        lock (this._lock)
        {
            return [.. this._surfaces.Values];
        }
    }

    private void EmitDiagnostic(A2UiDiagnostic diagnostic)
    {
        Diagnostics.Errors.Add(1, new KeyValuePair<string, object?>("a2ui.error.code", diagnostic.Code));
        this.DiagnosticReported?.Invoke(this, diagnostic);
        this.ErrorReported?.Invoke(this, diagnostic.ToWireError());
    }

    private static A2UiDiagnostic CreateValidationDiagnostic(Exception ex, JsonElement element)
    {
        A2UiProtocolVersion version =
            element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty("version", out var vEl)
            && vEl.ValueKind == JsonValueKind.String
            && A2UiProtocolVersionExtensions.TryParse(vEl.GetString(), out var parsed)
                ? parsed
                : A2UiProtocolVersion.V10;
        string surfaceId = "";
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (string opName in s_surfaceIdEnvelopeOps)
            {
                if (
                    element.TryGetProperty(opName, out var opEl)
                    && opEl.ValueKind == JsonValueKind.Object
                    && opEl.TryGetProperty("surfaceId", out var sidEl)
                    && sidEl.ValueKind == JsonValueKind.String
                )
                {
                    surfaceId = sidEl.GetString() ?? "";
                    break;
                }
            }
        }

        return CreateValidationDiagnostic(ex, surfaceId, version);
    }

    private static A2UiDiagnostic CreateValidationDiagnostic(
        Exception ex,
        string surfaceId,
        A2UiProtocolVersion version
    )
    {
        string code = ex.Message.EndsWith($"[{A2UiErrorCodes.InvalidReservedKey}]", StringComparison.Ordinal)
            ? A2UiErrorCodes.InvalidReservedKey
            : A2UiErrorCodes.ValidationFailed;
        string? path = code == A2UiErrorCodes.ValidationFailed ? "/" : null;

        return new A2UiDiagnostic
        {
            Code = code,
            Message = ex.Message,
            Version = version,
            SurfaceId = surfaceId,
            Path = path,
            Cause = ex,
        };
    }

    private static void RecordActivityError(Activity? activity, string? description, Exception? ex)
    {
        if (activity is null || ex is OperationCanceledException)
        {
            return;
        }

        activity.SetStatus(ActivityStatusCode.Error, description);
        if (ex is not null)
        {
            activity.AddException(ex);
        }
    }

    private bool ReportValidationFailure(Exception ex, JsonElement element)
    {
        A2UiDiagnostic diagnostic = CreateValidationDiagnostic(ex, element);
        RecordActivityError(Activity.Current, diagnostic.Message, ex);
        this.EmitDiagnostic(diagnostic);
        return this._options.ErrorHandlingMode == A2UiErrorHandlingMode.ReportOnly;
    }

    private bool ReportValidationFailure(
        Exception ex,
        string surfaceId,
        A2UiProtocolVersion version,
        Activity? activity = null
    )
    {
        A2UiDiagnostic diagnostic = CreateValidationDiagnostic(ex, surfaceId, version);
        RecordActivityError(activity ?? Activity.Current, diagnostic.Message, ex);
        this.EmitDiagnostic(diagnostic);
        return this._options.ErrorHandlingMode == A2UiErrorHandlingMode.ReportOnly;
    }

    private SurfaceDeletedEventArgs? HandleDelete(A2UiOperation.DeleteSurface ds)
    {
        if (this._surfaces.Remove(ds.SurfaceId, out var surface))
        {
            Diagnostics.ActiveSurfaces.Add(-1);
            return new(surface);
        }

        SurfaceManagerLog.UnknownSurfaceOp(this._logger, "deleteSurface", ds.SurfaceId);
        return null;
    }

    private ComponentsUpdatedEventArgs? HandleUpdateComponents(
        A2UiOperation.UpdateComponents uc,
        out A2UiDiagnostic? diagnostic,
        out A2UiMessageValidationException? pendingException
    )
    {
        diagnostic = null;
        pendingException = null;
        A2UiErrorHandlingMode mode = this._options.ErrorHandlingMode;

        if (!this._surfaces.TryGetValue(uc.SurfaceId, out var surface))
        {
            SurfaceManagerLog.UnknownSurfaceOp(this._logger, "updateComponents", uc.SurfaceId);
            string msg = $"updateComponents references unknown surface '{uc.SurfaceId}'.";
            diagnostic = new A2UiDiagnostic
            {
                Code = A2UiErrorCodes.IntegrityError,
                SurfaceId = uc.SurfaceId,
                Message = msg,
                Version = uc.Version,
            };
            if (mode == A2UiErrorHandlingMode.ThrowOnError)
            {
                pendingException = new A2UiMessageValidationException(msg);
            }
            return null;
        }

        A2UiProtocolVersion surfaceVersion = surface.Version;

        var batchIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var comp in uc.Components)
        {
            if (!batchIds.Add(comp.Id))
            {
                string msg = $"Duplicate component ID '{comp.Id}' in updateComponents batch for surface '{uc.SurfaceId}'.";
                diagnostic = new A2UiDiagnostic
                {
                    Code = A2UiErrorCodes.IntegrityError,
                    SurfaceId = uc.SurfaceId,
                    Message = msg,
                    Version = surfaceVersion,
                };
                if (mode != A2UiErrorHandlingMode.ReportOnly)
                {
                    pendingException = new A2UiMessageValidationException(msg);
                }
                return null;
            }
        }

        if (surface.ComponentConstraints?.Count > 0)
        {
            // Merge existing surface components with incoming batch so cross-batch composition constraints are validated.
            var mergedById = new Dictionary<string, A2UiComponent>(surface.Components, StringComparer.Ordinal);
            foreach (var c in uc.Components)
            {
                mergedById[c.Id] = c;
            }

            var errors = CompositionValidator.Validate(
                uc.SurfaceId,
                [.. mergedById.Values],
                surface.ComponentConstraints
            );
            if (errors.Count > 0)
            {
                string msg = $"Composition validation failed for surface '{uc.SurfaceId}': {errors[0].Message}";
                diagnostic = new A2UiDiagnostic
                {
                    Code = errors[0].Code,
                    SurfaceId = uc.SurfaceId,
                    Message = msg,
                    Path = errors[0].Path,
                    Version = surfaceVersion,
                };
                if (mode != A2UiErrorHandlingMode.ReportOnly)
                {
                    pendingException = new A2UiMessageValidationException(msg);
                }
                return null;
            }
        }

        bool hasRootAfterUpdate = surface.Components.ContainsKey("root") || batchIds.Contains("root");
        if (!hasRootAfterUpdate)
        {
            SurfaceManagerLog.RootComponentMissing(this._logger, uc.SurfaceId);
            string msg =
                $"Surface '{uc.SurfaceId}' has no 'root' component after updateComponents — spec requires exactly one.";
            diagnostic = new A2UiDiagnostic
            {
                Code = A2UiErrorCodes.IntegrityError,
                SurfaceId = uc.SurfaceId,
                Message = msg,
                Version = surfaceVersion,
            };
            if (mode == A2UiErrorHandlingMode.ThrowOnError)
            {
                pendingException = new A2UiMessageValidationException(msg);
                return null;
            }
        }

        A2UiComponent[] updated = uc.Components as A2UiComponent[] ?? [.. uc.Components];
        surface.UpdateComponents(updated);

        return new(surface, updated);
    }
}
