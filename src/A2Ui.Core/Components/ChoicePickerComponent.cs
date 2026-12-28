using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Choice picker (dropdown/radio/checkbox list).</summary>
public sealed record ChoicePickerComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "ChoicePicker";

    /// <summary>Current selected value(s) (bound to data model).</summary>
    [JsonPropertyName("value")]
    public DynamicValue? Value { get; init; }

    /// <summary>Available choice options.</summary>
    [JsonPropertyName("options")]
    public ChoiceOption[]? Options { get; init; }

    /// <summary>Display style for multiple selection: default or chips.</summary>
    [JsonPropertyName("displayStyle")]
    public string? DisplayStyle { get; init; }

    /// <summary>Whether the picker supports text filtering.</summary>
    [JsonPropertyName("filterable")]
    public bool? Filterable { get; init; }

    /// <summary>Picker variant: multipleSelection or mutuallyExclusive.</summary>
    [JsonPropertyName("variant")]
    public string? Variant { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "ChoicePicker",
        ClrType = typeof(ChoicePickerComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(
            ["value", "options", "displayStyle", "filterable", "variant"],
            StringComparer.Ordinal
        ),
        Read = static (root, id, options) => new ChoicePickerComponent
        {
            Id = id,
            Value = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "value", options),
            Options = ComponentCodecHelpers.ReadOptional<ChoiceOption[]>(root, "options", options),
            DisplayStyle = ComponentCodecHelpers.GetOptionalString(root, "displayStyle", id),
            Filterable = ComponentCodecHelpers.GetOptionalBoolean(root, "filterable", id),
            Variant = ComponentCodecHelpers.GetOptionalString(root, "variant", id),
        },
        Write = static (writer, value, options) =>
        {
            var component = (ChoicePickerComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "value", component.Value, options);
            ComponentCodecHelpers.WriteOptional(writer, "options", component.Options, options);
            ComponentCodecHelpers.WriteOptionalString(writer, "displayStyle", component.DisplayStyle);
            ComponentCodecHelpers.WriteOptionalBoolean(writer, "filterable", component.Filterable);
            ComponentCodecHelpers.WriteOptionalString(writer, "variant", component.Variant);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Value is not null)
        {
            yield return this.Value;
        }

        if (this.Options is { } options)
        {
            foreach (ChoiceOption option in options)
            {
                if (option.Label is not null)
                {
                    yield return option.Label;
                }
            }
        }
    }
}
