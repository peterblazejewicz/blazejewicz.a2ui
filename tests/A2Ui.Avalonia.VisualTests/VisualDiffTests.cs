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

    private static SKBitmap DecodeDataUri(string dataUri)
    {
        const string Prefix = "data:image/png;base64,";
        Assert.StartsWith(Prefix, dataUri, StringComparison.Ordinal);
        byte[] bytes = Convert.FromBase64String(dataUri[Prefix.Length..]);
        return SKBitmap.Decode(bytes) ?? throw new InvalidOperationException("Failed to decode heatmap PNG.");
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
