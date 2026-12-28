using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Audio player placeholder component.</summary>
public sealed record AudioPlayerComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "AudioPlayer";

    /// <summary>Audio source URL.</summary>
    [JsonPropertyName("url")]
    public DynamicValue? Url { get; init; }

    /// <summary>Descriptive text for the audio content.</summary>
    [JsonPropertyName("description")]
    public DynamicValue? Description { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "AudioPlayer",
        ClrType = typeof(AudioPlayerComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["url", "description"], StringComparer.Ordinal),
        Read = static (root, id, options) => new AudioPlayerComponent
        {
            Id = id,
            Url = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "url", options),
            Description = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "description", options),
        },
        Write = static (writer, value, options) =>
        {
            AudioPlayerComponent component = (AudioPlayerComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "url", component.Url, options);
            ComponentCodecHelpers.WriteOptional(writer, "description", component.Description, options);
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
