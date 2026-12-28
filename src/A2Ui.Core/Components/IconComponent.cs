using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Icon display component.</summary>
public sealed record IconComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Icon";

    /// <summary>Icon name (mapped to a Unicode symbol).</summary>
    [JsonPropertyName("name")]
    public DynamicValue? Name { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Icon",
        ClrType = typeof(IconComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["name"], StringComparer.Ordinal),
        Read = static (root, id, options) => new IconComponent
        {
            Id = id,
            Name = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "name", options),
        },
        Write = static (writer, value, options) =>
        {
            IconComponent component = (IconComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "name", component.Name, options);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Name is not null)
        {
            yield return this.Name;
        }
    }
}
