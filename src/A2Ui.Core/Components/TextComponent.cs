using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Text display component.</summary>
public sealed record TextComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component { get; init; } = "Text";

    /// <summary>Text variant: <c>caption</c> or <c>body</c> in v1.0 (<c>h1</c>–<c>h5</c> are supported in v0.9/v0.9.1 only and rejected in v1.0).</summary>
    [JsonPropertyName("variant")]
    public string? Variant { get; init; }

    /// <summary>Descriptive text for the component.</summary>
    [JsonPropertyName("description")]
    public DynamicValue? Description { get; init; }
}
