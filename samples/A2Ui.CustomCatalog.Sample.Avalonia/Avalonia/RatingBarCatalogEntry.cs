using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using ICatalogEntry = Blazejewicz.A2Ui.Avalonia.Catalog.ICatalogEntry;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Avalonia;

/// <summary>Avalonia catalog entry rendering the interactive custom <c>RatingBar</c> component via public APIs only.</summary>
public sealed class RatingBarCatalogEntry : ICatalogEntry
{
    private sealed class RatingState(GenericComponent component, RatingBarModel model, IRenderContext context)
    {
        public GenericComponent Component { get; set; } = component;
        public RatingBarModel Model { get; set; } = model;
        public IRenderContext Context { get; set; } = context;
    }

    /// <inheritdoc />
    public string ComponentType => SampleCustomCatalog.RatingBarType;

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var panel = new StackPanel { Spacing = 4, Classes = { "sample-rating-bar" } };
        this.Populate(panel, component, context);
        return panel;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        if (existing is not StackPanel panel)
        {
            return false;
        }

        this.Populate(panel, component, context);
        return true;
    }

    private void Populate(StackPanel panel, A2UiComponent component, IRenderContext context)
    {
        if (component is not GenericComponent gc)
        {
            return;
        }

        RatingBarModel model = SampleCustomCatalog.ParseRatingBar(gc, context.ProtocolVersion);
        panel.Tag = new RatingState(gc, model, context);
        panel.Children.Clear();

        string label = context.Resolve(model.Label) ?? string.Empty;
        if (!string.IsNullOrEmpty(label))
        {
            panel.Children.Add(new TextBlock { Text = label, Classes = { "sample-rating-label" } });
        }

        int currentValue = 0;
        if (int.TryParse(context.Resolve(model.Value), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            currentValue = parsed;
        }

        bool checksPassing = context.EvaluationContext is null
            || CheckEvaluator.AllChecksPassing(gc, context.EvaluationContext);

        var row = new StackPanel { Orientation = global::Avalonia.Layout.Orientation.Horizontal, Spacing = 4 };
        for (int i = 1; i <= model.Max; i++)
        {
            int ratingValue = i;
            var btn = new Button
            {
                Content = ratingValue.ToString(CultureInfo.InvariantCulture),
                IsEnabled = checksPassing,
                Classes = { "sample-rating-star" },
            };
            if (ratingValue <= currentValue)
            {
                btn.Classes.Add("sample-rating-star--active");
            }

            AutomationProperties.SetName(btn, $"Rate {ratingValue} of {model.Max}");
            btn.Click += (_, _) =>
            {
                if (panel.Tag is not RatingState s)
                {
                    return;
                }

                if (s.Model.Value?.BindingPath is { } bindingPath)
                {
                    s.Context.UpdateDataModel(bindingPath, InputValueCodec.SerializeNumber(ratingValue), s.Component.Id);
                }

                if (s.Model.Action is { } action)
                {
                    s.Context.DispatchAction(s.Component, action);
                }
            };
            row.Children.Add(btn);
        }

        panel.Children.Add(row);
    }
}
