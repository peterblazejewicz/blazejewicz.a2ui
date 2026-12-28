using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Text input field component.</summary>
public sealed record TextFieldComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "TextField";

    /// <summary>Current input value (bound to data model).</summary>
    [JsonPropertyName("value")]
    public DynamicValue? Value { get; init; }

    /// <summary>Placeholder text displayed when the input is empty (v1.0).</summary>
    [JsonPropertyName("placeholder")]
    public DynamicValue? Placeholder { get; init; }

    /// <summary>Client-side validation regular expression.</summary>
    [JsonPropertyName("validationRegexp")]
    public string? ValidationRegexp { get; init; }

    /// <summary>TextField variant: longText, number, shortText, obscured.</summary>
    [JsonPropertyName("variant")]
    public string? Variant { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "TextField",
        ClrType = typeof(TextFieldComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(
            ["value", "placeholder", "validationRegexp", "variant"],
            StringComparer.Ordinal
        ),
        Read = static (root, id, options) => new TextFieldComponent
        {
            Id = id,
            Value = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "value", options),
            Placeholder = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "placeholder", options),
            ValidationRegexp = ComponentCodecHelpers.GetOptionalString(root, "validationRegexp", id),
            Variant = ComponentCodecHelpers.GetOptionalString(root, "variant", id),
        },
        Write = static (writer, value, options) =>
        {
            var component = (TextFieldComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "value", component.Value, options);
            ComponentCodecHelpers.WriteOptional(writer, "placeholder", component.Placeholder, options);
            ComponentCodecHelpers.WriteOptionalString(writer, "validationRegexp", component.ValidationRegexp);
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

        if (this.Placeholder is not null)
        {
            yield return this.Placeholder;
        }
    }
}
