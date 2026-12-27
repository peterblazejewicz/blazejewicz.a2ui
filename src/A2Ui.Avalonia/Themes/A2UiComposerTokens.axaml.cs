using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Blazejewicz.A2Ui.Avalonia.Themes;

/// <summary>
/// Compiled A2UI Composer parity token overrides for <c>Blazejewicz.A2Ui.Avalonia</c>.
/// </summary>
public sealed partial class A2UiComposerTokens : ResourceDictionary
{
    /// <summary>Initializes a new instance of <see cref="A2UiComposerTokens"/>.</summary>
    public A2UiComposerTokens() => AvaloniaXamlLoader.Load(this);
}
