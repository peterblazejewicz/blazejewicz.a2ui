using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>A2UI "Icon" → TextBlock with Unicode icon mapping.</summary>
public sealed class IconCatalogEntry : ICatalogEntry
{
    /// <inheritdoc />
    public string ComponentType => "Icon";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (IconComponent)component;
        string? resolved = context.Resolve(typed.Name);
        if (IconResolver.TryExtractSvgPath(typed.Name, resolved, out string? svgPath))
        {
            return new PathIcon
            {
                Data = ParseGeometry(svgPath),
                Width = 20,
                Height = 20,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        return new TextBlock
        {
            Text = IconResolver.ResolveGlyph(resolved),
            FontSize = 20,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (IconComponent)component;
        string? resolved = context.Resolve(typed.Name);
        if (IconResolver.TryExtractSvgPath(typed.Name, resolved, out string? svgPath))
        {
            if (existing is not PathIcon pathIcon)
            {
                return false;
            }

            pathIcon.Data = ParseGeometry(svgPath);
            return true;
        }

        if (existing is not TextBlock tb)
        {
            return false;
        }

        tb.Text = IconResolver.ResolveGlyph(resolved);
        return true;
    }

    private static StreamGeometry? ParseGeometry(string svgPath)
    {
        try
        {
            return StreamGeometry.Parse(svgPath);
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>A2UI "Divider" → Separator.</summary>
public sealed class DividerCatalogEntry : ICatalogEntry
{
    /// <inheritdoc />
    public string ComponentType => "Divider";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (DividerComponent)component;
        var separator = new Separator();
        ApplyAxis(separator, typed.Axis);
        return separator;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (DividerComponent)component;
        if (existing is not Separator sep)
        {
            return false;
        }

        ApplyAxis(sep, typed.Axis);
        return true;
    }

    private static void ApplyAxis(Separator separator, string? axis)
    {
        if (axis is "vertical")
        {
            separator.Width = 1;
            separator.Height = double.NaN;
            separator.Margin = new Thickness(4, 0);
            separator.HorizontalAlignment = HorizontalAlignment.Center;
            separator.VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            separator.Width = double.NaN;
            separator.Height = double.NaN;
            separator.Margin = new Thickness(0, 4);
            separator.HorizontalAlignment = HorizontalAlignment.Stretch;
            separator.VerticalAlignment = VerticalAlignment.Center;
        }
    }
}

/// <summary>A2UI "Video" → placeholder (Avalonia has no native video control).</summary>
public sealed class VideoCatalogEntry(A2UiAvaloniaOptions? options = null) : ICatalogEntry
{
    private readonly A2UiAvaloniaOptions? _options = options;

    /// <inheritdoc />
    public string ComponentType => "Video";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (VideoComponent)component;
        var schemes = this._options?.AllowedMediaSchemes;
        string urlText = MediaSecurityHelper.FormatSafeUrl(context.Resolve(typed.Url), schemes);
        string? poster = context.Resolve(typed.PosterUrl);
        string? posterText = poster is not null ? MediaSecurityHelper.FormatSafeUrl(poster, schemes) : null;
        string text = posterText is not null ? $"[Video: {urlText}, Poster: {posterText}]" : $"[Video: {urlText}]";
        return new TextBlock { Text = text, Classes = { "Caption" } };
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (VideoComponent)component;
        if (existing is not TextBlock tb)
        {
            return false;
        }

        var schemes = this._options?.AllowedMediaSchemes;
        string urlText = MediaSecurityHelper.FormatSafeUrl(context.Resolve(typed.Url), schemes);
        string? poster = context.Resolve(typed.PosterUrl);
        string? posterText = poster is not null ? MediaSecurityHelper.FormatSafeUrl(poster, schemes) : null;
        tb.Text = posterText is not null ? $"[Video: {urlText}, Poster: {posterText}]" : $"[Video: {urlText}]";
        return true;
    }
}

/// <summary>A2UI "AudioPlayer" → placeholder (Avalonia has no native audio control).</summary>
public sealed class AudioPlayerCatalogEntry(A2UiAvaloniaOptions? options = null) : ICatalogEntry
{
    private readonly A2UiAvaloniaOptions? _options = options;

    /// <inheritdoc />
    public string ComponentType => "AudioPlayer";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (AudioPlayerComponent)component;
        string urlText = MediaSecurityHelper.FormatSafeUrl(context.Resolve(typed.Url), this._options?.AllowedMediaSchemes);
        return new TextBlock { Text = $"[AudioPlayer: {urlText}]", Classes = { "Caption" } };
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (AudioPlayerComponent)component;
        if (existing is not TextBlock tb)
        {
            return false;
        }

        string urlText = MediaSecurityHelper.FormatSafeUrl(context.Resolve(typed.Url), this._options?.AllowedMediaSchemes);
        tb.Text = $"[AudioPlayer: {urlText}]";
        return true;
    }
}
