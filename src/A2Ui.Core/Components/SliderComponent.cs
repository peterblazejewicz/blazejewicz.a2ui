using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Slider input component.</summary>
public sealed record SliderComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Slider";

    /// <summary>Current slider value (bound to data model).</summary>
    [JsonPropertyName("value")]
    public DynamicValue? Value { get; init; }

    /// <summary>Minimum slider value.</summary>
    [JsonPropertyName("min")]
    public DynamicValue? Min { get; init; }

    /// <summary>Maximum slider value.</summary>
    [JsonPropertyName("max")]
    public DynamicValue? Max { get; init; }

    /// <summary>Number of discrete intervals/steps between min and max (v1.0).</summary>
    [JsonPropertyName("steps")]
    public DynamicValue? Steps { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Slider",
        ClrType = typeof(SliderComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["value", "min", "max", "steps"], StringComparer.Ordinal),
        Read = static (root, id, options) => new SliderComponent
        {
            Id = id,
            Value = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "value", options),
            Min = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "min", options),
            Max = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "max", options),
            Steps = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "steps", options),
        },
        Write = static (writer, value, options) =>
        {
            var component = (SliderComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "value", component.Value, options);
            ComponentCodecHelpers.WriteOptional(writer, "min", component.Min, options);
            ComponentCodecHelpers.WriteOptional(writer, "max", component.Max, options);
            ComponentCodecHelpers.WriteOptional(writer, "steps", component.Steps, options);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Value is not null)
        {
            yield return this.Value;
        }

        if (this.Min is not null)
        {
            yield return this.Min;
        }

        if (this.Max is not null)
        {
            yield return this.Max;
        }

        if (this.Steps is not null)
        {
            yield return this.Steps;
        }
    }
}
