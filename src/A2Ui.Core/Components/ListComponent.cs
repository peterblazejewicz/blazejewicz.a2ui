using System.Collections.Frozen;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Scrollable list container.</summary>
public sealed record ListComponent : A2UiComponent
{
    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "List",
        ClrType = typeof(ListComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["direction", "align", "listStyle"], StringComparer.Ordinal),
        Read = static (root, id, _) => new ListComponent
        {
            Id = id,
            Direction = ComponentCodecHelpers.GetOptionalString(root, "direction", id),
            Align = ComponentCodecHelpers.GetOptionalString(root, "align", id),
            ListStyle = ComponentCodecHelpers.GetOptionalString(root, "listStyle", id),
        },
        Write = static (writer, value, _) =>
        {
            var component = (ListComponent)value;
            ComponentCodecHelpers.WriteOptionalString(writer, "direction", component.Direction);
            ComponentCodecHelpers.WriteOptionalString(writer, "align", component.Align);
            ComponentCodecHelpers.WriteOptionalString(writer, "listStyle", component.ListStyle);
        },
    };

    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "List";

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
