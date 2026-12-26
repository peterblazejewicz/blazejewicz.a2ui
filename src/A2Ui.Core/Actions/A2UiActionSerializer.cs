using System.Globalization;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Capabilities;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Actions;

/// <summary>
/// Builds and serializes version-aware A2UI user action envelopes and data model metadata
/// without relying on reflection-based JSON serialization.
/// </summary>
public static class A2UiActionSerializer
{
    /// <summary>
    /// Metadata key for A2UI v1.0 renderer data model snapshots.
    /// </summary>
    public const string RendererDataModelMetadataKey = "a2uiRendererDataModel";

    /// <summary>
    /// Metadata key for A2UI v0.9 / v0.9.1 client data model snapshots.
    /// </summary>
    public const string ClientDataModelMetadataKey = "a2uiClientDataModel";

    /// <summary>
    /// Builds a version-aware action envelope matching the protocol version of <paramref name="surface"/>:
    /// <see cref="RendererToAgentMessage"/> for v1.0, or <see cref="ClientToServerMessage"/> for v0.9 / v0.9.1.
    /// </summary>
    /// <param name="action">The user action event arguments to encode.</param>
    /// <param name="surface">The originating surface supplying protocol version and default catalog context.</param>
    /// <param name="timestamp">Optional event timestamp; defaults to <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <returns>
    /// A validated <see cref="RendererToAgentMessage"/> for v1.0 surfaces,
    /// or a validated <see cref="ClientToServerMessage"/> for v0.9 / v0.9.1 surfaces.
    /// </returns>
    public static object BuildMessage(UserActionEventArgs action, Surface surface, DateTimeOffset? timestamp = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(surface);

        return surface.Version == A2UiProtocolVersion.V10
            ? BuildV10Message(action, surface, timestamp)
            : BuildV09Message(action, surface, timestamp);
    }

    /// <summary>
    /// Builds a validated A2UI v1.0 <see cref="RendererToAgentMessage"/> containing a <see cref="RendererAction"/>.
    /// </summary>
    /// <param name="action">The user action event arguments to encode.</param>
    /// <param name="surface">The originating surface supplying the default catalog identifier.</param>
    /// <param name="timestamp">Optional event timestamp; defaults to <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <returns>A validated <see cref="RendererToAgentMessage"/> for the action.</returns>
    public static RendererToAgentMessage BuildV10Message(
        UserActionEventArgs action,
        Surface surface,
        DateTimeOffset? timestamp = null
    )
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(surface);

        string? catalogId =
            !string.IsNullOrEmpty(action.CatalogId)
            && !string.Equals(action.CatalogId, surface.CatalogId, StringComparison.Ordinal)
                ? action.CatalogId
                : null;

