using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Core.Components;

/// <summary>Tabbed container component.</summary>
public sealed record TabsComponent : A2UiComponent
{
    /// <inheritdoc />
    [JsonIgnore]
    public override string Component => "Tabs";

    /// <summary>Tab definitions with title and child reference.</summary>
    [JsonPropertyName("tabs")]
    public TabDefinition[]? Tabs { get; init; }
}
