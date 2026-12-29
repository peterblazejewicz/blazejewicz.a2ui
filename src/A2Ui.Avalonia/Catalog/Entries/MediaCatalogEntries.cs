using Avalonia;
using Avalonia.Automation;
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

/// <summary>A2UI "Image" → Avalonia Image. Loads from validated URLs asynchronously.</summary>
public sealed class ImageCatalogEntry : ICatalogEntry
{
    private readonly ILogger<ImageCatalogEntry> _logger;
    private readonly IA2UiImageLoader _imageLoader;
    private readonly A2UiAvaloniaOptions? _options;
    private readonly MediaUrlPolicy _mediaUrlPolicy;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageCatalogEntry"/> class.
    /// </summary>
    /// <param name="logger">Optional logger for image download diagnostics.</param>
    /// <param name="imageLoader">Optional image loader. When <see langword="null"/>, uses a lazy platform-aware <see cref="HttpA2UiImageLoader"/>.</param>
    /// <param name="options">Optional Avalonia renderer options controlling allowed schemes and size limits.</param>
    public ImageCatalogEntry(
        ILogger<ImageCatalogEntry>? logger = null,
        IA2UiImageLoader? imageLoader = null,
        A2UiAvaloniaOptions? options = null
    )
    {
        this._logger = logger ?? NullLogger<ImageCatalogEntry>.Instance;
        this._options = options;
        this._mediaUrlPolicy = options?.GetEffectiveMediaUrlPolicy() ?? MediaUrlPolicy.Default;
        this._imageLoader = imageLoader
            ?? new HttpA2UiImageLoader(
                mediaUrlPolicy: this._mediaUrlPolicy,
                logger: this._logger,
                baseUri: options?.ImageBaseUri
            );
    }

    /// <inheritdoc />
    public string ComponentType => "Image";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (ImageComponent)component;
        var img = new Image();
        ApplyVariantAndFit(img, typed.Variant, typed.Fit);
        ApplyDescription(img, typed, context);
        string? url = context.Resolve(typed.Url);
        if (url is not null && this._mediaUrlPolicy.IsAllowed(url, out Uri? safeUri))
        {
            img.Tag = url;
            _ = this.LoadImageAsync(img, url, safeUri, context.SurfaceCancellation);
        }
        return img;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (ImageComponent)component;
        if (existing is not Image img)
        {
            return false;
        }

        ApplyVariantAndFit(img, typed.Variant, typed.Fit);
        ApplyDescription(img, typed, context);

        string? url = context.Resolve(typed.Url);
        if (url is null)
        {
            img.Source = null;
            img.Tag = null;
            return true;
        }

        if (!this._mediaUrlPolicy.IsAllowed(url, out Uri? safeUri))
        {
            img.Source = null;
            img.Tag = null;
            return true;
        }

        // If the image already has a source and the URL tag matches, skip reload.
        if (img.Source is not null && (img.Tag as string) == url)
        {
            return true;
        }

        // URL changed or source not yet loaded — reload.
        img.Tag = url;
        _ = this.LoadImageAsync(img, url, safeUri, context.SurfaceCancellation);
        return true;
    }

    private static void ApplyVariantAndFit(Image img, string? variant, string? fit)
    {
        string normalizedVariant = variant switch
        {
            "icon" or "avatar" or "smallFeature" or "mediumFeature" or "largeFeature" or "header" => variant,
            _ => "mediumFeature",
        };

        img.Width = double.NaN;
        img.Height = double.NaN;
        img.MaxWidth = double.PositiveInfinity;
        img.MaxHeight = double.PositiveInfinity;
        img.Clip = null;
        img.HorizontalAlignment = HorizontalAlignment.Left;

        switch (normalizedVariant)
        {
            case "icon":
                img.Width = 24;
                img.Height = 24;
                break;
            case "avatar":
                img.Width = 40;
                img.Height = 40;
                img.Clip = new EllipseGeometry(new Rect(0, 0, 40, 40));
                break;
            case "smallFeature":
                img.MaxWidth = 100;
                break;
            case "mediumFeature":
                img.MaxWidth = 384;
                break;
            case "largeFeature":
                img.MaxHeight = 400;
                break;
            case "header":
                img.HorizontalAlignment = HorizontalAlignment.Stretch;
                img.Height = 200;
                break;
        }

        img.Stretch = fit switch
        {
            "cover" => Stretch.UniformToFill,
            "fill" => Stretch.Fill,
            "none" => Stretch.None,
            "scaleDown" => Stretch.Uniform,
            "contain" => Stretch.Uniform,
            _ when normalizedVariant is "avatar" or "header" => Stretch.UniformToFill,
            _ => Stretch.Uniform,
        };

        // Keep feature variants from upscaling small natural thumbnails beyond their source size.
        img.StretchDirection = normalizedVariant is "icon" or "avatar" or "header"
            ? StretchDirection.Both
            : StretchDirection.DownOnly;
    }

    private static void ApplyDescription(Image img, ImageComponent typed, IRenderContext context)
    {
        string? explicitLabel = typed.Accessibility?.Label is not null
            ? context.Resolve(typed.Accessibility.Label)
            : null;
        if (!string.IsNullOrEmpty(explicitLabel))
        {
            return;
        }

        string? description = context.Resolve(typed.Description);
        AutomationProperties.SetName(img, string.IsNullOrEmpty(description) ? null : description);
    }

    internal Task LoadImageAsync(Image img, string url, CancellationToken ct)
    {
        if (!this._mediaUrlPolicy.IsAllowed(url, out Uri? safeUri))
        {
            return Task.CompletedTask;
        }

        return this.LoadImageAsync(img, url, safeUri, ct);
    }

    private async Task LoadImageAsync(Image img, string url, Uri safeUri, CancellationToken ct)
    {
        try
        {
            int maxBytes = this._options?.MaxImageBytes is > 0
                ? this._options.MaxImageBytes
                : A2UiAvaloniaOptions.DefaultMaxImageBytes;

            Bitmap? bitmap = await this._imageLoader.LoadAsync(safeUri, maxBytes, ct).ConfigureAwait(false);
            if (bitmap is null)
            {
                return;
            }

            // Dispatcher.UIThread.InvokeAsync returns DispatcherOperation, not Task —
            // ConfigureAwait is not applicable.
#pragma warning disable CA2007
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                // Guard against out-of-order completion: another Update() may have
                // changed the target URL while this download was in flight.
                if ((img.Tag as string) != url)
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
    }
}

internal static partial class MediaLog
{
    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Failed to load image from '{Url}'")]
    public static partial void FailedToLoadImage(ILogger logger, string url, Exception exception);
}
