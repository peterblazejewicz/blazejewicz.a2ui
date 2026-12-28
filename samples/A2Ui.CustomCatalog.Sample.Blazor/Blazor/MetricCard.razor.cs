using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Core.Components;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;

/// <summary>Strict-CSP Blazor component rendering the custom <c>MetricCard</c> catalog item.</summary>
public sealed partial class MetricCard : ComponentBase, IA2UiComponent
{
    /// <summary>Gets or sets the per-node A2UI rendering context.</summary>
    [Parameter]
    [EditorRequired]
    public A2UiComponentContext Context { get; set; } = default!;

    private MetricCardModel? Model =>
        this.Context.Component is GenericComponent gc
            ? SampleCustomCatalog.ParseMetricCard(gc, this.Context.Surface.Version)
            : null;
}
