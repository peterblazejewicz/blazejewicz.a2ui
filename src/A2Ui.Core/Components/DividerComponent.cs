using System.Collections.Frozen;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Visual divider (horizontal or vertical).</summary>
public sealed record DividerComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Divider";

    /// <summary>Divider axis: horizontal (default) or vertical.</summary>
    [JsonPropertyName("axis")]
    public string? Axis { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Divider",
        ClrType = typeof(DividerComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["axis"], StringComparer.Ordinal),
        Read = static (root, id, _) => new DividerComponent
        {
            Id = id,
            Axis = ComponentCodecHelpers.GetOptionalString(root, "axis", id),
        },
        Write = static (writer, value, _) =>
        {
            DividerComponent component = (DividerComponent)value;
            ComponentCodecHelpers.WriteOptionalString(writer, "axis", component.Axis);
        },
    };
}
