using System.Text.Json;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Wire envelope exchanged over <c>window.postMessage</c> between A2UI Composer and an embedded renderer host.
/// </summary>
/// <remarks>
/// Protocol metadata fields (<see cref="RenderId"/>, <see cref="SupportsRenderId"/>,
/// <see cref="SupportsHighlight"/>, <see cref="IsStreaming"/>, and <see cref="Error"/>) sit at the
/// top level to match <c>a2ui-project/composer</c>'s <c>BridgeMessage</c> schema.
/// </remarks>
public sealed class ComposerBridgeMessage
{
    /// <summary>Gets or sets the message type constant (see <see cref="ComposerMessageTypes"/>).</summary>
    [JsonPropertyName("type")]
    public required string Type { get; set; }

    /// <summary>Gets or sets the optional JSON payload associated with <see cref="Type"/>.</summary>
    [JsonPropertyName("payload")]
    public JsonElement? Payload { get; set; }

    /// <summary>Gets or sets the optional correlation identifier for render requests and responses.</summary>
    [JsonPropertyName("renderId")]
    public string? RenderId { get; set; }

    /// <summary>Gets or sets whether this renderer echoes <see cref="RenderId"/> on render responses.</summary>
    [JsonPropertyName("supportsRenderId")]
    public bool? SupportsRenderId { get; set; }

    /// <summary>Gets or sets whether this renderer supports <see cref="ComposerMessageTypes.HighlightComponent"/>.</summary>
    [JsonPropertyName("supportsHighlight")]
    public bool? SupportsHighlight { get; set; }

    /// <summary>Gets or sets whether a <see cref="ComposerMessageTypes.RenderA2Ui"/> batch is part of a stream.</summary>
    [JsonPropertyName("isStreaming")]
    public bool? IsStreaming { get; set; }

    /// <summary>Gets or sets the top-level serialized error string emitted on <see cref="ComposerMessageTypes.RenderError"/>.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

/// <summary>
/// Describes a demo card supplied by a host to A2UI Composer in response to <see cref="ComposerMessageTypes.GetDemos"/>.
/// </summary>
/// <param name="Id">Unique demo identifier.</param>
/// <param name="Name">Human-readable demo title.</param>
/// <param name="Description">Short summary shown on the demo card.</param>
/// <param name="A2Ui">Ordered list of raw A2UI envelopes that render the demo.</param>
public sealed record ComposerDemo(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("a2ui")] IReadOnlyList<JsonElement> A2Ui
);

/// <summary>
/// Describes a component usage snippet supplied by a host in response to <see cref="ComposerMessageTypes.GetComponentUsages"/>.
/// </summary>
/// <param name="Usage">A2UI component definition objects demonstrating the component.</param>
/// <param name="Data">Optional seed data model object for the usage example.</param>
public sealed record ComposerComponentUsage(
    [property: JsonPropertyName("usage")] IReadOnlyList<JsonElement> Usage,
    [property: JsonPropertyName("data")] JsonElement? Data = null
);

/// <summary>
/// Payload emitted with <see cref="ComposerMessageTypes.SurfaceResize"/>.
/// </summary>
/// <param name="Height">Measured surface height in CSS pixels.</param>
/// <param name="Width">Optional measured surface width in CSS pixels.</param>
/// <param name="ViewportWidth">Optional viewport width in CSS pixels.</param>
/// <param name="ContentReady">Indicates whether rendered content has settled and the height can be committed.</param>
public sealed record ComposerSurfaceResize(
    [property: JsonPropertyName("height")] int Height,
    [property: JsonPropertyName("width")] int? Width = null,
    [property: JsonPropertyName("viewportWidth")] int? ViewportWidth = null,
    [property: JsonPropertyName("contentReady")] bool? ContentReady = null
);

/// <summary>
/// Event payload raised when Composer requests a theme change via <see cref="ComposerMessageTypes.SetTheme"/>.
/// </summary>
/// <param name="theme">Normalized theme name (<c>"light"</c> or <c>"dark"</c>).</param>
public sealed class ComposerThemeChangedEventArgs(string theme) : EventArgs
{
    /// <summary>Gets the normalized theme name (<c>"light"</c> or <c>"dark"</c>).</summary>
    public string Theme { get; } = theme;

    /// <summary>Gets whether the active theme is dark.</summary>
    public bool IsDark => string.Equals(this.Theme, "dark", StringComparison.Ordinal);
}

/// <summary>
/// Event payload raised when Composer requests highlighting a component via <see cref="ComposerMessageTypes.HighlightComponent"/>.
/// </summary>
/// <param name="surfaceId">Target surface identifier, or <see langword="null"/> to clear highlight.</param>
/// <param name="componentId">Target component identifier, or <see langword="null"/> to clear highlight.</param>
/// <param name="label">Optional overlay label supplied by Composer.</param>
public sealed class ComposerHighlightEventArgs(string? surfaceId, string? componentId, string? label = null) : EventArgs
{
    /// <summary>Gets the target surface identifier, or <see langword="null"/> to clear the highlight.</summary>
    public string? SurfaceId { get; } = surfaceId;

    /// <summary>Gets the target component identifier, or <see langword="null"/> to clear the highlight.</summary>
    public string? ComponentId { get; } = componentId;

    /// <summary>Gets the optional label supplied by Composer.</summary>
    public string? Label { get; } = label;
}

/// <summary>
/// Event payload raised after a <see cref="ComposerMessageTypes.RenderA2Ui"/> batch finishes processing.
/// </summary>
/// <param name="renderId">Correlation identifier from the inbound request, if provided.</param>
/// <param name="succeeded">Whether all envelopes in the batch succeeded.</param>
/// <param name="errorMessage">Error message when <paramref name="succeeded"/> is <see langword="false"/>.</param>
public sealed class ComposerRenderCompletedEventArgs(
    string? renderId,
    bool succeeded,
    string? errorMessage = null
) : EventArgs
{
    /// <summary>Gets the correlation identifier echoed from the inbound render request.</summary>
    public string? RenderId { get; } = renderId;

    /// <summary>Gets whether all envelopes in the batch succeeded.</summary>
    public bool Succeeded { get; } = succeeded;

    /// <summary>Gets the error message when <see cref="Succeeded"/> is <see langword="false"/>.</summary>
    public string? ErrorMessage { get; } = errorMessage;
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
)]
[JsonSerializable(typeof(ComposerBridgeMessage))]
[JsonSerializable(typeof(ComposerDemo))]
[JsonSerializable(typeof(IReadOnlyList<ComposerDemo>))]
[JsonSerializable(typeof(ComposerComponentUsage))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, ComposerComponentUsage>))]
[JsonSerializable(typeof(ComposerSurfaceResize))]
[JsonSerializable(typeof(IReadOnlyList<JsonElement>))]
internal sealed partial class ComposerJsonContext : JsonSerializerContext;
