using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Blazejewicz.A2Ui.Avalonia.Themes;

/// <summary>
/// Opt-in compiled A2UI Composer theme overlay for <c>Blazejewicz.A2Ui.Avalonia</c> controls.
/// Mirrors upstream <c>a2ui-project/composer</c> <c>samples/shared/basic-catalog.css</c> design tokens
/// and paints the <see cref="Controls.A2UiSurface"/> background and padding.
/// Trim-safe and NativeAOT-safe.
/// </summary>
public sealed partial class A2UiComposerStyles : Styles
{
    /// <summary>Initializes a new instance of <see cref="A2UiComposerStyles"/>.</summary>
    public A2UiComposerStyles() => AvaloniaXamlLoader.Load(this);
}
