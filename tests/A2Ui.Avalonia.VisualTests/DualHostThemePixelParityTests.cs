using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.VisualTests;

/// <summary>
/// Real-Skia pixel-level checks verifying Avalonia dual host-theme fidelity across
/// FluentTheme and Fluent2Theme in both Fluent 2 and Composer presets (Light and Dark).
/// </summary>
[Collection(ThemeShowcaseCollection.Name)]
[Trait("Category", "Visual")]
public sealed class DualHostThemePixelParityTests
{
    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void ButtonAccent_AndVisibleDivider_RenderExactBrandAndStrokePixels(
        bool useFluent2,
        bool useComposer,
        bool isDark
    )
    {
        RunWithTheme(useFluent2, useComposer, isDark, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-btn","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                """
                {"version":"1.0","updateComponents":{"surfaceId":"px-btn","components":[
                  {"id":"root","component":"Card","child":"col"},
                  {"id":"col","component":"Column","children":["btnP","btnB","btnDft","hdiv","vRow","btnDisabled","cb","cpRadio","sl","tabs"]},
                  {"id":"btnP","component":"Button","variant":"primary","child":"lblP","action":{"event":{"name":"p"}}},
                  {"id":"lblP","component":"Text","text":"Primary","variant":"body"},
                  {"id":"btnB","component":"Button","variant":"borderless","child":"lblB","action":{"event":{"name":"b"}}},
                  {"id":"lblB","component":"Text","text":"Borderless","variant":"body"},
                  {"id":"btnDft","component":"Button","child":"lblDft","action":{"event":{"name":"df"}}},
                  {"id":"lblDft","component":"Text","text":"Default","variant":"body"},
                  {"id":"hdiv","component":"Divider","axis":"horizontal"},
                  {"id":"vRow","component":"Row","children":["vLeft","vdiv","vRight"]},
                  {"id":"vLeft","component":"Text","text":"L"},
                  {"id":"vdiv","component":"Divider","axis":"vertical"},
                  {"id":"vRight","component":"Text","text":"R"},
                  {"id":"btnDisabled","component":"Button","variant":"primary","child":"lblD","action":{"event":{"name":"d"}},"@checks":[{"condition":false,"message":"Blocked"}]},
                  {"id":"lblD","component":"Text","text":"Disabled","variant":"body"},
                  {"id":"cb","component":"CheckBox","label":"Check","value":true},
                  {"id":"cpRadio","component":"ChoicePicker","label":"Choice","variant":"mutuallyExclusive","displayStyle":"checkbox","options":[{"label":"A","value":"a"},{"label":"B","value":"b"}],"value":["a"]},
                  {"id":"sl","component":"Slider","label":"Slider","min":0,"max":100,"value":50},
                  {"id":"tabs","component":"Tabs","tabs":[{"title":"One","child":"t1"},{"title":"Two","child":"t2"}]},
                  {"id":"t1","component":"Text","text":"Tab 1 body"},
                  {"id":"t2","component":"Text","text":"Tab 2 body"}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-btn");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window
            {
                Width = 640,
                Height = 640,
                RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = surface,
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);

                DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
                Color expectedBrand = Color.Parse(tokens.GetHexRgb("color.brand.bg", dark: isDark, composer: useComposer));
                Color expectedBrandFg = Color.Parse(tokens.GetHexRgb("color.brand.fg", dark: isDark, composer: useComposer));
                Color expectedBrandText = Color.Parse(tokens.GetHexRgb("color.brand.text", dark: isDark, composer: useComposer));
                Color expectedStroke = Color.Parse(tokens.GetHexRgb("color.stroke.default", dark: isDark, composer: useComposer));
                Color expectedCard = Color.Parse(tokens.GetHexRgb("color.bg.surface", dark: isDark, composer: useComposer));

                List<Button> buttons = FindAll<Button>(surface);
                Button primaryBtn = buttons.First(b => b.Classes.Contains("accent") && b.IsEnabled);
                Point btnSample = primaryBtn.TranslatePoint(new Point(4, primaryBtn.Bounds.Height / 2), window)!.Value;
                Color actualBtn = SamplePixel(frame, (int)btnSample.X, (int)btnSample.Y);
                AssertColorNear(expectedBrand, actualBtn, tolerance: 12, $"primary button bg ({useFluent2}/{useComposer}/{isDark})");
                TextBlock primaryText = FindAll<TextBlock>(primaryBtn).Single();
                Assert.Equal(expectedBrandFg, Assert.IsType<SolidColorBrush>(primaryText.Foreground).Color);

                Button borderlessBtn = buttons.First(b => b.Classes.Contains("borderless"));
                TextBlock borderlessText = FindAll<TextBlock>(borderlessBtn).Single();
                Assert.Equal(expectedBrandText, Assert.IsType<SolidColorBrush>(borderlessText.Foreground).Color);

                Button defaultBtn = buttons.First(b => !b.Classes.Contains("accent") && !b.Classes.Contains("borderless") && b.IsEnabled);
                Assert.Equal(expectedCard, Assert.IsType<SolidColorBrush>(defaultBtn.Background).Color);

                Button disabledBtn = buttons.First(b => !b.IsEnabled);
                Assert.True(disabledBtn.Opacity < 0.8, $"Disabled button opacity not dimmed: {disabledBtn.Opacity}");
                Point disSample = disabledBtn.TranslatePoint(new Point(4, disabledBtn.Bounds.Height / 2), window)!.Value;
                Color actualDis = SamplePixel(frame, (int)disSample.X, (int)disSample.Y);
                Assert.NotEqual(actualBtn, actualDis);

                List<Separator> separators = FindAll<Separator>(surface);
                Assert.Equal(2, separators.Count);
                Assert.NotEqual(expectedCard, expectedStroke);
                Separator hSep = separators.Single(s => s.Classes.Contains("DividerHorizontal"));
                Assert.True(hSep.Bounds.Height >= 1 && hSep.Bounds.Width >= 20, $"Horizontal separator collapsed to {hSep.Bounds.Width}x{hSep.Bounds.Height}");
                Assert.Equal(expectedStroke, Assert.IsType<SolidColorBrush>(hSep.Background).Color);
                AssertRegionHasPixelNear(frame, hSep, window, expectedStroke, tolerance: 18, padX: 0, padY: 1, $"horizontal separator ({useFluent2}/{useComposer}/{isDark})");

                Separator vSep = separators.Single(s => s.Classes.Contains("DividerVertical"));
                Assert.True(vSep.Bounds.Width >= 1 && vSep.Bounds.Height >= 16, $"Vertical separator collapsed to {vSep.Bounds.Width}x{vSep.Bounds.Height}");
                Assert.Equal(expectedStroke, Assert.IsType<SolidColorBrush>(vSep.Background).Color);
                AssertRegionHasPixelNear(frame, vSep, window, expectedStroke, tolerance: 18, padX: 1, padY: 0, $"vertical separator ({useFluent2}/{useComposer}/{isDark})");

                CheckBox checkBox = Assert.Single(FindAll<CheckBox>(surface));
                Control? checkRect = checkBox.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "NormalRectangle");
                Assert.NotNull(checkRect);
                AssertRegionHasPixelNear(frame, checkRect, window, expectedBrand, tolerance: 18, padX: 0, padY: 0, $"checkbox brand fill ({useFluent2}/{useComposer}/{isDark})");

                RadioButton radio = FindAll<RadioButton>(surface).First(r => r.IsChecked == true);
                Control? radioRing = radio.GetVisualDescendants().OfType<Ellipse>().FirstOrDefault(e => e.Name == "CheckOuterEllipse");
                Assert.NotNull(radioRing);
                AssertRegionHasPixelNear(frame, radioRing, window, expectedBrand, tolerance: 18, padX: 0, padY: 0, $"radiobutton brand fill ({useFluent2}/{useComposer}/{isDark})");

                Slider slider = Assert.Single(FindAll<Slider>(surface));
                RepeatButton? decreaseTrack = slider.GetVisualDescendants().OfType<RepeatButton>().FirstOrDefault(rb => rb.Name == "PART_DecreaseButton");
                Assert.NotNull(decreaseTrack);
                Thumb? thumb = slider.GetVisualDescendants().OfType<Thumb>().FirstOrDefault();
                Assert.NotNull(thumb);
                Point trackOrigin = decreaseTrack.TranslatePoint(new Point(0, 0), window)!.Value;
                Point thumbOrigin = thumb.TranslatePoint(new Point(0, 0), window)!.Value;
                Assert.True(thumbOrigin.X > trackOrigin.X + 8, $"Expected slider decrease track left of thumb (trackX={trackOrigin.X}, thumbX={thumbOrigin.X}).");
                int sampleX = (int)((trackOrigin.X + thumbOrigin.X) / 2);
                int y0 = (int)Math.Max(0, Math.Floor(trackOrigin.Y) - 2);
                int y1 = (int)Math.Min(frame.PixelSize.Height - 1, Math.Ceiling(trackOrigin.Y + decreaseTrack.Bounds.Height) + 2);
                bool foundTrackBrand = false;
                for (int y = y0; y <= y1; y++)
                {
                    Color actual = SamplePixel(frame, sampleX, y);
                    if (
                        Math.Abs(expectedBrand.R - actual.R) <= 18
                        && Math.Abs(expectedBrand.G - actual.G) <= 18
                        && Math.Abs(expectedBrand.B - actual.B) <= 18
                    )
                    {
                        foundTrackBrand = true;
                        break;
                    }
                }

                Assert.True(foundTrackBrand, $"slider filled track ({useFluent2}/{useComposer}/{isDark}): no pixel near #{expectedBrand.R:X2}{expectedBrand.G:X2}{expectedBrand.B:X2} at x={sampleX} in y=[{y0}..{y1}].");
                Assert.Equal(expectedBrand, Assert.IsType<SolidColorBrush>(thumb.Background).Color);
                AssertRegionHasPixelNear(frame, thumb, window, expectedBrand, tolerance: 18, padX: 0, padY: 0, $"slider thumb ({useFluent2}/{useComposer}/{isDark})");

                TabItem selectedTab = FindAll<TabItem>(surface).First(t => t.IsSelected);
                Assert.Equal(expectedBrandText, Assert.IsType<SolidColorBrush>(selectedTab.Foreground).Color);
                Control? selectedPipe = selectedTab.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == "PART_SelectedPipe");
                Assert.NotNull(selectedPipe);
                Assert.Equal(global::Avalonia.Layout.HorizontalAlignment.Stretch, selectedPipe.HorizontalAlignment);
                double expectedMinPipeWidth = selectedTab.Bounds.Width - selectedTab.Padding.Left - selectedTab.Padding.Right - 2;
                Assert.True(
                    selectedPipe.Bounds.Width >= expectedMinPipeWidth && selectedPipe.Bounds.Width > 24,
                    $"Selected tab underline did not stretch across tab header: pipe={selectedPipe.Bounds.Width}, tab={selectedTab.Bounds.Width}, pad=({selectedTab.Padding.Left},{selectedTab.Padding.Right}) ({useFluent2}/{useComposer}/{isDark})."
                );
                TabControl tabControl = Assert.Single(FindAll<TabControl>(surface));
                Assert.NotNull(tabControl);
                var contentHost = tabControl.GetVisualDescendants()
                    .OfType<global::Avalonia.Controls.Presenters.ContentPresenter>()
                    .FirstOrDefault(cp => cp.Name == "PART_SelectedContentHost");
                Assert.NotNull(contentHost);
                Assert.Equal(tokens.GetDimensionPx("space.m", useComposer), contentHost.Padding.Top);
                Assert.Equal(0, contentHost.Padding.Bottom);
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
    public void CustomSecondaryButton_RendersConsumerColorWithoutCodeChanges(bool useFluent2)
    {
        RunWithTheme(useFluent2, useComposer: false, isDark: false, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-sec","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                """
                {"version":"1.0","updateComponents":{"surfaceId":"px-sec","components":[
                  {"id":"root","component":"Button","variant":"secondary","child":"lbl","action":{"event":{"name":"s"}}},
                  {"id":"lbl","component":"Text","text":"   ","variant":"body"}
                ]}}
                """
            );
            surface.Resources["CustomSecondaryBg"] = new SolidColorBrush(Color.Parse("#722ED1"));
            var style = new Style(x => x.OfType<A2UiSurface>().Descendant().OfType<Button>().Class("secondary"));
            style.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, new DynamicResourceExtension("CustomSecondaryBg")));
            surface.Styles.Add(style);
            surface.Surface = manager.GetSurface("px-sec");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window { Width = 320, Height = 160, RequestedThemeVariant = ThemeVariant.Light, Content = surface };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                Button btn = Assert.Single(FindAll<Button>(surface));
                Point sample = btn.TranslatePoint(new Point(8, btn.Bounds.Height / 2), window)!.Value;
                AssertColorNear(Color.Parse("#722ED1"), SamplePixel(frame, (int)sample.X, (int)sample.Y), tolerance: 12, "custom secondary button");
            }
            finally
            {
                window.Close();
            }
        });
    }

    internal static void RunWithTheme(bool useFluent2, bool useComposer, bool isDark, Action<A2UiSurface, IServiceProvider> action)
    {
        Application app = Application.Current ?? throw new InvalidOperationException("Avalonia Application.Current must be initialized.");
        List<IStyle> originalStyles = [.. app.Styles];
        ThemeVariant? originalVariant = app.RequestedThemeVariant;
        try
        {
            app.Styles.Clear();
            foreach (IStyle style in originalStyles)
            {
                if (style is FluentTheme or Fluent2Theme)
                {
                    continue;
                }

                app.Styles.Add(style);
            }

            app.Styles.Add(useFluent2 ? new Fluent2Theme() : new FluentTheme());
            app.RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;

            var services = new ServiceCollection();
            services.AddA2UiAvalonia(options => options.UseComposerTheme = useComposer);
            using ServiceProvider sp = services.BuildServiceProvider();
            using var surface = new A2UiSurface();
            action(surface, sp);
        }
        finally
        {
            app.Styles.Clear();
            foreach (IStyle style in originalStyles)
            {
                app.Styles.Add(style);
            }

            app.RequestedThemeVariant = originalVariant;
        }
    }

    internal static Color SamplePixel(WriteableBitmap bitmap, int x, int y)
    {
        int cx = Math.Clamp(x, 0, bitmap.PixelSize.Width - 1);
        int cy = Math.Clamp(y, 0, bitmap.PixelSize.Height - 1);
        using var fb = bitmap.Lock();
        byte[] row = new byte[fb.RowBytes];
        Marshal.Copy(IntPtr.Add(fb.Address, cy * fb.RowBytes), row, 0, fb.RowBytes);
        byte r = row[cx * 4];
        byte g = row[(cx * 4) + 1];
        byte b = row[(cx * 4) + 2];
        byte a = row[(cx * 4) + 3];
        return bitmap.Format == global::Avalonia.Platform.PixelFormat.Bgra8888
            ? Color.FromArgb(a, b, g, r)
            : Color.FromArgb(a, r, g, b);
    }

    internal static void AssertColorNear(Color expected, Color actual, int tolerance, string label)
    {
        int dr = Math.Abs(expected.R - actual.R);
        int dg = Math.Abs(expected.G - actual.G);
        int db = Math.Abs(expected.B - actual.B);
        Assert.True(
            dr <= tolerance && dg <= tolerance && db <= tolerance,
            $"{label}: expected #{expected.R:X2}{expected.G:X2}{expected.B:X2}, got #{actual.R:X2}{actual.G:X2}{actual.B:X2}"
        );
    }

    internal static void AssertRegionHasPixelNear(
        WriteableBitmap frame,
        Control control,
        Window window,
        Color expected,
        int tolerance,
        int padX,
        int padY,
        string label
    )
    {
        Point? origin = control.TranslatePoint(new Point(0, 0), window);
        Assert.NotNull(origin);
        int x0 = (int)Math.Max(0, Math.Floor(origin.Value.X) - padX);
        int y0 = (int)Math.Max(0, Math.Floor(origin.Value.Y) - padY);
        int x1 = (int)Math.Min(frame.PixelSize.Width - 1, Math.Ceiling(origin.Value.X + control.Bounds.Width) + padX);
        int y1 = (int)Math.Min(frame.PixelSize.Height - 1, Math.Ceiling(origin.Value.Y + control.Bounds.Height) + padY);
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                Color actual = SamplePixel(frame, x, y);
                if (
                    Math.Abs(expected.R - actual.R) <= tolerance
                    && Math.Abs(expected.G - actual.G) <= tolerance
                    && Math.Abs(expected.B - actual.B) <= tolerance
                )
                {
                    return;
                }
            }
        }

        Color center = SamplePixel(frame, (x0 + x1) / 2, (y0 + y1) / 2);
        Assert.Fail(
            $"{label}: no pixel near #{expected.R:X2}{expected.G:X2}{expected.B:X2} in [{x0},{y0}..{x1},{y1}] (center=#{center.R:X2}{center.G:X2}{center.B:X2})"
        );
    }

    internal static List<T> FindAll<T>(Control root) where T : Control
    {
        var results = new List<T>();
        Walk(root, results);
        return results;
    }

    private static void Walk<T>(Visual node, List<T> results) where T : Control
    {
        if (node is T match)
        {
            results.Add(match);
        }

        foreach (Visual child in node.GetVisualChildren())
        {
            Walk(child, results);
        }
    }
}
