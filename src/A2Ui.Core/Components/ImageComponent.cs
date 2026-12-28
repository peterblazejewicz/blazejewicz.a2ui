using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Image display component.</summary>
public sealed record ImageComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Image";

    /// <summary>Image source URL.</summary>
    [JsonPropertyName("url")]
    public DynamicValue? Url { get; init; }

    /// <summary>Descriptive text (alt text) for the image.</summary>
    [JsonPropertyName("description")]
    public DynamicValue? Description { get; init; }

    /// <summary>Image fit mode: contain, cover, fill, none, scaleDown.</summary>
    [JsonPropertyName("fit")]
    public string? Fit { get; init; }

    /// <summary>Image variant: icon, avatar, smallFeature, etc.</summary>
    [JsonPropertyName("variant")]
    public string? Variant { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Image",
        ClrType = typeof(ImageComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["url", "description", "fit", "variant"], StringComparer.Ordinal),
        Read = static (root, id, options) => new ImageComponent
        {
            Id = id,
            Url = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "url", options),
            Description = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "description", options),
            Fit = ComponentCodecHelpers.GetOptionalString(root, "fit", id),
            Variant = ComponentCodecHelpers.GetOptionalString(root, "variant", id),
        },
        Write = static (writer, value, options) =>
        {
            ImageComponent component = (ImageComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "url", component.Url, options);
            ComponentCodecHelpers.WriteOptional(writer, "description", component.Description, options);
            ComponentCodecHelpers.WriteOptionalString(writer, "fit", component.Fit);
            ComponentCodecHelpers.WriteOptionalString(writer, "variant", component.Variant);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Url is not null)
        {
            yield return this.Url;
        }

        if (this.Description is not null)
        {
            yield return this.Description;
        }
    }
}
