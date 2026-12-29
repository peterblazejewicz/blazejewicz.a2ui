using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.VisualTests;

/// <summary>
/// Real-Skia visual checks verifying Basic Catalog Image.variant sizing, compact Video/AudioPlayer
/// cards, and multi-block Markdown vertical layout across both FluentTheme and Fluent2Theme.
/// </summary>
[Collection(ThemeShowcaseCollection.Name)]
[Trait("Category", "Visual")]
public sealed class MediaAndMarkdownVisualTests
{
    private static string CreateSolidPngDataUrl(int width, int height)
    {
        using var bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Opaque
        );
        using (ILockedFramebuffer fb = bitmap.Lock())
        {
            byte[] pixels = new byte[fb.RowBytes * height];
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * fb.RowBytes;
                for (int x = 0; x < width; x++)
                {
                    int i = rowOffset + (x * 4);
                    pixels[i] = 0xE2;
                    pixels[i + 1] = 0x90;
                    pixels[i + 2] = 0x4A;
                    pixels[i + 3] = 0xFF;
                }
            }

            Marshal.Copy(pixels, 0, fb.Address, pixels.Length);
        }

        using var ms = new MemoryStream();
        bitmap.Save(ms, PngBitmapEncoderOptions.Default);
        return $"data:image/png;base64,{Convert.ToBase64String(ms.ToArray())}";
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MediaVariants_AndMarkdownBlocks_RenderBoundedHeightsAndVerticalStacking(bool useFluent2)
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: false, isDark: false, (surface, sp) =>
        {
            string oversizedPng = CreateSolidPngDataUrl(480, 480);
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-media-md","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                $$$"""
                {"version":"1.0","updateComponents":{"surfaceId":"px-media-md","components":[
                  {"id":"root","component":"Column","children":["imgHeader","imgStrip","imgLarge","vidCard","audCard","mdText"]},
                  {"id":"imgHeader","component":"Image","variant":"header","url":"{{{oversizedPng}}}","description":"Header"},
                  {"id":"imgStrip","component":"Row","children":["imgIcon","imgAvatar","imgSmall","imgMedium"]},
                  {"id":"imgIcon","component":"Image","variant":"icon","url":"{{{oversizedPng}}}","description":"Icon"},
                  {"id":"imgAvatar","component":"Image","variant":"avatar","url":"{{{oversizedPng}}}","description":"Avatar"},
                  {"id":"imgSmall","component":"Image","variant":"smallFeature","url":"{{{oversizedPng}}}","description":"Small"},
                  {"id":"imgMedium","component":"Image","variant":"mediumFeature","url":"{{{oversizedPng}}}","description":"Medium"},
                  {"id":"imgLarge","component":"Image","variant":"largeFeature","url":"{{{oversizedPng}}}","description":"Large"},
                  {"id":"vidCard","component":"Video","url":"data:video/mp4;base64,AAAAIGZ0eXA="},
                  {"id":"audCard","component":"AudioPlayer","url":"data:audio/wav;base64,UklGRiQAAABXQVZFZm10","description":"Sample audio"},
                  {"id":"mdText","component":"Text","variant":"body","text":"# Heading\n\nParagraph with `code`.\n\n- Bullet one\n- Bullet two"}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-media-md");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window
            {
                Width = 1024,
                Height = 1400,
                RequestedThemeVariant = ThemeVariant.Light,
                Content = surface,
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);

                Dictionary<string, Image> images = DualHostThemePixelParityTests.FindAll<Image>(surface)
                    .ToDictionary(img => global::Avalonia.Automation.AutomationProperties.GetName(img) ?? string.Empty, StringComparer.Ordinal);
                Assert.Equal(6, images.Count);

                Image icon = images["Icon"];
                Assert.Equal(24d, icon.Width);
                Assert.Equal(24d, icon.Height);
                Assert.Equal(24d, icon.Bounds.Width, precision: 1);
                Assert.Equal(24d, icon.Bounds.Height, precision: 1);

                Image avatar = images["Avatar"];
                Assert.Equal(40d, avatar.Bounds.Width, precision: 1);
                Assert.Equal(40d, avatar.Bounds.Height, precision: 1);
                Assert.IsType<EllipseGeometry>(avatar.Clip);

                Image small = images["Small"];
                Assert.Equal(100d, small.MaxWidth);
                Assert.Equal(100d, small.Bounds.Width, precision: 1);

                Image medium = images["Medium"];
                Assert.Equal(384d, medium.MaxWidth);
                Assert.Equal(384d, medium.Bounds.Width, precision: 1);

                Image large = images["Large"];
                Assert.Equal(400d, large.MaxHeight);
                Assert.Equal(400d, large.Bounds.Height, precision: 1);

                Image header = images["Header"];
                Assert.Equal(200d, header.Height);
                Assert.Equal(200d, header.Bounds.Height, precision: 1);
                Assert.True(header.Bounds.Width > 384, $"Expected header to stretch wider than mediumFeature, got {header.Bounds.Width}.");

                List<Border> mediaCards = [.. DualHostThemePixelParityTests.FindAll<Border>(surface).Where(b => b.Classes.Contains("MediaCard"))];
                Assert.Equal(2, mediaCards.Count);
                Assert.All(mediaCards, card => Assert.True(card.Bounds.Height is > 0 and < 500, $"Expected compact media card height < 500, got {card.Bounds.Height}."));

                StackPanel markdownStack = Assert.Single(
                    DualHostThemePixelParityTests.FindAll<StackPanel>(surface),
                    sp => sp.Classes.Contains("MarkdownDocument")
                );
                Assert.True(markdownStack.Children.Count >= 3, $"Expected multi-block Markdown children, got {markdownStack.Children.Count}.");
                Point firstTop = markdownStack.Children[0].TranslatePoint(new Point(0, 0), window)!.Value;
                Point lastTop = markdownStack.Children[^1].TranslatePoint(new Point(0, 0), window)!.Value;
                Assert.True(lastTop.Y > firstTop.Y, "Expected multi-block Markdown children to stack vertically.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MusicPlayer_DefaultAlbumArt_KeepsPlaybackControlsVisibleInViewport(bool useFluent2)
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: false, isDark: false, (surface, sp) =>
        {
            string oversizedPng = CreateSolidPngDataUrl(480, 480);
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-music","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                $$$$"""
                {"version":"1.0","updateComponents":{"surfaceId":"px-music","components":[
                  {"id":"root","component":"Card","child":"main_column"},
                  {"id":"main_column","component":"Column","align":"center","children":["album_art","song_title","progress","time_row","controls"]},
                  {"id":"album_art","component":"Image","url":"{{{{oversizedPng}}}}","fit":"cover","description":"Album art"},
                  {"id":"song_title","component":"Text","text":"Track Title"},
                  {"id":"progress","component":"Slider","min":0,"max":1,"value":0.45},
                  {"id":"time_row","component":"Row","justify":"spaceBetween","children":["current_time","total_time"]},
                  {"id":"current_time","component":"Text","text":"1:48","variant":"caption"},
                  {"id":"total_time","component":"Text","text":"4:22","variant":"caption"},
                  {"id":"controls","component":"Row","justify":"center","children":["prev_btn","play_btn","next_btn"]},
                  {"id":"prev_btn","component":"Button","child":"prev_icon","action":{"event":{"name":"previous"}}},
                  {"id":"prev_icon","component":"Icon","name":"skipPrevious"},
                  {"id":"play_btn","component":"Button","child":"play_icon","action":{"event":{"name":"playPause"}}},
                  {"id":"play_icon","component":"Icon","name":"pause"},
                  {"id":"next_btn","component":"Button","child":"next_icon","action":{"event":{"name":"next"}}},
                  {"id":"next_icon","component":"Icon","name":"skipNext"}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-music");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window
            {
                Width = 1024,
                Height = 900,
                RequestedThemeVariant = ThemeVariant.Light,
                Content = surface,
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);

                Image albumArt = Assert.Single(DualHostThemePixelParityTests.FindAll<Image>(surface));
                Assert.Equal(384d, albumArt.MaxWidth);
                Assert.Equal(384d, albumArt.Bounds.Width, precision: 1);

                Slider progressSlider = Assert.Single(DualHostThemePixelParityTests.FindAll<Slider>(surface));
                Assert.True(progressSlider.Bounds.Width >= 200, $"Slider collapsed inside centered Column: width={progressSlider.Bounds.Width}");

                List<TextBlock> captions = [.. DualHostThemePixelParityTests.FindAll<TextBlock>(surface).Where(tb => tb.Text is "1:48" or "4:22")];
                Assert.Equal(2, captions.Count);
                TextBlock currentTime = captions.Single(tb => tb.Text == "1:48");
                TextBlock totalTime = captions.Single(tb => tb.Text == "4:22");
                Point currentOrigin = currentTime.TranslatePoint(new Point(0, 0), window)!.Value;
                Point totalOrigin = totalTime.TranslatePoint(new Point(0, 0), window)!.Value;
                double timeGap = totalOrigin.X - (currentOrigin.X + currentTime.Bounds.Width);
                Assert.True(timeGap >= 100, $"spaceBetween time_row collapsed inside centered Column: gap={timeGap}");

                List<Button> playbackButtons = [.. DualHostThemePixelParityTests.FindAll<Button>(surface).Where(b => b.GetType() == typeof(Button))];
                Assert.Equal(3, playbackButtons.Count);
                foreach (Button button in playbackButtons)
                {
                    Assert.True(button.Bounds.Width > 0 && button.Bounds.Height > 0, "Playback button has zero rendered size.");
                    Point topLeft = button.TranslatePoint(new Point(0, 0), window)!.Value;
                    Assert.True(
                        topLeft.Y >= 0 && topLeft.Y + button.Bounds.Height <= 900,
                        $"Playback button pushed outside 900px viewport (bottom={topLeft.Y + button.Bounds.Height})."
                    );
                }
            }
            finally
            {
                window.Close();
            }
        });
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrackThumbnail_DefaultVariantWithCoverFit_DoesNotUpscaleSmallImage(bool useFluent2)
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: true, isDark: false, (surface, sp) =>
        {
            string smallPng = CreateSolidPngDataUrl(50, 50);
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-thumb","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                $$$"""
                {"version":"1.0","updateComponents":{"surfaceId":"px-thumb","components":[
                  {"id":"root","component":"Row","align":"center","children":["thumb","title"]},
                  {"id":"thumb","component":"Image","url":"{{{smallPng}}}","fit":"cover","description":"Track thumb"},
                  {"id":"title","component":"Text","text":"Weightless"}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-thumb");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window
            {
                Width = 760,
                Height = 240,
                RequestedThemeVariant = ThemeVariant.Light,
                Content = surface,
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                Image thumb = Assert.Single(DualHostThemePixelParityTests.FindAll<Image>(surface));
                Assert.Equal(StretchDirection.DownOnly, thumb.StretchDirection);
                Assert.True(thumb.Bounds.Width <= 52 && thumb.Bounds.Height <= 52, $"Expected 50x50 thumbnail not to upscale, got {thumb.Bounds.Width}x{thumb.Bounds.Height}.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [AvaloniaFact]
    public void WeatherSunEmoji_WithVariationSelector16_RendersColorizedPixelsOnWindows()
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2: true, useComposer: false, isDark: true, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-sun-emoji","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                """
                {"version":"1.0","updateComponents":{"surfaceId":"px-sun-emoji","components":[
                  {"id":"root","component":"Text","text":"\u2600\ufe0f"}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-sun-emoji");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window
            {
                Width = 160,
                Height = 120,
                RequestedThemeVariant = ThemeVariant.Dark,
                Content = surface,
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);

                TextBlock textBlock = Assert.Single(DualHostThemePixelParityTests.FindAll<TextBlock>(surface));
                Assert.True(textBlock.Bounds.Width > 0 && textBlock.Bounds.Height > 0);

                Point origin = textBlock.TranslatePoint(new Point(0, 0), window)!.Value;
                int x0 = (int)Math.Max(0, origin.X);
                int y0 = (int)Math.Max(0, origin.Y);
                int x1 = (int)Math.Min(frame.PixelSize.Width - 1, origin.X + textBlock.Bounds.Width);
                int y1 = (int)Math.Min(frame.PixelSize.Height - 1, origin.Y + textBlock.Bounds.Height);

                bool foundColorPixel = false;
                bool foundNonBackground = false;
                Color bg = DualHostThemePixelParityTests.SamplePixel(frame, 2, 2);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        Color c = DualHostThemePixelParityTests.SamplePixel(frame, x, y);
                        if (Math.Abs(c.R - bg.R) > 16 || Math.Abs(c.G - bg.G) > 16 || Math.Abs(c.B - bg.B) > 16)
                        {
                            foundNonBackground = true;
                        }

                        int chroma = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                        if (chroma > 20)
                        {
                            foundColorPixel = true;
                        }
                    }
                }

                Assert.True(foundNonBackground, "Sun emoji did not render any visible pixels.");
                if (OperatingSystem.IsWindows())
                {
                    Assert.True(foundColorPixel, "Expected U+2600 U+FE0F sun emoji to render colorized pixels on Windows.");
                }
            }
            finally
            {
                window.Close();
            }
        });
    }
}
