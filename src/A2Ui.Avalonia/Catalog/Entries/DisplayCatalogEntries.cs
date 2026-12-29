using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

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

/// <summary>A2UI "Video" → compact styled card with optional async safe poster thumbnail.</summary>
public sealed class VideoCatalogEntry(
    A2UiAvaloniaOptions? options = null,
    IA2UiImageLoader? imageLoader = null,
    ILogger<VideoCatalogEntry>? logger = null
) : ICatalogEntry
{
    private const double MaxCardHeight = 480;
    private const double MaxPosterHeight = 240;

    private readonly MediaUrlPolicy _policy = options?.GetEffectiveMediaUrlPolicy() ?? MediaUrlPolicy.Default;
    private readonly ILogger<VideoCatalogEntry> _logger = logger ?? NullLogger<VideoCatalogEntry>.Instance;
    private readonly A2UiAvaloniaOptions? _options = options;
    private readonly IA2UiImageLoader? _explicitImageLoader = imageLoader;
    private IA2UiImageLoader? _lazyImageLoader;

    private IA2UiImageLoader GetImageLoader() =>
        this._explicitImageLoader
        ?? (this._lazyImageLoader ??= new HttpA2UiImageLoader(
            mediaUrlPolicy: this._policy,
            logger: this._logger,
            baseUri: this._options?.ImageBaseUri
        ));

    /// <inheritdoc />
    public string ComponentType => "Video";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (VideoComponent)component;
        string? posterUrl = context.Resolve(typed.PosterUrl);
        var content = new StackPanel { Orientation = Orientation.Vertical, Classes = { "MediaCardContent" } };
        var summary = new TextBlock
        {
            Text = this.FormatSummary(context.Resolve(typed.Url), posterUrl),
            Classes = { "Caption" },
            TextWrapping = TextWrapping.Wrap,
        };
        content.Children.Add(summary);

        var card = new Border
        {
            Classes = { "Card", "MediaCard" },
            MaxHeight = MaxCardHeight,
            Child = content,
        };

        this.SyncPoster(content, posterUrl, context.SurfaceCancellation);
        return card;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (VideoComponent)component;
        if (existing is not Border { Child: StackPanel content } || !existing.Classes.Contains("MediaCard"))
        {
            return false;
        }

        TextBlock? summary = content.Children.OfType<TextBlock>().FirstOrDefault();
        if (summary is null)
        {
            return false;
        }

        string? posterUrl = context.Resolve(typed.PosterUrl);
        summary.Text = this.FormatSummary(context.Resolve(typed.Url), posterUrl);
        this.SyncPoster(content, posterUrl, context.SurfaceCancellation);
        return true;
    }

    private string FormatSummary(string? url, string? poster)
    {
        string urlText = this._policy.FormatSafeUrl(url);
        string? posterText = poster is not null ? this._policy.FormatSafeUrl(poster) : null;
        return posterText is not null ? $"[Video: {urlText}, Poster: {posterText}]" : $"[Video: {urlText}]";
    }

    private void SyncPoster(StackPanel content, string? posterUrl, CancellationToken ct)
    {
        Image? existingPoster = content.Children.OfType<Image>().FirstOrDefault();
        if (posterUrl is null || !this._policy.IsAllowed(posterUrl, out Uri? safeUri))
        {
            RemovePoster(content, existingPoster);
            return;
        }

        if (
            existingPoster?.Source is not null
            && string.Equals(existingPoster.Tag as string, posterUrl, StringComparison.Ordinal)
        )
        {
            return;
        }

        Image posterImage = existingPoster ?? new Image
        {
            MaxHeight = MaxPosterHeight,
            Stretch = Stretch.UniformToFill,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        if (existingPoster is not null && !string.Equals(existingPoster.Tag as string, posterUrl, StringComparison.Ordinal))
        {
            (existingPoster.Source as Bitmap)?.Dispose();
            existingPoster.Source = null;
        }

        posterImage.Tag = posterUrl;

        if (existingPoster is null)
        {
            content.Children.Insert(0, posterImage);
        }

        _ = this.LoadPosterAsync(content, posterImage, posterUrl, safeUri, ct);
    }

    private static void RemovePoster(StackPanel content, Image? posterImage)
    {
        if (posterImage is null)
        {
            return;
        }

        (posterImage.Source as Bitmap)?.Dispose();
        posterImage.Source = null;
        posterImage.Tag = null;
        content.Children.Remove(posterImage);
    }

    private async Task LoadPosterAsync(StackPanel content, Image img, string url, Uri safeUri, CancellationToken ct)
    {
        bool loaded = false;
        try
        {
            int maxBytes = this._options?.MaxImageBytes is > 0
                ? this._options.MaxImageBytes
                : A2UiAvaloniaOptions.DefaultMaxImageBytes;

            Bitmap? bitmap = await this.GetImageLoader().LoadAsync(safeUri, maxBytes, ct).ConfigureAwait(false);
            if (bitmap is null)
            {
                return;
            }

            loaded = true;
#pragma warning disable CA2007
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (ct.IsCancellationRequested || !string.Equals(img.Tag as string, url, StringComparison.Ordinal))
                {
                    bitmap.Dispose();
                    return;
                }

                var old = img.Source as Bitmap;
                img.Source = bitmap;
                old?.Dispose();
            });
#pragma warning restore CA2007
        }
        catch (OperationCanceledException)
        {
            // Intentionally cancelled — not an error.
        }
        catch (Exception ex)
        {
            MediaLog.FailedToLoadImage(this._logger, HttpA2UiImageLoader.SanitizeUrlForLog(safeUri), ex);
        }
        finally
        {
            if (!loaded && !ct.IsCancellationRequested)
            {
#pragma warning disable CA2007
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (string.Equals(img.Tag as string, url, StringComparison.Ordinal) && img.Source is null)
                    {
                        RemovePoster(content, img);
                    }
                });
#pragma warning restore CA2007
            }
        }
    }
}

/// <summary>A2UI "AudioPlayer" → compact styled card showing description and safe URL summary.</summary>
public sealed class AudioPlayerCatalogEntry(A2UiAvaloniaOptions? options = null) : ICatalogEntry
{
    private const double MaxCardHeight = 480;

    private readonly MediaUrlPolicy _policy = options?.GetEffectiveMediaUrlPolicy() ?? MediaUrlPolicy.Default;

    /// <inheritdoc />
    public string ComponentType => "AudioPlayer";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (AudioPlayerComponent)component;
        var content = new StackPanel { Orientation = Orientation.Vertical, Classes = { "MediaCardContent" } };
        this.PopulateContent(content, typed, context);

        return new Border
        {
            Classes = { "Card", "MediaCard" },
            MaxHeight = MaxCardHeight,
            Child = content,
        };
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (AudioPlayerComponent)component;
        if (existing is not Border { Child: StackPanel content } || !existing.Classes.Contains("MediaCard"))
        {
            return false;
        }

        this.PopulateContent(content, typed, context);
        return true;
    }

    private void PopulateContent(StackPanel content, AudioPlayerComponent typed, IRenderContext context)
    {
        content.Children.Clear();
        string? description = context.Resolve(typed.Description);
        if (!string.IsNullOrWhiteSpace(description))
        {
            content.Children.Add(new TextBlock
            {
                Text = description,
                Classes = { "Body" },
                TextWrapping = TextWrapping.Wrap,
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = this.FormatText(typed, context),
            Classes = { "Caption" },
            TextWrapping = TextWrapping.Wrap,
        });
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
