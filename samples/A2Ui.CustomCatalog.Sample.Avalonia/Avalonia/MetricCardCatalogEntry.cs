using Avalonia;
using Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Avalonia;

/// <summary>Avalonia catalog entry rendering the custom <c>MetricCard</c> component via public APIs only.</summary>
public sealed class MetricCardCatalogEntry : ICatalogEntry
{
    /// <inheritdoc />
    public string ComponentType => SampleCustomCatalog.MetricCardType;

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var border = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Classes = { "sample-metric-card" },
        };
        this.Populate(border, component, context);
        return border;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        if (existing is not Border border)
        {
            return false;
        }

        this.Populate(border, component, context);
        return true;
    }

    private void Populate(Border border, A2UiComponent component, IRenderContext context)
    {
        if (component is not GenericComponent gc)
        {
            return;
        }

        MetricCardModel model = SampleCustomCatalog.ParseMetricCard(gc, context.ProtocolVersion);
        string title = context.Resolve(model.Title) ?? string.Empty;
        string value = context.Resolve(model.Value) ?? string.Empty;
        string? unit = model.Unit is not null ? context.Resolve(model.Unit) : null;
        string displayValue = string.IsNullOrEmpty(unit) ? value : $"{value} {unit}";

        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock { Text = title, Classes = { "sample-metric-title" } });
        panel.Children.Add(new TextBlock { Text = displayValue, Classes = { "sample-metric-value" } });
        panel.Children.Add(new TextBlock { Text = model.Trend, Classes = { "sample-metric-trend", model.Trend } });

        if (!string.IsNullOrEmpty(model.ChildId) && context.RenderChild(model.ChildId) is { } child)
        {
            if (child.Parent is Panel previousParent)
            {
                previousParent.Children.Remove(child);
            }

            panel.Children.Add(child);
        }

        border.Child = panel;
    }
}
