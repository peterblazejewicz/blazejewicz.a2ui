using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Actions;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Clickable button component.</summary>
public sealed record ButtonComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Button";

    /// <summary>Button variant: default, primary, borderless.</summary>
    [JsonPropertyName("variant")]
    public string? Variant { get; init; }

    /// <summary>Action triggered on click.</summary>
    [JsonPropertyName("action")]
    public ComponentAction? Action { get; init; }

    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Button",
        ClrType = typeof(ButtonComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["variant", "action"], StringComparer.Ordinal),
        Read = static (root, id, options) => new ButtonComponent
        {
            Id = id,
            Variant = ComponentCodecHelpers.GetOptionalString(root, "variant", id),
            Action = ComponentCodecHelpers.ReadOptional<ComponentAction>(root, "action", options),
        },
        Write = static (writer, value, options) =>
        {
            var component = (ButtonComponent)value;
            ComponentCodecHelpers.WriteOptionalString(writer, "variant", component.Variant);
            ComponentCodecHelpers.WriteOptional(writer, "action", component.Action, options);
        },
    };
}
