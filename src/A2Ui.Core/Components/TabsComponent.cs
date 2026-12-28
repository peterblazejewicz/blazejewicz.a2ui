using System.Collections.Frozen;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Core.Bindings;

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
    private protected override IEnumerable<DynamicValue> EnumerateComponentDynamicValues()
    {
        if (this.Tabs is { } tabs)
        {
            foreach (TabDefinition tab in tabs)
            {
                if (tab.Title is not null)
                {
                    yield return tab.Title;
                }
            }
        }
    }

    /// <inheritdoc />
    internal override IEnumerable<AdditionalChildReference> EnumerateAdditionalChildIds()
    {
        if (this.Tabs is { } tabs)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                if (!string.IsNullOrEmpty(tabs[i].Child))
                {
                    yield return new AdditionalChildReference(tabs[i].Child, $"tabs/{i}/child");
                }
            }
        }
    }

    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Tabs";

    /// <summary>Tab definitions with title and child reference.</summary>
    [JsonPropertyName("tabs")]
    public TabDefinition[]? Tabs { get; init; }
}
