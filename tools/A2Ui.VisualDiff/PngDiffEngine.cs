using SkiaSharp;

namespace Blazejewicz.A2Ui.VisualDiff;

/// <summary>Result of comparing a single before/after PNG scenario pair.</summary>
internal sealed record VisualDiffEntry(
    string ScenarioId,
    string Renderer,
    int BeforeWidth,
    int BeforeHeight,
    int AfterWidth,
    int AfterHeight,
    bool DimensionMismatch,
    long TotalPixels,
    long ChangedPixels,
    double ChangedPercent,
    string BeforeDataUri,
    string AfterDataUri,
    string HeatmapDataUri
);

/// <summary>
/// Pure .NET RGBA pixel-by-pixel PNG comparator and heatmap generator backed by SkiaSharp.
/// </summary>
internal static class PngDiffEngine
{
    private const string PngDataUriPrefix = "data:image/png;base64,";

    public static VisualDiffEntry Compare(string scenarioId, string renderer, string? beforePath, string? afterPath)
    {
        byte[]? beforeBytes = beforePath is not null && File.Exists(beforePath) ? File.ReadAllBytes(beforePath) : null;
        byte[]? afterBytes = afterPath is not null && File.Exists(afterPath) ? File.ReadAllBytes(afterPath) : null;

        using SKBitmap? beforeBitmap = beforeBytes is not null ? DecodeNormalized(beforeBytes) : null;
        using SKBitmap? afterBitmap = afterBytes is not null ? DecodeNormalized(afterBytes) : null;

        int beforeWidth = beforeBitmap?.Width ?? 0;
        int beforeHeight = beforeBitmap?.Height ?? 0;
        int afterWidth = afterBitmap?.Width ?? 0;
        int afterHeight = afterBitmap?.Height ?? 0;

        int maxWidth = Math.Max(beforeWidth, afterWidth);
        int maxHeight = Math.Max(beforeHeight, afterHeight);
        bool dimensionMismatch = beforeBitmap is null || afterBitmap is null
            || beforeWidth != afterWidth || beforeHeight != afterHeight;

        long totalPixels = (long)maxWidth * maxHeight;
        long changedPixels = 0;

        using var heatmap = new SKBitmap(new SKImageInfo(
            Math.Max(1, maxWidth),
            Math.Max(1, maxHeight),
            SKColorType.Rgba8888,
            SKAlphaType.Unpremul
        ));
        ReadOnlySpan<byte> beforeSpan = beforeBitmap is not null ? beforeBitmap.GetPixelSpan() : [];
        ReadOnlySpan<byte> afterSpan = afterBitmap is not null ? afterBitmap.GetPixelSpan() : [];
        Span<byte> heatSpan = heatmap.GetPixelSpan();
        int beforeRowBytes = beforeBitmap?.RowBytes ?? 0;
        int afterRowBytes = afterBitmap?.RowBytes ?? 0;
        int heatRowBytes = heatmap.RowBytes;

        if (maxWidth > 0 && maxHeight > 0)
        {
            for (int y = 0; y < maxHeight; y++)
            {
                for (int x = 0; x < maxWidth; x++)
                {
                    bool inBefore = x < beforeWidth && y < beforeHeight;
                    bool inAfter = x < afterWidth && y < afterHeight;
                    int heatIdx = (y * heatRowBytes) + (x * 4);

                    if (!inBefore || !inAfter)
                    {
                        changedPixels++;
                        heatSpan[heatIdx] = 0xFF;
                        heatSpan[heatIdx + 1] = 0x00;
                        heatSpan[heatIdx + 2] = 0x55;
                        heatSpan[heatIdx + 3] = 0xFF;
                        continue;
                    }

                    int bIdx = (y * beforeRowBytes) + (x * 4);
                    int aIdx = (y * afterRowBytes) + (x * 4);
                    byte br = beforeSpan[bIdx];
                    byte bg = beforeSpan[bIdx + 1];
                    byte bb = beforeSpan[bIdx + 2];
                    byte ba = beforeSpan[bIdx + 3];

                    byte ar = afterSpan[aIdx];
                    byte ag = afterSpan[aIdx + 1];
                    byte ab = afterSpan[aIdx + 2];
                    byte aa = afterSpan[aIdx + 3];

                    if (br != ar || bg != ag || bb != ab || ba != aa)
                    {
                        changedPixels++;
                        heatSpan[heatIdx] = 0xFF;
                        heatSpan[heatIdx + 1] = 0x00;
                        heatSpan[heatIdx + 2] = 0x55;
                        heatSpan[heatIdx + 3] = 0xFF;
                    }
                    else
                    {
                        // Dimmed grayscale baseline so changed pixels stand out clearly.
                        int luma = ((br * 299) + (bg * 587) + (bb * 114)) / 1000;
                        byte dimmed = (byte)(192 + (luma / 4));
                        heatSpan[heatIdx] = dimmed;
                        heatSpan[heatIdx + 1] = dimmed;
                        heatSpan[heatIdx + 2] = dimmed;
                        heatSpan[heatIdx + 3] = 0xFF;
                    }
                }
            }
        }
        else
        {
            heatmap.Erase(SKColors.Transparent);
        }

        double changedPercent = totalPixels == 0 ? 0.0 : changedPixels * 100.0 / totalPixels;

        return new VisualDiffEntry(
            ScenarioId: scenarioId,
            Renderer: renderer,
            BeforeWidth: beforeWidth,
            BeforeHeight: beforeHeight,
            AfterWidth: afterWidth,
            AfterHeight: afterHeight,
            DimensionMismatch: dimensionMismatch,
            TotalPixels: totalPixels,
            ChangedPixels: changedPixels,
            ChangedPercent: changedPercent,
            BeforeDataUri: beforeBytes is not null ? ToDataUri(beforeBytes) : string.Empty,
            AfterDataUri: afterBytes is not null ? ToDataUri(afterBytes) : string.Empty,
            HeatmapDataUri: EncodePngDataUri(heatmap)
        );
    }

    internal static SKBitmap DecodeNormalized(byte[] bytes)
    {
        SKBitmap? decoded;
        try
        {
            decoded = SKBitmap.Decode(bytes);
        }
        catch (ArgumentNullException ex)
        {
            throw new InvalidOperationException("Failed to decode PNG image bytes.", ex);
        }

        using SKBitmap raw = decoded
            ?? throw new InvalidOperationException("Failed to decode PNG image bytes.");
        if (raw.ColorType == SKColorType.Rgba8888 && raw.AlphaType == SKAlphaType.Unpremul)
        {
            return raw.Copy();
        }

        var info = new SKImageInfo(raw.Width, raw.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var normalized = new SKBitmap(info);
        try
        {
            if (!raw.CopyTo(normalized, SKColorType.Rgba8888))
            {
                var surfaceInfo = new SKImageInfo(raw.Width, raw.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
                using SKSurface surface = SKSurface.Create(surfaceInfo);
                surface.Canvas.Clear(SKColors.Transparent);
                surface.Canvas.DrawBitmap(raw, 0, 0);
                surface.Canvas.Flush();
                if (!surface.ReadPixels(info, normalized.GetPixels(), normalized.RowBytes, 0, 0))
                {
                    throw new InvalidOperationException("Failed to read normalized RGBA pixels from Skia surface.");
                }
            }

            return normalized;
        }
        catch
        {
            normalized.Dispose();
            throw;
        }
    }

    private static string EncodePngDataUri(SKBitmap bitmap)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return ToDataUri(data.ToArray());
    }

    private static string ToDataUri(byte[] pngBytes) =>
        PngDataUriPrefix + Convert.ToBase64String(pngBytes);
}
