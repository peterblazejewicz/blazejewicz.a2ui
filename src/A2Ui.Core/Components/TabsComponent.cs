using System.Collections.Frozen;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Tabbed container component.</summary>
public sealed record TabsComponent : A2UiComponent
{
    internal static ComponentCodec Codec { get; } = new()
    {
        ComponentType = "Tabs",
        ClrType = typeof(TabsComponent),
        ConsumedProperties = FrozenSet.ToFrozenSet(["tabs"], StringComparer.Ordinal),
        Read = static (root, id, options) => new TabsComponent
        {
            Id = id,
            Tabs = ComponentCodecHelpers.ReadOptional<TabDefinition[]>(root, "tabs", options),
        },
        Write = static (writer, value, options) =>
        {
            var component = (TabsComponent)value;
            ComponentCodecHelpers.WriteOptional(writer, "tabs", component.Tabs, options);
        },
    };

    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Tabs";

    /// <summary>Tab definitions with title and child reference.</summary>
    [JsonPropertyName("tabs")]
    public TabDefinition[]? Tabs { get; init; }
}
