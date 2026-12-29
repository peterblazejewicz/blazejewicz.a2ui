using Blazejewicz.A2Ui.VisualDiff;
using SkiaSharp;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.VisualTests;

[Trait("Category", "Visual")]
public sealed class VisualDiffTests
{
    [Fact]
    public void Compare_IdenticalPngs_ReportsZeroChangedPixels()
    {
        // Arrange
        using var temp = new TempDir();
        string before = WriteSolidPng(temp.Path, "before.png", 10, 10, new SKColor(20, 40, 60, 255));
        string after = WriteSolidPng(temp.Path, "after.png", 10, 10, new SKColor(20, 40, 60, 255));

        // Act
        VisualDiffEntry entry = PngDiffEngine.Compare("avalonia-fluent-fluent2-light-sample", "avalonia", before, after);

        // Assert
        Assert.Equal("avalonia-fluent-fluent2-light-sample", entry.ScenarioId);
        Assert.Equal("avalonia", entry.Renderer);
        Assert.Equal(10, entry.BeforeWidth);
        Assert.Equal(10, entry.BeforeHeight);
        Assert.Equal(10, entry.AfterWidth);
        Assert.Equal(10, entry.AfterHeight);
        Assert.False(entry.DimensionMismatch);
        Assert.Equal(100, entry.TotalPixels);
        Assert.Equal(0, entry.ChangedPixels);
        Assert.Equal(0.0, entry.ChangedPercent);
        Assert.StartsWith("data:image/png;base64,", entry.BeforeDataUri, StringComparison.Ordinal);
        Assert.StartsWith("data:image/png;base64,", entry.AfterDataUri, StringComparison.Ordinal);
        Assert.StartsWith("data:image/png;base64,", entry.HeatmapDataUri, StringComparison.Ordinal);
    }

    [Fact]
    public void Compare_SinglePixelDiff_ReportsExactCountAndPercent()
    {
        // Arrange
        using var temp = new TempDir();
        string before = WriteSolidPng(temp.Path, "before.png", 10, 10, SKColors.White);
        string after = WriteSolidPng(temp.Path, "after.png", 10, 10, SKColors.White, (3, 4, SKColors.Blue));

        // Act
        VisualDiffEntry entry = PngDiffEngine.Compare("blazor-web-fluent2-light-sample", "blazor", before, after);

        // Assert
        Assert.False(entry.DimensionMismatch);
        Assert.Equal(100, entry.TotalPixels);
        Assert.Equal(1, entry.ChangedPixels);
        Assert.Equal(1.0, entry.ChangedPercent);
    }

    [Fact]
    public void Compare_DimensionMismatch_FlagsMismatchAndCountsDeltaPixels()
    {
        // Arrange
        using var temp = new TempDir();
        string before = WriteSolidPng(temp.Path, "before.png", 10, 10, SKColors.White);
        string after = WriteSolidPng(temp.Path, "after.png", 12, 10, SKColors.White);

        // Act
        VisualDiffEntry entry = PngDiffEngine.Compare("avalonia-fluent2-composer-dark-cards", "avalonia", before, after);

        // Assert
        Assert.True(entry.DimensionMismatch);
        Assert.Equal(120, entry.TotalPixels);
        Assert.Equal(20, entry.ChangedPixels);
        Assert.Equal(20.0 * 100.0 / 120.0, entry.ChangedPercent, precision: 4);
    }

    [Fact]
    public void Compare_MissingBeforeOrAfter_ReportsAllPixelsChanged()
    {
        // Arrange
        using var temp = new TempDir();
        string existing = WriteSolidPng(temp.Path, "only.png", 4, 5, SKColors.Black);

        // Act
        VisualDiffEntry missingBefore = PngDiffEngine.Compare("s1", "avalonia", beforePath: null, afterPath: existing);
        VisualDiffEntry missingAfter = PngDiffEngine.Compare("s2", "blazor", beforePath: existing, afterPath: null);

        // Assert
        Assert.True(missingBefore.DimensionMismatch);
        Assert.Equal(0, missingBefore.BeforeWidth);
        Assert.Equal(20, missingBefore.ChangedPixels);
        Assert.Equal(string.Empty, missingBefore.BeforeDataUri);
        Assert.StartsWith("data:image/png;base64,", missingBefore.AfterDataUri, StringComparison.Ordinal);

        Assert.True(missingAfter.DimensionMismatch);
        Assert.Equal(0, missingAfter.AfterWidth);
        Assert.Equal(20, missingAfter.ChangedPixels);
        Assert.Equal(string.Empty, missingAfter.AfterDataUri);
        Assert.StartsWith("data:image/png;base64,", missingAfter.BeforeDataUri, StringComparison.Ordinal);
    }

