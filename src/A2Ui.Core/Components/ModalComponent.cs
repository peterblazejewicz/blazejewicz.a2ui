using System.Collections.Frozen;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Modal dialog component.</summary>
public sealed record ModalComponent : A2UiComponent
{
    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Modal",
        ClrType = typeof(ModalComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["trigger", "content"], StringComparer.Ordinal),
        Read = static (root, id, _) => new ModalComponent
        {
            Id = id,
            Trigger = ComponentCodecHelpers.GetOptionalString(root, "trigger", id),
            Content = ComponentCodecHelpers.GetOptionalString(root, "content", id),
        },
        Write = static (writer, value, _) =>
        {
            var component = (ModalComponent)value;
            ComponentCodecHelpers.WriteOptionalString(writer, "trigger", component.Trigger);
            ComponentCodecHelpers.WriteOptionalString(writer, "content", component.Content);
        },
    };

    /// <inheritdoc />
    internal override IEnumerable<AdditionalChildReference> EnumerateAdditionalChildIds()
    {
        if (!string.IsNullOrEmpty(this.Trigger))
        {
            yield return new AdditionalChildReference(this.Trigger, "trigger");
        }

        if (!string.IsNullOrEmpty(this.Content))
        {
            yield return new AdditionalChildReference(this.Content, "content");
        }
    }

    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Modal";

    /// <summary>ID of the trigger component that opens the modal.</summary>
    [JsonPropertyName("trigger")]
    public string? Trigger { get; init; }

    /// <summary>ID of the content component displayed inside the modal.</summary>
    [JsonPropertyName("content")]
    public string? Content { get; init; }
}
