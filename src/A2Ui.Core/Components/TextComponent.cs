using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Text display component.</summary>
public sealed record TextComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Text";

    /// <summary>Text variant: <c>caption</c> or <c>body</c> in v1.0 (<c>h1</c>–<c>h5</c> are supported in v0.9/v0.9.1 only and rejected in v1.0).</summary>
    [JsonPropertyName("variant")]
    public string? Variant { get; init; }

    /// <summary>Descriptive text for the component.</summary>
    [JsonPropertyName("description")]
    public DynamicValue? Description { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Text",
        ClrType = typeof(TextComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["variant", "description"], StringComparer.Ordinal),
        Read = static (root, id, options) => new TextComponent
        {
            Id = id,
            Variant = ComponentCodecHelpers.GetOptionalString(root, "variant", id),
            Description = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "description", options),
        },
        Write = static (writer, value, options) =>
        {
            TextComponent component = (TextComponent)value;
            ComponentCodecHelpers.WriteOptionalString(writer, "variant", component.Variant);
            ComponentCodecHelpers.WriteOptional(writer, "description", component.Description, options);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Description is not null)
        {
            yield return this.Description;
        }
    }
}
