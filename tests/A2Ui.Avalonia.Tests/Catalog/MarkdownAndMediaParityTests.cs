using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class MarkdownAndMediaParityTests
{
    private sealed class FakeImageLoader(Bitmap? bitmap = null, Exception? error = null) : IA2UiImageLoader
    {
        public List<Uri> RequestedUris { get; } = [];

        public ValueTask<Bitmap?> LoadAsync(Uri uri, int maxBytes, CancellationToken cancellationToken = default)
        {
            this.RequestedUris.Add(uri);
            if (error is not null)
            {
                return ValueTask.FromException<Bitmap?>(error);
            }

            return ValueTask.FromResult(bitmap);
        }
    }

    private static WriteableBitmap CreateTestBitmap(int width = 16, int height = 16) =>
        new(
            new PixelSize(width, height),
            new Vector(96, 96),
            global::Avalonia.Platform.PixelFormat.Bgra8888,
            global::Avalonia.Platform.AlphaFormat.Premul
        );

    private static (DataModel Dm, MockRenderContext Ctx) Setup()
    {
        var dm = new DataModel();
        return (dm, new MockRenderContext(dm));
    }

    [AvaloniaFact]
    public void TextCatalogEntry_SingleBlockPlainText_KeepsTextBlockFastPath()
    {
        var (dm, ctx) = Setup();
        var entry = new TextCatalogEntry();
        var comp = new TextComponent { Id = "t_plain", Text = DynamicValue.FromString("Simple paragraph") };

        var control = entry.Create(comp, dm, ctx);
        var tb = Assert.IsType<TextBlock>(control);
        Assert.Equal("Simple paragraph", tb.Text);
    }

    [AvaloniaFact]
    public void TextCatalogEntry_MultiBlockMarkdown_RendersHeadingParagraphListAndInlineCode_AndStripsLinksImages()
    {
        var (dm, ctx) = Setup();
        var entry = new TextCatalogEntry();
        const string Markdown = """
            # Title One

            ## Title Two

            ### Title Three

            #### Title Four

            ##### Title Five

            Paragraph with `codePill` and [safe link](https://example.com) and ![ignored](https://example.com/a.png).

            - First bullet
            - Second bullet
            """;

        var comp = new TextComponent { Id = "t_md", Text = DynamicValue.FromString(Markdown) };
        var control = entry.Create(comp, dm, ctx);

        var stack = Assert.IsType<StackPanel>(control);
        Assert.Contains("MarkdownDocument", stack.Classes);
        Assert.NotNull(stack.Tag as string);
        string tags = (string)stack.Tag!;
        Assert.Contains("h1", tags, StringComparison.Ordinal);
        Assert.Contains("h5", tags, StringComparison.Ordinal);
        Assert.Contains("code", tags, StringComparison.Ordinal);
        Assert.Contains("li", tags, StringComparison.Ordinal);

        List<TextBlock> directTextBlocks = [.. stack.Children.OfType<TextBlock>()];
        Assert.Contains(directTextBlocks, tb => tb.Classes.Contains("Heading1"));
        Assert.Contains(directTextBlocks, tb => tb.Classes.Contains("Heading2"));
        Assert.Contains(directTextBlocks, tb => tb.Classes.Contains("Heading3"));
        Assert.Contains(directTextBlocks, tb => tb.Classes.Contains("Heading4"));
        Assert.Contains(directTextBlocks, tb => tb.Classes.Contains("Heading5"));

        // Inline code badge exists inside paragraph inlines
        TextBlock paragraph = Assert.Single(directTextBlocks, tb => tb.Classes.Contains("Body"));
        Assert.NotNull(paragraph.Inlines);
        bool hasInlineCodeBadge = paragraph.Inlines!
            .OfType<InlineUIContainer>()
            .Any(c => c.Child is Border b && b.Classes.Contains("InlineCode") && b.Child is TextBlock ct && ct.Text == "codePill");
        Assert.True(hasInlineCodeBadge, "Expected inline code Border.InlineCode pill inside multi-block Markdown paragraph.");

        // Links and images are stripped safely (no raw URL or image syntax leaked)
        string flattened = string.Join(" ", ExtractAllTexts(stack));
        Assert.DoesNotContain("https://example.com", flattened, StringComparison.Ordinal);
        Assert.DoesNotContain("![", flattened, StringComparison.Ordinal);
        Assert.Contains("First bullet", flattened, StringComparison.Ordinal);
        Assert.Contains("Second bullet", flattened, StringComparison.Ordinal);
        Assert.Contains("\u2022", flattened, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void TextCatalogEntry_Update_SingleToMultiBlock_ReturnsFalseForControlSwap()
    {
        var (dm, ctx) = Setup();
        var entry = new TextCatalogEntry();
        var single = new TextComponent { Id = "t_swap", Text = DynamicValue.FromString("Plain") };
        var control = Assert.IsType<TextBlock>(entry.Create(single, dm, ctx));

        var multi = new TextComponent { Id = "t_swap", Text = DynamicValue.FromString("# Heading\n\nBody") };
        Assert.False(entry.Update(control, multi, dm, ctx));
    }

    [AvaloniaTheory]
    [InlineData("# Invitation Builder", "Heading1")]
    [InlineData("## 58\u00b0", "Heading2")]
    [InlineData("### Austin, TX", "Heading3")]
    [InlineData("#### Section", "Heading4")]
    [InlineData("##### Subsection", "Heading5")]
    [InlineData("###### Deep Heading", "Heading5")]
    public void TextCatalogEntry_SingleBlockHeading_AppliesHeadingClassAndTransitionsBackToBody(string markdown, string expectedClass)
    {
        var (dm, ctx) = Setup();
        var entry = new TextCatalogEntry();
        var headingComp = new TextComponent { Id = "t_single_h", Text = DynamicValue.FromString(markdown) };
        var tb = Assert.IsType<TextBlock>(entry.Create(headingComp, dm, ctx));
        Assert.Contains(expectedClass, tb.Classes);

        var plainComp = new TextComponent { Id = "t_single_h", Text = DynamicValue.FromString("Plain text") };
        Assert.True(entry.Update(tb, plainComp, dm, ctx));
        Assert.Contains("Body", tb.Classes);
        Assert.DoesNotContain(expectedClass, tb.Classes);

        var captionComp = new TextComponent { Id = "t_single_cap", Variant = "caption", Text = DynamicValue.FromString("### Muted") };
        var captionTb = Assert.IsType<TextBlock>(entry.Create(captionComp, dm, ctx));
        Assert.Contains("Caption", captionTb.Classes);
        Assert.DoesNotContain("Heading3", captionTb.Classes);
    }

    [AvaloniaTheory]
    [InlineData(null, double.NaN, double.NaN, 384d, double.PositiveInfinity, Stretch.Uniform, StretchDirection.DownOnly, false)]
    [InlineData("unknownVariant", double.NaN, double.NaN, 384d, double.PositiveInfinity, Stretch.Uniform, StretchDirection.DownOnly, false)]
    [InlineData("icon", 24d, 24d, double.PositiveInfinity, double.PositiveInfinity, Stretch.Uniform, StretchDirection.Both, false)]
    [InlineData("avatar", 40d, 40d, double.PositiveInfinity, double.PositiveInfinity, Stretch.UniformToFill, StretchDirection.Both, true)]
    [InlineData("smallFeature", double.NaN, double.NaN, 100d, double.PositiveInfinity, Stretch.Uniform, StretchDirection.DownOnly, false)]
    [InlineData("mediumFeature", double.NaN, double.NaN, 384d, double.PositiveInfinity, Stretch.Uniform, StretchDirection.DownOnly, false)]
    [InlineData("largeFeature", double.NaN, double.NaN, double.PositiveInfinity, 400d, Stretch.Uniform, StretchDirection.DownOnly, false)]
    [InlineData("header", double.NaN, 200d, double.PositiveInfinity, double.PositiveInfinity, Stretch.UniformToFill, StretchDirection.Both, false)]
    public void ImageCatalogEntry_Variants_ApplyExpectedDimensionsClipAndDefaultFit(
        string? variant,
        double expectedWidth,
        double expectedHeight,
        double expectedMaxWidth,
        double expectedMaxHeight,
        Stretch expectedStretch,
        StretchDirection expectedStretchDirection,
        bool expectCircularClip
    )
    {
        var (dm, ctx) = Setup();
        var entry = new ImageCatalogEntry();
        var comp = new ImageComponent { Id = "img_var", Variant = variant };

        var img = Assert.IsType<Image>(entry.Create(comp, dm, ctx));
        Assert.Equal(expectedWidth, img.Width);
        Assert.Equal(expectedHeight, img.Height);
        Assert.Equal(expectedMaxWidth, img.MaxWidth);
        Assert.Equal(expectedMaxHeight, img.MaxHeight);
        Assert.Equal(expectedStretch, img.Stretch);
        Assert.Equal(expectedStretchDirection, img.StretchDirection);
        if (expectCircularClip)
        {
            var ellipse = Assert.IsType<EllipseGeometry>(img.Clip);
            Assert.Equal(new Rect(0, 0, 40, 40), ellipse.Rect);
        }
        else
        {
            Assert.Null(img.Clip);
        }

        if (variant == "header")
        {
            Assert.Equal(HorizontalAlignment.Stretch, img.HorizontalAlignment);
        }
    }

    [AvaloniaFact]
    public async Task VideoCatalogEntry_SafePosterUrl_LoadsThumbnailCardAndPreservesBase64SummaryAsync()
    {
        var (dm, ctx) = Setup();
        using WriteableBitmap bitmap = CreateTestBitmap();
        var tcs = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loader = new DelegatingImageLoader((_, _, _) => new ValueTask<Bitmap?>(tcs.Task));
        var entry = new VideoCatalogEntry(imageLoader: loader);

        var comp = new VideoComponent
        {
            Id = "vid_poster",
            Url = DynamicValue.FromString("data:video/mp4;base64,AAAAIGZ0eXA="),
            PosterUrl = DynamicValue.FromString("https://example.com/poster.png"),
        };

        var card = Assert.IsType<Border>(entry.Create(comp, dm, ctx));
        Assert.Contains("Card", card.Classes);
        Assert.Contains("MediaCard", card.Classes);
        Assert.True(card.MaxHeight < 500, $"Video card MaxHeight must be < 500, got {card.MaxHeight}.");

        tcs.SetResult(bitmap);
        await PumpUiUntilAsync(() => FindAll<Image>(card).FirstOrDefault()?.Source is not null).ConfigureAwait(true);

        Assert.Single(loader.RequestedUris);
        Image poster = Assert.Single(FindAll<Image>(card));
        Assert.Same(bitmap, poster.Source);

        string text = string.Join(" ", ExtractAllTexts(card));
        Assert.Contains("[Video:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("AAAAIGZ0eXA=", text, StringComparison.Ordinal);

        // Updating posterUrl to null removes the Image and disposes the loaded bitmap.
        var cleared = new VideoComponent
        {
            Id = "vid_poster",
            Url = comp.Url,
            PosterUrl = null,
        };
        Assert.True(entry.Update(card, cleared, dm, ctx));
        Assert.Empty(FindAll<Image>(card));
        Assert.Throws<ObjectDisposedException>(() => bitmap.Lock());
    }

    [AvaloniaFact]
    public async Task VideoCatalogEntry_OutOfOrderPosterLoads_KeepsLatestAndDisposesStaleBitmapAsync()
    {
        var (dm, ctx) = Setup();
        using WriteableBitmap bitmapA = CreateTestBitmap();
        using WriteableBitmap bitmapB = CreateTestBitmap();
        var tcsA = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var tcsB = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loader = new DelegatingImageLoader((uri, _, _) =>
            uri.AbsoluteUri.EndsWith("a.png", StringComparison.Ordinal)
                ? new ValueTask<Bitmap?>(tcsA.Task)
                : new ValueTask<Bitmap?>(tcsB.Task)
        );
        var entry = new VideoCatalogEntry(imageLoader: loader);

        var compA = new VideoComponent
        {
            Id = "vid_race",
            Url = DynamicValue.FromString("https://example.com/clip.mp4"),
            PosterUrl = DynamicValue.FromString("https://example.com/a.png"),
        };
        var compB = new VideoComponent
        {
            Id = "vid_race",
            Url = DynamicValue.FromString("https://example.com/clip.mp4"),
            PosterUrl = DynamicValue.FromString("https://example.com/b.png"),
        };

        var card = Assert.IsType<Border>(entry.Create(compA, dm, ctx));
        Assert.True(entry.Update(card, compB, dm, ctx));

        tcsB.SetResult(bitmapB);
        await PumpUiUntilAsync(() => FindAll<Image>(card).FirstOrDefault()?.Source is not null).ConfigureAwait(true);
        Assert.Same(bitmapB, Assert.Single(FindAll<Image>(card)).Source);

        tcsA.SetResult(bitmapA);
        await PumpUiUntilAsync(() =>
        {
            try
            {
                bitmapA.Lock().Dispose();
                return false;
            }
            catch (ObjectDisposedException)
            {
                return true;
            }
        }).ConfigureAwait(true);
        Assert.Same(bitmapB, Assert.Single(FindAll<Image>(card)).Source);
        Assert.Throws<ObjectDisposedException>(() => bitmapA.Lock());
    }

    [AvaloniaFact]
    public async Task VideoCatalogEntry_BlockedOrFailingPoster_RemovesPlaceholderImageWithoutThrowingAsync()
    {
        var (dm, ctx) = Setup();
        using WriteableBitmap unusedBitmap = CreateTestBitmap();
        var blockedLoader = new FakeImageLoader(unusedBitmap);
        var entry = new VideoCatalogEntry(imageLoader: blockedLoader);

        var blockedComp = new VideoComponent
        {
            Id = "vid_blocked",
            Url = DynamicValue.FromString("https://example.com/clip.mp4"),
            PosterUrl = DynamicValue.FromString("javascript:alert(1)"),
        };

        var card = Assert.IsType<Border>(entry.Create(blockedComp, dm, ctx));
        Assert.Empty(blockedLoader.RequestedUris);
        Assert.Empty(FindAll<Image>(card));
        Assert.Contains("blocked unsafe url", string.Join(" ", ExtractAllTexts(card)), StringComparison.Ordinal);

        var failTcs = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failingLoader = new DelegatingImageLoader((_, _, _) => new ValueTask<Bitmap?>(failTcs.Task));
        var failingEntry = new VideoCatalogEntry(imageLoader: failingLoader);
        var failingComp = new VideoComponent
        {
            Id = "vid_fail",
            Url = DynamicValue.FromString("https://example.com/clip.mp4"),
            PosterUrl = DynamicValue.FromString("https://example.com/missing.png"),
        };

        var failCard = Assert.IsType<Border>(failingEntry.Create(failingComp, dm, ctx));
        failTcs.SetException(new InvalidOperationException("Network error"));
        await PumpUiUntilAsync(() => FindAll<Image>(failCard).Count == 0).ConfigureAwait(true);

        Assert.Single(failingLoader.RequestedUris);
        Assert.Empty(FindAll<Image>(failCard));
        Assert.Contains("[Video:", string.Join(" ", ExtractAllTexts(failCard)), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task VideoCatalogEntry_PendingPosterLoad_SkipsDuplicateAndRetriesAfterFailureAsync()
    {
        var (dm, ctx) = Setup();
        int callCount = 0;
        var firstTcs = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondTcs = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loader = new DelegatingImageLoader((_, _, _) =>
        {
            callCount++;
            return new ValueTask<Bitmap?>(callCount == 1 ? firstTcs.Task : secondTcs.Task);
        });
        var entry = new VideoCatalogEntry(imageLoader: loader);
        var comp = new VideoComponent
        {
            Id = "vid_dedup",
            Url = DynamicValue.FromString("https://example.com/clip.mp4"),
            PosterUrl = DynamicValue.FromString("https://example.com/poster.png"),
        };

        var card = Assert.IsType<Border>(entry.Create(comp, dm, ctx));
        Assert.Equal(1, callCount);

        // Updating with the same poster URL while the first load is still in flight must not start a duplicate load.
        Assert.True(entry.Update(card, comp, dm, ctx));
        Assert.Equal(1, callCount);

        // Returning null removes the poster Image so a subsequent Update retries cleanly.
        firstTcs.SetResult(null);
        await PumpUiUntilAsync(() => FindAll<Image>(card).Count == 0).ConfigureAwait(true);
        Assert.Empty(FindAll<Image>(card));

        Assert.True(entry.Update(card, comp, dm, ctx));
        Assert.Equal(2, callCount);

        using WriteableBitmap retryBitmap = CreateTestBitmap();
        secondTcs.SetResult(retryBitmap);
        await PumpUiUntilAsync(() => FindAll<Image>(card).FirstOrDefault()?.Source is not null).ConfigureAwait(true);

        Image poster = Assert.Single(FindAll<Image>(card));
        Assert.Same(retryBitmap, poster.Source);
    }

    [AvaloniaFact]
    public async Task VideoCatalogEntry_RapidABAPosterUpdates_FailingFirstLoadDoesNotCancelRetryAsync()
    {
        var (dm, ctx) = Setup();
        int callCount = 0;
        var a1Tcs = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var bTcs = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var a2Tcs = new TaskCompletionSource<Bitmap?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loader = new DelegatingImageLoader((_, _, _) =>
        {
            callCount++;
            return new ValueTask<Bitmap?>(callCount switch
            {
                1 => a1Tcs.Task,
                2 => bTcs.Task,
                _ => a2Tcs.Task,
            });
        });
        var entry = new VideoCatalogEntry(imageLoader: loader);
        var compA = new VideoComponent
        {
            Id = "vid_aba",
            Url = DynamicValue.FromString("https://example.com/clip.mp4"),
            PosterUrl = DynamicValue.FromString("https://example.com/a.png"),
        };
        var compB = new VideoComponent
        {
            Id = "vid_aba",
            Url = compA.Url,
            PosterUrl = DynamicValue.FromString("https://example.com/b.png"),
        };

        var card = Assert.IsType<Border>(entry.Create(compA, dm, ctx));
        Assert.True(entry.Update(card, compB, dm, ctx));
        Assert.True(entry.Update(card, compA, dm, ctx));
        Assert.Equal(3, callCount);

        // A stale failure from the first A load must not remove the Image owned by the second A load.
        a1Tcs.SetResult(null);
        await Task.Delay(25).ConfigureAwait(true);
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Single(FindAll<Image>(card));

        using WriteableBitmap bitmapA2 = CreateTestBitmap();
        a2Tcs.SetResult(bitmapA2);
        await PumpUiUntilAsync(() => FindAll<Image>(card).FirstOrDefault()?.Source is not null).ConfigureAwait(true);
        Assert.Same(bitmapA2, Assert.Single(FindAll<Image>(card)).Source);

        // A late result from the intermediate B load must not overwrite A2 and must be disposed.
        using WriteableBitmap bitmapB = CreateTestBitmap();
        bTcs.SetResult(bitmapB);
        await PumpUiUntilAsync(() =>
        {
            try
            {
                bitmapB.Lock().Dispose();
                return false;
            }
            catch (ObjectDisposedException)
            {
                return true;
            }
        }).ConfigureAwait(true);
        Assert.Same(bitmapA2, Assert.Single(FindAll<Image>(card)).Source);
        Assert.Throws<ObjectDisposedException>(() => bitmapB.Lock());
    }

    private static async Task PumpUiUntilAsync(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++)
        {
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (condition())
            {
                return;
            }

            await Task.Delay(5).ConfigureAwait(true);
        }

        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private sealed class DelegatingImageLoader(Func<Uri, int, CancellationToken, ValueTask<Bitmap?>> handler) : IA2UiImageLoader
    {
        public List<Uri> RequestedUris { get; } = [];

        public ValueTask<Bitmap?> LoadAsync(Uri uri, int maxBytes, CancellationToken cancellationToken = default)
        {
            this.RequestedUris.Add(uri);
            return handler(uri, maxBytes, cancellationToken);
        }
    }

    [AvaloniaFact]
    public void AudioPlayerCatalogEntry_RendersStyledCardWithDescriptionAndSafeInlineUrl()
    {
        var (dm, ctx) = Setup();
        var entry = new AudioPlayerCatalogEntry();
        var comp = new AudioPlayerComponent
        {
            Id = "aud_card",
            Url = DynamicValue.FromString("data:audio/wav;base64,UklGRiQAAABXQVZFZm10"),
            Description = DynamicValue.FromString("Intro soundtrack"),
        };

        var card = Assert.IsType<Border>(entry.Create(comp, dm, ctx));
        Assert.Contains("Card", card.Classes);
        Assert.Contains("MediaCard", card.Classes);

        string text = string.Join(" ", ExtractAllTexts(card));
        Assert.Contains("Intro soundtrack", text, StringComparison.Ordinal);
        Assert.Contains("[AudioPlayer:", text, StringComparison.Ordinal);
        Assert.DoesNotContain("UklGRiQAAABXQVZFZm10", text, StringComparison.Ordinal);
    }

    private static List<T> FindAll<T>(Control root) where T : Control
    {
        var results = new List<T>();
        Walk(root, results);
        return results;
    }

    private static void Walk<T>(Control node, List<T> results) where T : Control
    {
        if (node is T match)
        {
            results.Add(match);
        }

        switch (node)
        {
            case Panel panel:
                foreach (Control child in panel.Children)
                {
                    Walk(child, results);
                }

                break;
            case Decorator decorator when decorator.Child is Control dc:
                Walk(dc, results);
                break;
            case ContentControl cc when cc.Content is Control content:
                Walk(content, results);
                break;
        }
    }

    private static List<string> ExtractAllTexts(Control root)
    {
        List<string> texts = [];
        foreach (TextBlock tb in FindAll<TextBlock>(root))
        {
            if (!string.IsNullOrEmpty(tb.Text))
            {
                texts.Add(tb.Text);
            }

            if (tb.Inlines is { Count: > 0 } inlines)
            {
                foreach (Inline inline in inlines)
                {
                    switch (inline)
                    {
                        case Run r when !string.IsNullOrEmpty(r.Text):
                            texts.Add(r.Text);
                            break;
                        case InlineUIContainer c when c.Child is Control child:
                            texts.AddRange(ExtractAllTexts(child));
                            break;
                    }
                }
            }
        }

        return texts;
    }
}