    [Fact]
    public void Compare_SingleChannelBlueOrAlphaDiff_DetectsChangeAndMarksHeatmap()
    {
        // Arrange
        using var temp = new TempDir();
        string basePng = WriteSolidPng(temp.Path, "base.png", 4, 4, new SKColor(100, 100, 100, 255));
        string blueDiffPng = WriteSolidPng(temp.Path, "blue.png", 4, 4, new SKColor(100, 100, 100, 255), (1, 2, new SKColor(100, 100, 101, 255)));
        string alphaDiffPng = WriteSolidPng(temp.Path, "alpha.png", 4, 4, new SKColor(100, 100, 100, 255), (2, 1, new SKColor(100, 100, 100, 200)));

        // Act
        VisualDiffEntry blueEntry = PngDiffEngine.Compare("blue", "avalonia", basePng, blueDiffPng);
        VisualDiffEntry alphaEntry = PngDiffEngine.Compare("alpha", "blazor", basePng, alphaDiffPng);

        // Assert
        Assert.Equal(1, blueEntry.ChangedPixels);
        Assert.Equal(1, alphaEntry.ChangedPixels);

        using SKBitmap heatmap = DecodeDataUri(blueEntry.HeatmapDataUri);
        Assert.Equal(new SKColor(0xFF, 0x00, 0x55, 0xFF), heatmap.GetPixel(1, 2));
        SKColor unchanged = heatmap.GetPixel(0, 0);
        Assert.Equal(217, unchanged.Red);
        Assert.Equal(217, unchanged.Green);
        Assert.Equal(217, unchanged.Blue);
        Assert.Equal(0xFF, unchanged.Alpha);
    }

    [Fact]
    public void Compare_HeightMismatch_FlagsMismatchAndCountsDeltaPixels()
    {
        // Arrange
        using var temp = new TempDir();
        string before = WriteSolidPng(temp.Path, "before.png", 10, 10, SKColors.White);
        string after = WriteSolidPng(temp.Path, "after.png", 10, 13, SKColors.White);

        // Act
        VisualDiffEntry entry = PngDiffEngine.Compare("avalonia-fluent-fluent2-light-height", "avalonia", before, after);

        // Assert
        Assert.True(entry.DimensionMismatch);
        Assert.Equal(130, entry.TotalPixels);
        Assert.Equal(30, entry.ChangedPixels);
    }

    [Fact]
    public void Compare_MissingBothImages_ReturnsZeroTotalAndValidTransparentHeatmap()
    {
        // Act
        VisualDiffEntry entry = PngDiffEngine.Compare("both-missing", "unknown", beforePath: null, afterPath: null);

        // Assert
        Assert.True(entry.DimensionMismatch);
        Assert.Equal(0, entry.TotalPixels);
        Assert.Equal(0, entry.ChangedPixels);
        Assert.Equal(0.0, entry.ChangedPercent);
        Assert.Equal(string.Empty, entry.BeforeDataUri);
        Assert.Equal(string.Empty, entry.AfterDataUri);
        using SKBitmap heatmap = DecodeDataUri(entry.HeatmapDataUri);
        Assert.Equal(new SKColor(0, 0, 0, 0), heatmap.GetPixel(0, 0));
    }

