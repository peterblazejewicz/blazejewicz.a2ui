using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>A2UI "Icon" → PathIcon using validated SVG paths (with Unicode glyph fallback for unknown names).</summary>
public sealed class IconCatalogEntry(A2UiAvaloniaOptions? options = null) : ICatalogEntry
{
    private readonly IIconPathProvider? _iconPathProvider = options?.IconPathProvider;

    /// <inheritdoc />
    public string ComponentType => "Icon";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (IconComponent)component;
        string? resolved = context.Resolve(typed.Name);
        if (IconResolver.TryResolveSvgPath(typed.Name, resolved, out string? svgPath, this._iconPathProvider))
        {
            return new PathIcon
            {
                Data = ParseGeometry(svgPath),
                Width = 24,
                Height = 24,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        return new TextBlock
        {
            Text = IconResolver.ResolveGlyph(resolved),
            FontSize = 24,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (IconComponent)component;
        string? resolved = context.Resolve(typed.Name);
        if (IconResolver.TryResolveSvgPath(typed.Name, resolved, out string? svgPath, this._iconPathProvider))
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
        bool isVertical = axis is "vertical";
        separator.Classes.Set("DividerVertical", isVertical);
        separator.Classes.Set("DividerHorizontal", !isVertical);
        if (isVertical)
        {
            separator.Width = 1;
            separator.ClearValue(Layoutable.HeightProperty);
            separator.HorizontalAlignment = HorizontalAlignment.Center;
            separator.VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            separator.ClearValue(Layoutable.WidthProperty);
            separator.ClearValue(Layoutable.HeightProperty);
            separator.HorizontalAlignment = HorizontalAlignment.Stretch;
            separator.VerticalAlignment = VerticalAlignment.Center;
        }
    }
}

/// <summary>A2UI "Video" → placeholder (Avalonia has no native video control).</summary>
public sealed class VideoCatalogEntry(A2UiAvaloniaOptions? options = null) : ICatalogEntry
{
    private readonly MediaUrlPolicy _policy = options?.GetEffectiveMediaUrlPolicy() ?? MediaUrlPolicy.Default;

    /// <inheritdoc />
    public string ComponentType => "Video";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (VideoComponent)component;
        string urlText = this._policy.FormatSafeUrl(context.Resolve(typed.Url));
        string? poster = context.Resolve(typed.PosterUrl);
        string? posterText = poster is not null ? this._policy.FormatSafeUrl(poster) : null;
        string text = posterText is not null ? $"[Video: {urlText}, Poster: {posterText}]" : $"[Video: {urlText}]";
        return new TextBlock { Text = text, Classes = { "Caption" }, TextWrapping = TextWrapping.Wrap };
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (VideoComponent)component;
        if (existing is not TextBlock tb)
        {
            return false;
        }

        string urlText = this._policy.FormatSafeUrl(context.Resolve(typed.Url));
        string? poster = context.Resolve(typed.PosterUrl);
        string? posterText = poster is not null ? this._policy.FormatSafeUrl(poster) : null;
        tb.Text = posterText is not null ? $"[Video: {urlText}, Poster: {posterText}]" : $"[Video: {urlText}]";
        return true;
    }
}

/// <summary>A2UI "AudioPlayer" → placeholder (Avalonia has no native audio control).</summary>
public sealed class AudioPlayerCatalogEntry(A2UiAvaloniaOptions? options = null) : ICatalogEntry
{
    private readonly MediaUrlPolicy _policy = options?.GetEffectiveMediaUrlPolicy() ?? MediaUrlPolicy.Default;

    /// <inheritdoc />
    public string ComponentType => "AudioPlayer";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (AudioPlayerComponent)component;
        return new TextBlock { Text = this.FormatText(typed, context), Classes = { "Caption" }, TextWrapping = TextWrapping.Wrap };
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (AudioPlayerComponent)component;
        if (existing is not TextBlock tb)
        {
            return false;
        }

        tb.Text = this.FormatText(typed, context);
        return true;
    }

    private string FormatText(AudioPlayerComponent typed, IRenderContext context)
    {
        string urlText = this._policy.FormatSafeUrl(context.Resolve(typed.Url));
        string? description = context.Resolve(typed.Description);
        return !string.IsNullOrWhiteSpace(description)
            ? $"[AudioPlayer: {description} ({urlText})]"
            : $"[AudioPlayer: {urlText}]";
    }
}
