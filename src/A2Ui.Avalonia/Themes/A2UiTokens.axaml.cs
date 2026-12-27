using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Blazejewicz.A2Ui.Avalonia.Themes;

/// <summary>
/// Compiled Fluent 2 design token resources for <c>Blazejewicz.A2Ui.Avalonia</c>.
/// </summary>
public sealed partial class A2UiTokens : ResourceDictionary
{
    /// <summary>Initializes a new instance of <see cref="A2UiTokens"/>.</summary>
    public A2UiTokens() => AvaloniaXamlLoader.Load(this);
}
