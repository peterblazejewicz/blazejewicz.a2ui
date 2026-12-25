using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Scrollable list container.</summary>
public sealed record ListComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component { get; init; } = "List";

    /// <summary>List direction: vertical (default) or horizontal.</summary>
    [JsonPropertyName("direction")]
    public string? Direction { get; init; }

    /// <summary>Cross-axis alignment: start, center, end, stretch.</summary>
    [JsonPropertyName("align")]
    public string? Align { get; init; }

    /// <summary>List marker style (<c>ordered</c>, <c>unordered</c>, or <c>none</c>). Supported in v0.9 only; removed in v0.9.1 and rejected in v1.0.</summary>
    [JsonPropertyName("listStyle")]
    public string? ListStyle { get; init; }
}
