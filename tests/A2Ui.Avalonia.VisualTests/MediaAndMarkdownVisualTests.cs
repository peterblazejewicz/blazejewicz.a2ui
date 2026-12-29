using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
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
    private const string InlinePng =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=";

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MediaVariants_AndMarkdownBlocks_RenderBoundedHeightsAndVerticalStacking(bool useFluent2)
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: false, isDark: false, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-media-md","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                $$$"""
                {"version":"1.0","updateComponents":{"surfaceId":"px-media-md","components":[
                  {"id":"root","component":"Column","children":["avatarImg","vidCard","audCard","mdText"]},
                  {"id":"avatarImg","component":"Image","variant":"avatar","url":"{{{InlinePng}}}","description":"Avatar"},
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
                Width = 640,
                Height = 720,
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

                Image avatar = Assert.Single(DualHostThemePixelParityTests.FindAll<Image>(surface));
                Assert.Equal(40d, avatar.Bounds.Width, precision: 1);
                Assert.Equal(40d, avatar.Bounds.Height, precision: 1);
                Assert.IsType<EllipseGeometry>(avatar.Clip);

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
}
