using SkiaSharp;

namespace Blazejewicz.A2Ui.VisualDiff;

/// <summary>Inputs for deterministic PNG margin trimming, padding, and optional downscaling.</summary>
internal sealed record PngFramingRequest(
    string InputPath,
    string OutputPath,
    int Padding = 24,
    int MaxWidth = 0,
    long MaxBytes = 153600,
    int Tolerance = 2
);

/// <summary>Trim bounds, final dimensions, and encoded byte size returned by <see cref="PngFramingEngine.Frame"/>.</summary>
internal sealed record PngFramingResult(
    int TrimX,
    int TrimY,
    int TrimWidth,
    int TrimHeight,
    int OutputWidth,
    int OutputHeight,
    long ByteSize
);

/// <summary>
/// Pure .NET deterministic PNG framing engine backed by SkiaSharp.
/// </summary>
internal static class PngFramingEngine
{
    public static PngFramingResult Frame(PngFramingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Padding < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Padding, "Padding must be non-negative.");
        }

        if (request.MaxWidth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.MaxWidth, "MaxWidth must be non-negative.");
        }

        if (request.MaxBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.MaxBytes, "MaxBytes must be positive.");
        }

        if (request.Tolerance is < 0 or > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Tolerance, "Tolerance must be between 0 and 255.");
        }

        byte[] inputBytes = File.ReadAllBytes(request.InputPath);
        using SKBitmap source = PngDiffEngine.DecodeNormalized(inputBytes);
        ReadOnlySpan<byte> pixels = source.GetPixelSpan();
        int rowBytes = source.RowBytes;

        byte br = pixels[0];
        byte bg = pixels[1];
        byte bb = pixels[2];
        byte ba = pixels[3];
        var background = new SKColor(br, bg, bb, ba);

        int minX = source.Width;
        int minY = source.Height;
        int maxX = -1;
        int maxY = -1;

        for (int y = 0; y < source.Height; y++)
        {
            int rowOffset = y * rowBytes;
            for (int x = 0; x < source.Width; x++)
            {
                int idx = rowOffset + (x * 4);
                int dr = Math.Abs(pixels[idx] - br);
                int dg = Math.Abs(pixels[idx + 1] - bg);
                int db = Math.Abs(pixels[idx + 2] - bb);
                int da = Math.Abs(pixels[idx + 3] - ba);
                int maxDelta = Math.Max(Math.Max(dr, dg), Math.Max(db, da));
                if (maxDelta > request.Tolerance)
                {
                    if (x < minX)
                    {
                        minX = x;
                    }

                    if (x > maxX)
                    {
                        maxX = x;
                    }

                    if (y < minY)
                    {
                        minY = y;
                    }

                    if (y > maxY)
                    {
                        maxY = y;
                    }
                }
            }
        }

        int trimX;
        int trimY;
        int trimWidth;
        int trimHeight;
        if (maxX < minX || maxY < minY)
        {
            trimX = 0;
            trimY = 0;
            trimWidth = source.Width;
            trimHeight = source.Height;
        }
        else
        {
            trimX = minX;
            trimY = minY;
            trimWidth = maxX - minX + 1;
            trimHeight = maxY - minY + 1;
        }

        int canvasWidth = trimWidth + (2 * request.Padding);
        int canvasHeight = trimHeight + (2 * request.Padding);
        var canvasInfo = new SKImageInfo(canvasWidth, canvasHeight, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        SKBitmap framed = new(canvasInfo);
        try
        {
            framed.Erase(background);
            using (var canvas = new SKCanvas(framed))
            {
                var srcRect = new SKRect(trimX, trimY, trimX + trimWidth, trimY + trimHeight);
                var dstRect = new SKRect(request.Padding, request.Padding, request.Padding + trimWidth, request.Padding + trimHeight);
                canvas.DrawBitmap(source, srcRect, dstRect);
                canvas.Flush();
            }

            if (request.MaxWidth > 0 && framed.Width > request.MaxWidth)
            {
                int scaledHeight = Math.Max(1, (int)Math.Round(framed.Height * ((double)request.MaxWidth / framed.Width), MidpointRounding.AwayFromZero));
                var scaledInfo = new SKImageInfo(request.MaxWidth, scaledHeight, SKColorType.Rgba8888, SKAlphaType.Unpremul);
                var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
                SKBitmap? resized = framed.Resize(scaledInfo, sampling);
                if (resized is null)
                {
                    throw new InvalidOperationException("Failed to resize framed PNG image.");
                }

                framed.Dispose();
                framed = resized;
            }

            using SKImage image = SKImage.FromBitmap(framed);
            using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
            byte[] encodedBytes = data.ToArray();

            string? outDirectory = Path.GetDirectoryName(Path.GetFullPath(request.OutputPath));
            if (!string.IsNullOrEmpty(outDirectory))
            {
                Directory.CreateDirectory(outDirectory);
            }

            File.WriteAllBytes(request.OutputPath, encodedBytes);

            return new PngFramingResult(
                TrimX: trimX,
                TrimY: trimY,
                TrimWidth: trimWidth,
                TrimHeight: trimHeight,
                OutputWidth: framed.Width,
                OutputHeight: framed.Height,
                ByteSize: encodedBytes.LongLength
            );
        }
        finally
        {
            framed.Dispose();
        }
    }
}
