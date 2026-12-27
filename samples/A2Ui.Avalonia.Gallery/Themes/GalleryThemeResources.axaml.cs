using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Blazejewicz.A2Ui.Avalonia.Gallery.Themes;

/// <summary>
/// Compiled Light and Dark shell brush dictionaries for the Avalonia Gallery sample.
/// </summary>
public sealed class GalleryThemeResources : ResourceDictionary
{
    /// <summary>Initializes a new instance of <see cref="GalleryThemeResources"/>.</summary>
    public GalleryThemeResources() => AvaloniaXamlLoader.Load(this);
}