    [Fact]
    public void BuildHtml_EscapesUntrustedMetadataAndRendersSummaryBadges()
    {
        // Arrange
        VisualDiffEntry[] entries =
        [
            new("ok-<script>&\"x\"", "avalonia", 4, 4, 4, 4, false, 16, 0, 0.0, string.Empty, "data:image/png;base64,AA==", "data:image/png;base64,AA=="),
            new("diff-dim", "blazor", 4, 4, 6, 4, true, 24, 8, 33.33, "data:image/png;base64,AA==", string.Empty, "data:image/png;base64,AA=="),
        ];

        // Act
        string html = HtmlReportWriter.BuildHtml(entries, "<sha&\"1\">", "all", "<filter&\"2\">");

        // Assert
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("&lt;sha&amp;&quot;1&quot;&gt;", html, StringComparison.Ordinal);
        Assert.Contains("&lt;filter&amp;&quot;2&quot;&gt;", html, StringComparison.Ordinal);
        Assert.Contains("ok-&lt;script&gt;&amp;&quot;x&quot;", html, StringComparison.Ordinal);
        Assert.Contains("Scenarios:</strong> 2", html, StringComparison.Ordinal);
        Assert.Contains("Changed:</strong> 1", html, StringComparison.Ordinal);
        Assert.Contains("Max Diff:</strong> 33.33%", html, StringComparison.Ordinal);
        Assert.Contains("SIZE MISMATCH", html, StringComparison.Ordinal);
        Assert.Contains("Missing image", html, StringComparison.Ordinal);
        Assert.Contains("badge-ok", html, StringComparison.Ordinal);
        Assert.Contains("badge-diff", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ProgramMain_ExitCodesAndSelfContainedHtmlReport_MatchContract()
    {
        // Arrange
        using var temp = new TempDir();
        string beforeDir = Directory.CreateDirectory(Path.Combine(temp.Path, "before")).FullName;
        string afterDir = Directory.CreateDirectory(Path.Combine(temp.Path, "after")).FullName;
        string reportPath = Path.Combine(temp.Path, "report", "index.html");

        WriteSolidPng(beforeDir, "avalonia-fluent-fluent2-light-btn.png", 8, 8, SKColors.White);
        WriteSolidPng(afterDir, "avalonia-fluent-fluent2-light-btn.png", 8, 8, SKColors.White, (1, 1, SKColors.Red));
        WriteSolidPng(beforeDir, "blazor-web-fluent2-light-btn.png", 8, 8, SKColors.White);
        WriteSolidPng(afterDir, "blazor-web-fluent2-light-btn.png", 8, 8, SKColors.White);

        // Act & Assert — diff present without --fail-on-diff exits 0 and writes self-contained HTML
        int okWithDiff = Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--base-sha", "abc1234"]);
        Assert.Equal(0, okWithDiff);
        string html = File.ReadAllText(reportPath);
        Assert.Contains("abc1234", html, StringComparison.Ordinal);
        Assert.Contains("data:image/png;base64,", html, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("1.56%", html, StringComparison.Ordinal);

        // Act & Assert — --fail-on-diff returns 1 when diff > 0
        int failOnDiff = Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--fail-on-diff"]);
        Assert.Equal(1, failOnDiff);

        // Act & Assert — renderer filter selecting unchanged blazor scenario passes --fail-on-diff with exit 0
        int blazorClean = Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--renderer", "blazor", "--fail-on-diff"]);
        Assert.Equal(0, blazorClean);

        // Act & Assert — non-zero --filter match selects only matching scenario
        int filtered = Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--filter", "blazor-web", "--fail-on-diff"]);
        Assert.Equal(0, filtered);

        // Act & Assert — unknown prefix inferred as "unknown": included by all, excluded by avalonia
        WriteSolidPng(beforeDir, "custom-sample.png", 4, 4, SKColors.White);
        WriteSolidPng(afterDir, "custom-sample.png", 4, 4, SKColors.Black);
        Assert.Equal(1, Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--filter", "custom-sample", "--fail-on-diff"]));
        Assert.Equal(2, Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--renderer", "avalonia", "--filter", "custom-sample"]));

        // Act & Assert — duplicate scenario PNG basename across nested directories returns exit 2
        string nestedDir = Directory.CreateDirectory(Path.Combine(beforeDir, "nested")).FullName;
        WriteSolidPng(nestedDir, "custom-sample.png", 4, 4, SKColors.White);
        Assert.Equal(2, Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath]));

        // Act & Assert — zero matched scenarios returns exit 2
        int noMatch = Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--filter", "does-not-exist"]);
        Assert.Equal(2, noMatch);

        // Act & Assert — usage errors and missing directories return exit 2
        Assert.Equal(2, Program.Main([]));
        Assert.Equal(2, Program.Main(["--unknown"]));
        Assert.Equal(2, Program.Main(["--before"]));
        Assert.Equal(2, Program.Main(["--before", beforeDir, "--after", afterDir, "--out", reportPath, "--renderer", "invalid"]));
        Assert.Equal(2, Program.Main(["--before", Path.Combine(temp.Path, "nope"), "--after", afterDir, "--out", reportPath]));
        Assert.Equal(2, Program.Main(["--before", beforeDir, "--after", Path.Combine(temp.Path, "nope"), "--out", reportPath]));
    }

    [Fact]
    public void Frame_TrimsUniformMarginAndAppliesUniformPadding()
    {
        // Arrange
        using var temp = new TempDir();
        SKColor bg = new(245, 245, 245, 255);
        SKColor fg = new(15, 108, 189, 255);
        string input = WriteRectPng(temp.Path, "raw.png", 100, 80, bg, new SKRectI(20, 15, 60, 45), fg);
        string output = Path.Combine(temp.Path, "out", "framed.png");

        // Act
        PngFramingResult result = PngFramingEngine.Frame(new PngFramingRequest(
            InputPath: input,
            OutputPath: output,
            Padding: 10,
            MaxWidth: 0,
            MaxBytes: 153600,
            Tolerance: 2
        ));

        // Assert
        Assert.Equal(20, result.TrimX);
        Assert.Equal(15, result.TrimY);
        Assert.Equal(40, result.TrimWidth);
        Assert.Equal(30, result.TrimHeight);
        Assert.Equal(60, result.OutputWidth);
        Assert.Equal(50, result.OutputHeight);
        Assert.True(result.ByteSize > 0);
        Assert.True(File.Exists(output));

        using SKBitmap decoded = SKBitmap.Decode(output)!;
        Assert.Equal(60, decoded.Width);
        Assert.Equal(50, decoded.Height);
        Assert.Equal(bg, decoded.GetPixel(0, 0));
        Assert.Equal(bg, decoded.GetPixel(59, 49));
        Assert.Equal(bg, decoded.GetPixel(9, 10));
        Assert.Equal(fg, decoded.GetPixel(10, 10));
        Assert.Equal(fg, decoded.GetPixel(49, 39));
        Assert.Equal(bg, decoded.GetPixel(50, 39));
    }

    [Fact]
    public void Frame_UniformImage_PreservesFullBoundsPlusPadding()
    {
        // Arrange
        using var temp = new TempDir();
        SKColor bg = new(28, 30, 34, 255);
        string input = WriteSolidPng(temp.Path, "uniform.png", 32, 24, bg);
        string output = Path.Combine(temp.Path, "uniform-out.png");

        // Act
        PngFramingResult result = PngFramingEngine.Frame(new PngFramingRequest(
            InputPath: input,
            OutputPath: output,
            Padding: 8,
            MaxWidth: 0,
            MaxBytes: 153600,
            Tolerance: 2
        ));

        // Assert
        Assert.Equal(0, result.TrimX);
        Assert.Equal(0, result.TrimY);
        Assert.Equal(32, result.TrimWidth);
        Assert.Equal(24, result.TrimHeight);
        Assert.Equal(48, result.OutputWidth);
        Assert.Equal(40, result.OutputHeight);
    }

    [Fact]
    public void Frame_MaxWidth_DownscalesProportionallyAndDoesNotUpscale()
    {
        // Arrange
        using var temp = new TempDir();
        SKColor bg = SKColors.White;
        SKColor fg = SKColors.DarkBlue;
        string input = WriteRectPng(temp.Path, "wide.png", 200, 100, bg, new SKRectI(0, 0, 200, 100), fg);
        string downscaledOut = Path.Combine(temp.Path, "down.png");
        string unchangedOut = Path.Combine(temp.Path, "same.png");

        // Act
        PngFramingResult downscaled = PngFramingEngine.Frame(new PngFramingRequest(
            InputPath: input,
            OutputPath: downscaledOut,
            Padding: 0,
            MaxWidth: 100,
            MaxBytes: 153600,
            Tolerance: 2
        ));
        PngFramingResult unchanged = PngFramingEngine.Frame(new PngFramingRequest(
            InputPath: input,
            OutputPath: unchangedOut,
            Padding: 0,
            MaxWidth: 400,
            MaxBytes: 153600,
            Tolerance: 2
        ));

        // Assert
        Assert.Equal(100, downscaled.OutputWidth);
        Assert.Equal(50, downscaled.OutputHeight);
        Assert.Equal(200, unchanged.OutputWidth);
        Assert.Equal(100, unchanged.OutputHeight);
    }

    [Fact]
    public void Frame_Tolerance_TreatsNearBackgroundNoiseAsMargin()
    {
        // Arrange
        using var temp = new TempDir();
        SKColor bg = new(100, 100, 100, 255);
        SKColor noise = new(103, 100, 100, 255); // delta = 3
        SKColor content = new(120, 100, 100, 255); // delta = 20
        string input = WriteSolidPng(temp.Path, "noisy.png", 20, 20, bg, (2, 2, noise), (10, 10, content));
        string looseOut = Path.Combine(temp.Path, "loose.png");
        string tightOut = Path.Combine(temp.Path, "tight.png");

        // Act
        PngFramingResult loose = PngFramingEngine.Frame(new PngFramingRequest(input, looseOut, Padding: 0, MaxWidth: 0, MaxBytes: 153600, Tolerance: 3));
        PngFramingResult tight = PngFramingEngine.Frame(new PngFramingRequest(input, tightOut, Padding: 0, MaxWidth: 0, MaxBytes: 153600, Tolerance: 2));

        // Assert
        Assert.Equal(10, loose.TrimX);
        Assert.Equal(10, loose.TrimY);
        Assert.Equal(1, loose.TrimWidth);
        Assert.Equal(1, loose.TrimHeight);

        Assert.Equal(2, tight.TrimX);
        Assert.Equal(2, tight.TrimY);
        Assert.Equal(9, tight.TrimWidth);
        Assert.Equal(9, tight.TrimHeight);
    }

    [Fact]
    public void ProgramMain_FrameSubcommand_EnforcesExitCodesAndMaxBytes()
    {
        // Arrange
        using var temp = new TempDir();
        string input = WriteRectPng(temp.Path, "src.png", 60, 40, SKColors.White, new SKRectI(10, 10, 50, 30), SKColors.Navy);
        string okOut = Path.Combine(temp.Path, "ok.png");
        string tinyBudgetOut = Path.Combine(temp.Path, "over.png");
        string badPng = Path.Combine(temp.Path, "bad.png");
        File.WriteAllText(badPng, "not a png");

        // Act & Assert — valid frame returns 0 and writes output
        Assert.Equal(0, Program.Main(["frame", "--input", input, "--output", okOut, "--padding", "4", "--max-width", "100", "--max-bytes", "153600", "--tolerance", "2"]));
        Assert.True(File.Exists(okOut));

        // Act & Assert — exceeding --max-bytes still writes output and returns 1
        Assert.Equal(1, Program.Main(["frame", "--input", input, "--output", tinyBudgetOut, "--max-bytes", "10"]));
        Assert.True(File.Exists(tinyBudgetOut));

        // Act & Assert — invalid args, missing input, and corrupted PNG return 2
        Assert.Equal(2, Program.Main(["frame"]));
        Assert.Equal(2, Program.Main(["frame", "--input", input]));
        Assert.Equal(2, Program.Main(["frame", "--output", okOut]));
        Assert.Equal(2, Program.Main(["frame", "--input", input, "--output", okOut, "--unknown"]));
        Assert.Equal(2, Program.Main(["frame", "--input", input, "--output", okOut, "--padding", "-1"]));
        Assert.Equal(2, Program.Main(["frame", "--input", input, "--output", okOut, "--padding", "abc"]));
        Assert.Equal(2, Program.Main(["frame", "--input", input, "--output", okOut, "--max-width", "-5"]));
        Assert.Equal(2, Program.Main(["frame", "--input", input, "--output", okOut, "--max-bytes", "0"]));
        Assert.Equal(2, Program.Main(["frame", "--input", input, "--output", okOut, "--tolerance", "256"]));
        Assert.Equal(2, Program.Main(["frame", "--input", input, "--output", okOut, "--tolerance", "-1"]));
        Assert.Equal(2, Program.Main(["frame", "--input", Path.Combine(temp.Path, "missing.png"), "--output", okOut]));
        Assert.Equal(2, Program.Main(["frame", "--input", badPng, "--output", okOut]));
    }

    private static SKBitmap DecodeDataUri(string dataUri)
    {
        const string Prefix = "data:image/png;base64,";
        Assert.StartsWith(Prefix, dataUri, StringComparison.Ordinal);
        byte[] bytes = Convert.FromBase64String(dataUri[Prefix.Length..]);
        return SKBitmap.Decode(bytes) ?? throw new InvalidOperationException("Failed to decode heatmap PNG.");
    }

    private static string WriteRectPng(
        string directory,
        string fileName,
        int width,
        int height,
        SKColor background,
        SKRectI rect,
        SKColor fill
    )
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bitmap.Erase(background);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint { Color = fill, Style = SKPaintStyle.Fill, IsAntialias = false };
        canvas.DrawRect(rect, paint);
        canvas.Flush();

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        string fullPath = Path.Combine(directory, fileName);
        using FileStream fs = File.Create(fullPath);
        data.SaveTo(fs);
        return fullPath;
    }

    private static string WriteSolidPng(
        string directory,
        string fileName,
        int width,
        int height,
        SKColor fill,
        params (int X, int Y, SKColor Color)[] overrides
    )
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bitmap.Erase(fill);
        foreach ((int x, int y, SKColor color) in overrides)
        {
            bitmap.SetPixel(x, y, color);
        }

        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        string fullPath = Path.Combine(directory, fileName);
        using FileStream fs = File.Create(fullPath);
        data.SaveTo(fs);
        return fullPath;
    }

    private sealed class TempDir : IDisposable
    {
        public TempDir()
        {
            this.Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"a2ui-vdiff-{Guid.NewGuid():N}");
            Directory.CreateDirectory(this.Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(this.Path))
            {
                Directory.Delete(this.Path, recursive: true);
            }
        }
    }
}
