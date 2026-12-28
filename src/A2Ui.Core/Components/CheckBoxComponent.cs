using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Checkbox input component.</summary>
public sealed record CheckBoxComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "CheckBox";

    /// <summary>Current checked state (bound to data model).</summary>
    [JsonPropertyName("value")]
    public DynamicValue? Value { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "CheckBox",
        ClrType = typeof(CheckBoxComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["value"], StringComparer.Ordinal),
        Read = static (root, id, options) => new CheckBoxComponent
        {
            Id = id,
            Value = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "value", options),
        },
        Write = static (writer, value, options) =>
        {
            var component = (CheckBoxComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "value", component.Value, options);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Value is not null)
        {
            yield return this.Value;
        }
    }
}
