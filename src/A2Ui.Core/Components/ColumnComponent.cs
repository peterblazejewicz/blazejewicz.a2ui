using System.Collections.Frozen;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Vertical layout container.</summary>
public sealed record ColumnComponent : A2UiComponent
{
    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Column",
        ClrType = typeof(ColumnComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["justify", "align", "direction"], StringComparer.Ordinal),
        Read = static (root, id, _) => new ColumnComponent
        {
            Id = id,
            Justify = ComponentCodecHelpers.GetOptionalString(root, "justify", id),
            Align = ComponentCodecHelpers.GetOptionalString(root, "align", id),
            Direction = ComponentCodecHelpers.GetOptionalString(root, "direction", id),
        },
        Write = static (writer, value, _) =>
        {
            var component = (ColumnComponent)value;
            ComponentCodecHelpers.WriteOptionalString(writer, "justify", component.Justify);
            ComponentCodecHelpers.WriteOptionalString(writer, "align", component.Align);
            ComponentCodecHelpers.WriteOptionalString(writer, "direction", component.Direction);
        },
    };

    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Column";

    /// <summary>Main-axis justify mode: start, center, end, spaceBetween.</summary>
    [JsonPropertyName("justify")]
    public string? Justify { get; init; }

    /// <summary>Cross-axis alignment: start, center, end, stretch.</summary>
    [JsonPropertyName("align")]
    public string? Align { get; init; }

    /// <summary>Layout direction override.</summary>
    [JsonPropertyName("direction")]
    public string? Direction { get; init; }
}
