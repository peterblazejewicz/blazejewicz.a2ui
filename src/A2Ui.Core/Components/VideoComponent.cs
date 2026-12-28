using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Video placeholder component.</summary>
public sealed record VideoComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Video";

    /// <summary>Video source URL.</summary>
    [JsonPropertyName("url")]
    public DynamicValue? Url { get; init; }

    /// <summary>Poster image URL displayed before the video plays (v1.0).</summary>
    [JsonPropertyName("posterUrl")]
    public DynamicValue? PosterUrl { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Video",
        ClrType = typeof(VideoComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["url", "posterUrl"], StringComparer.Ordinal),
        Read = static (root, id, options) => new VideoComponent
        {
            Id = id,
            Url = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "url", options),
            PosterUrl = ComponentCodecHelpers.ReadOptional<DynamicValue>(root, "posterUrl", options),
        },
        Write = static (writer, value, options) =>
        {
            VideoComponent component = (VideoComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "url", component.Url, options);
            ComponentCodecHelpers.WriteOptional(writer, "posterUrl", component.PosterUrl, options);
        },
    };

    /// <inheritdoc />
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Url is not null)
        {
            yield return this.Url;
        }

        if (this.PosterUrl is not null)
        {
            yield return this.PosterUrl;
        }
    }
}