        var envelope = new RendererToAgentMessage
        {
            Version = A2UiProtocol.Version10,
            Action = new RendererAction
            {
                Name = action.ActionName,
                UserMessage = action.UserMessage,
                SurfaceId = action.SurfaceId,
                SourceComponentId = action.ComponentId,
                CatalogId = catalogId,
                Timestamp = FormatTimestamp(timestamp),
                Context = CopyContext(action.Context),
            },
        };
        envelope.Validate();
        return envelope;
    }

    /// <summary>
    /// Builds a validated A2UI v0.9 / v0.9.1 <see cref="ClientToServerMessage"/> containing a <see cref="ClientAction"/>.
    /// </summary>
    /// <param name="action">The user action event arguments to encode.</param>
    /// <param name="surface">The originating surface supplying the v0.9 family wire version.</param>
    /// <param name="timestamp">Optional event timestamp; defaults to <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <returns>A validated <see cref="ClientToServerMessage"/> for the action.</returns>
    public static ClientToServerMessage BuildV09Message(
        UserActionEventArgs action,
        Surface surface,
        DateTimeOffset? timestamp = null
    )
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(surface);

        string version = surface.Version == A2UiProtocolVersion.V09
            ? A2UiProtocol.Version09
            : A2UiProtocol.Version091;

        JsonElement contextElement = JsonSerializer.SerializeToElement(
            CopyContext(action.Context),
            A2UiJsonUtilities.V09Context.DictionaryStringJsonElement
        );

        var envelope = new ClientToServerMessage
        {
            Version = version,
            Action = new ClientAction
            {
                Name = action.ActionName,
                SurfaceId = action.SurfaceId,
                SourceComponentId = action.ComponentId,
                Timestamp = FormatTimestamp(timestamp),
                Context = contextElement,
            },
        };
        envelope.Validate();
        return envelope;
    }

    /// <summary>
    /// Serializes a user action into a version-appropriate JSON wire payload using source-generated metadata.
    /// </summary>
    /// <param name="action">The user action event arguments to serialize.</param>
    /// <param name="surface">The originating surface supplying protocol version and default catalog context.</param>
    /// <param name="timestamp">Optional event timestamp; defaults to <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <returns>The serialized JSON string for the action envelope.</returns>
    public static string Serialize(UserActionEventArgs action, Surface surface, DateTimeOffset? timestamp = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(surface);

        if (surface.Version == A2UiProtocolVersion.V10)
        {
            return JsonSerializer.Serialize(
                BuildV10Message(action, surface, timestamp),
                A2UiJsonUtilities.V10Context.RendererToAgentMessage
            );
        }

        return JsonSerializer.Serialize(
            BuildV09Message(action, surface, timestamp),
            A2UiJsonUtilities.V09Context.ClientToServerMessage
        );
    }

    /// <summary>
    /// Builds A2A message metadata carrying the surface's current data model snapshot when
    /// <see cref="Surface.SendDataModel"/> is <see langword="true"/>.
    /// </summary>
    /// <param name="surface">The surface whose data model metadata should be constructed.</param>
    /// <returns>
    /// A dictionary containing <see cref="RendererDataModelMetadataKey"/> (v1.0) or
    /// <see cref="ClientDataModelMetadataKey"/> (v0.9 / v0.9.1) when <see cref="Surface.SendDataModel"/>
    /// is <see langword="true"/>; otherwise, an empty dictionary.
    /// </returns>
    public static Dictionary<string, JsonElement> BuildDataModelMetadata(Surface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        return BuildDataModelMetadata([surface]);
    }

    /// <summary>
    /// Builds A2A message metadata carrying current data model snapshots for all surfaces whose
    /// <see cref="Surface.SendDataModel"/> is <see langword="true"/>, grouped by protocol version family.
    /// </summary>
    /// <param name="surfaces">The surfaces whose data model metadata should be constructed.</param>
    /// <returns>
    /// A dictionary containing <see cref="RendererDataModelMetadataKey"/> (v1.0) and/or
    /// <see cref="ClientDataModelMetadataKey"/> (v0.9 / v0.9.1) when at least one matching surface has
    /// <see cref="Surface.SendDataModel"/> set to <see langword="true"/>; otherwise, an empty dictionary.
    /// </returns>
    public static Dictionary<string, JsonElement> BuildDataModelMetadata(IEnumerable<Surface> surfaces)
    {
        ArgumentNullException.ThrowIfNull(surfaces);

        Dictionary<string, JsonElement>? v10Surfaces = null;
        Dictionary<string, JsonElement>? v09Surfaces = null;
        bool allV09 = true;

        foreach (Surface surface in surfaces)
        {
            if (!surface.SendDataModel)
            {
                continue;
            }

            using JsonDocument dataModelDoc = JsonDocument.Parse(surface.DataModel.ToJson());
            JsonElement snapshot = dataModelDoc.RootElement.Clone();

            if (surface.Version == A2UiProtocolVersion.V10)
            {
                v10Surfaces ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                v10Surfaces[surface.SurfaceId] = snapshot;
            }
            else
            {
                v09Surfaces ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                v09Surfaces[surface.SurfaceId] = snapshot;
                if (surface.Version != A2UiProtocolVersion.V09)
                {
                    allV09 = false;
                }
            }
        }

        var metadata = new Dictionary<string, JsonElement>(StringComparer.Ordinal);

        if (v10Surfaces is not null)
        {
            metadata[RendererDataModelMetadataKey] = JsonSerializer.SerializeToElement(
                new RendererDataModel
                {
                    Version = A2UiProtocol.Version10,
                    Surfaces = v10Surfaces,
                },
                A2UiJsonUtilities.V10Context.RendererDataModel
            );
        }

        if (v09Surfaces is not null)
        {
            metadata[ClientDataModelMetadataKey] = JsonSerializer.SerializeToElement(
                new ClientDataModel
                {
                    Version = allV09 ? A2UiProtocol.Version09 : A2UiProtocol.Version091,
                    Surfaces = v09Surfaces,
                },
                A2UiJsonUtilities.V09Context.ClientDataModel
            );
        }

        return metadata;
    }

    private static string FormatTimestamp(DateTimeOffset? timestamp) =>
        (timestamp ?? DateTimeOffset.UtcNow).ToString("O", CultureInfo.InvariantCulture);

    private static Dictionary<string, JsonElement> CopyContext(IReadOnlyDictionary<string, JsonElement> context)
    {
        if (context.Count == 0)
        {
            return new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        }

        var copy = new Dictionary<string, JsonElement>(context.Count, StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonElement> entry in context)
        {
            copy[entry.Key] = entry.Value.Clone();
        }

        return copy;
    }
}
