using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Blazejewicz.A2Ui.Avalonia.Themes;

/// <summary>
/// Compiled default styles for <c>Blazejewicz.A2Ui.Avalonia</c> controls.
/// Trim-safe and NativeAOT-safe alternative to URI-based <c>StyleInclude</c> loading.
/// </summary>
public sealed partial class A2UiDefaultStyles : Styles
{
    /// <summary>Initializes a new instance of <see cref="A2UiDefaultStyles"/>.</summary>
    public A2UiDefaultStyles() => AvaloniaXamlLoader.Load(this);
}
