using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Date/time input component.</summary>
public sealed record DateTimeInputComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "DateTimeInput";

    /// <summary>Current input value (bound to data model).</summary>
    [JsonPropertyName("value")]
    public DynamicValue? Value { get; init; }

    /// <summary>Whether the date picker is enabled (default false).</summary>
    [JsonPropertyName("enableDate")]
    public bool? EnableDate { get; init; }

    /// <summary>Whether the time picker is enabled (default false).</summary>
    [JsonPropertyName("enableTime")]
    public bool? EnableTime { get; init; }

    /// <summary>Minimum allowed date/time value.</summary>
    [JsonPropertyName("min")]
    public DynamicValue? Min { get; init; }

    /// <summary>Maximum allowed date/time value.</summary>
    [JsonPropertyName("max")]
    public DynamicValue? Max { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "DateTimeInput",
        ClrType = typeof(DateTimeInputComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(
            ["value", "enableDate", "enableTime", "min", "max"],
            StringComparer.Ordinal
        ),
        Read = static (root, id, options) => new DateTimeInputComponent
        {
            Id = id,
            Value = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "value", options),
            EnableDate = ComponentCodecHelpers.GetOptionalBoolean(root, "enableDate", id),
            EnableTime = ComponentCodecHelpers.GetOptionalBoolean(root, "enableTime", id),
            Min = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "min", options),
            Max = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "max", options),
        },
        Write = static (writer, value, options) =>
        {
            var component = (DateTimeInputComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "value", component.Value, options);
            ComponentCodecHelpers.WriteOptionalBoolean(writer, "enableDate", component.EnableDate);
            ComponentCodecHelpers.WriteOptionalBoolean(writer, "enableTime", component.EnableTime);
            ComponentCodecHelpers.WriteOptional(writer, "min", component.Min, options);
            ComponentCodecHelpers.WriteOptional(writer, "max", component.Max, options);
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
    }
}
