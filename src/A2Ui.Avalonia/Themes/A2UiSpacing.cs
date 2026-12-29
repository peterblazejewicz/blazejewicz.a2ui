using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;

namespace Blazejewicz.A2Ui.Avalonia.Themes;

/// <summary>
/// Attached properties that convert scalar <see cref="double"/> spacing tokens into
/// <see cref="Thickness"/> padding and margin values at <see cref="BindingPriority.Style"/>.
/// </summary>
internal static class A2UiSpacing
{
    public static readonly AttachedProperty<double> UniformPaddingProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("UniformPadding", typeof(A2UiSpacing), double.NaN);

    public static readonly AttachedProperty<double> TopPaddingProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("TopPadding", typeof(A2UiSpacing), double.NaN);

    public static readonly AttachedProperty<double> VerticalMarginProperty =
        AvaloniaProperty.RegisterAttached<Layoutable, double>("VerticalMargin", typeof(A2UiSpacing), double.NaN);

    public static readonly AttachedProperty<double> HorizontalMarginProperty =
        AvaloniaProperty.RegisterAttached<Layoutable, double>("HorizontalMargin", typeof(A2UiSpacing), double.NaN);

    private static readonly AttachedProperty<IDisposable?> s_paddingHandleProperty =
        AvaloniaProperty.RegisterAttached<Control, IDisposable?>("PaddingHandle", typeof(A2UiSpacing));

    private static readonly AttachedProperty<IDisposable?> s_marginHandleProperty =
        AvaloniaProperty.RegisterAttached<Layoutable, IDisposable?>("MarginHandle", typeof(A2UiSpacing));

    static A2UiSpacing()
    {
        UniformPaddingProperty.Changed.AddClassHandler<Control>(OnUniformPaddingChanged);
        TopPaddingProperty.Changed.AddClassHandler<Control>(OnTopPaddingChanged);
        VerticalMarginProperty.Changed.AddClassHandler<Layoutable>(OnAxisMarginChanged);
        HorizontalMarginProperty.Changed.AddClassHandler<Layoutable>(OnAxisMarginChanged);
    }

    public static double GetUniformPadding(Control element) => element.GetValue(UniformPaddingProperty);

    public static void SetUniformPadding(Control element, double value) => element.SetValue(UniformPaddingProperty, value);

    public static double GetTopPadding(Control element) => element.GetValue(TopPaddingProperty);

    public static void SetTopPadding(Control element, double value) => element.SetValue(TopPaddingProperty, value);

    public static double GetVerticalMargin(Layoutable element) => element.GetValue(VerticalMarginProperty);

    public static void SetVerticalMargin(Layoutable element, double value) => element.SetValue(VerticalMarginProperty, value);

    public static double GetHorizontalMargin(Layoutable element) => element.GetValue(HorizontalMarginProperty);

    public static void SetHorizontalMargin(Layoutable element, double value) => element.SetValue(HorizontalMarginProperty, value);

    private static void OnUniformPaddingChanged(Control control, AvaloniaPropertyChangedEventArgs args)
    {
        double value = args.GetNewValue<double>();
        Thickness? thickness = double.IsNaN(value) ? null : new Thickness(value);
        switch (control)
        {
            case Border border:
                ApplyThickness(border, Decorator.PaddingProperty, s_paddingHandleProperty, thickness);
                break;
            case TemplatedControl templated:
                ApplyThickness(templated, TemplatedControl.PaddingProperty, s_paddingHandleProperty, thickness);
                break;
        }
    }

    private static void OnTopPaddingChanged(Control control, AvaloniaPropertyChangedEventArgs args)
    {
        double value = args.GetNewValue<double>();
        Thickness? thickness = double.IsNaN(value) ? null : new Thickness(0, value, 0, 0);
        switch (control)
        {
            case Border border:
                ApplyThickness(border, Decorator.PaddingProperty, s_paddingHandleProperty, thickness);
                break;
            case TemplatedControl templated:
                ApplyThickness(templated, TemplatedControl.PaddingProperty, s_paddingHandleProperty, thickness);
                break;
            case ContentPresenter presenter:
                ApplyThickness(presenter, ContentPresenter.PaddingProperty, s_paddingHandleProperty, thickness);
                break;
        }
    }

    private static void OnAxisMarginChanged(Layoutable layoutable, AvaloniaPropertyChangedEventArgs _)
    {
        double horizontal = GetHorizontalMargin(layoutable);
        double vertical = GetVerticalMargin(layoutable);
        Thickness? thickness = double.IsNaN(horizontal) && double.IsNaN(vertical)
            ? null
            : new Thickness(
                double.IsNaN(horizontal) ? 0 : horizontal,
                double.IsNaN(vertical) ? 0 : vertical
            );
        ApplyThickness(layoutable, Layoutable.MarginProperty, s_marginHandleProperty, thickness);
    }

    private static void ApplyThickness(
        AvaloniaObject target,
        StyledProperty<Thickness> property,
        AttachedProperty<IDisposable?> handleProperty,
        Thickness? value
    )
    {
        // Dispose the previous style-priority handle so clearing never touches LocalValue.
        target.GetValue(handleProperty)?.Dispose();
        if (value is { } thickness)
        {
            IDisposable? handle = target.SetValue(property, thickness, BindingPriority.Style);
            target.SetValue(handleProperty, handle);
        }
        else
        {
            target.ClearValue(handleProperty);
        }
    }
}
