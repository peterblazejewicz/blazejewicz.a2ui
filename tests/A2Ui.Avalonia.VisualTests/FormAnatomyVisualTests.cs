using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.VisualTests;

/// <summary>
/// Real-Skia visual checks verifying unified Avalonia form anatomy, unclipped date picker
/// icons, muted dark-mode placeholders, and danger-colored invalid borders across both
/// FluentTheme and Fluent2Theme.
/// </summary>
[Collection(ThemeShowcaseCollection.Name)]
[Trait("Category", "Visual")]
public sealed class FormAnatomyVisualTests
{
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FormAnatomy_LabelsPlaceholderInvalidBorderAndDateIcon_RenderCorrectly(
        bool useFluent2,
        bool isDark
    )
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: false, isDark, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-form","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process(
                """
                {"version":"1.0","updateDataModel":{"surfaceId":"px-form","path":"/","value":{"empty":"","bad":""}}}
                """
            );
            manager.Process(
                """
                {"version":"1.0","updateComponents":{"surfaceId":"px-form","components":[
                  {"id":"root","component":"Card","child":"col"},
                  {"id":"col","component":"Column","children":["tfPlaceholder","tfInvalid","dtDate","dtTime"]},
                  {"id":"tfPlaceholder","component":"TextField","label":"Email address","placeholder":"Enter your email","value":{"@path":"/empty"}},
                  {"id":"tfInvalid","component":"TextField","label":"Required code","value":{"@path":"/bad"},"@checks":[{"condition":false,"message":"Code is required"}]},
                  {"id":"dtDate","component":"DateTimeInput","label":"Start date","enableDate":true,"enableTime":false},
                  {"id":"dtTime","component":"DateTimeInput","label":"Start time","enableDate":false,"enableTime":true}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-form");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window
            {
                Width = 640,
                Height = 480,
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
                Color expectedMuted = Color.Parse(tokens.GetHexRgb("color.fg.muted", dark: isDark));
                Color expectedDangerBorder = Color.Parse(tokens.GetHexRgb("color.danger.border", dark: isDark));
                Color expectedCard = Color.Parse(tokens.GetHexRgb("color.bg.surface", dark: isDark));
                Color expectedInputBg = Color.Parse(tokens.GetHexRgb("color.bg.input", dark: isDark));

                // 1. Stacked field labels appear above their corresponding inputs and render visible text pixels.
                List<TextBlock> labels = [.. DualHostThemePixelParityTests.FindAll<TextBlock>(surface).Where(tb => tb.Classes.Contains("FieldLabel"))];
                Assert.Equal(4, labels.Count);

                List<TextBox> textBoxes = [.. DualHostThemePixelParityTests.FindAll<TextBox>(surface)
                    .Where(tb => tb.FindAncestorOfType<CalendarDatePicker>() is null)];
                Assert.Equal(2, textBoxes.Count);

                Point labelTop = labels[0].TranslatePoint(new Point(0, 0), window)!.Value;
                Point boxTop = textBoxes[0].TranslatePoint(new Point(0, 0), window)!.Value;
                Assert.True(
                    labelTop.Y + labels[0].Bounds.Height <= boxTop.Y + 1,
                    $"Expected stacked label above TextBox (labelBottom={labelTop.Y + labels[0].Bounds.Height}, boxTop={boxTop.Y})."
                );
                Assert.True(
                    RegionHasPixelDistinctFrom(frame, labels[0], window, expectedCard, tolerance: 24),
                    $"Stacked label text did not render visible pixels ({useFluent2}/{isDark})."
                );

                // 2. Placeholder uses muted foreground token and renders distinct pixels inside dark/light input.
                Assert.Equal(expectedMuted, Assert.IsType<SolidColorBrush>(textBoxes[0].PlaceholderForeground).Color);
                Assert.True(
                    RegionHasPixelDistinctFrom(frame, textBoxes[0], window, expectedInputBg, tolerance: 20, insetY: 6),
                    $"TextBox placeholder did not render visible pixels ({useFluent2}/{isDark})."
                );

                // 3. Invalid TextBox renders the danger border color along its outer border edge.
                TextBox invalidBox = textBoxes[1];
                Assert.Contains("invalid", invalidBox.Classes);
                Assert.True(
                    BorderHasPixelNear(frame, invalidBox, window, expectedDangerBorder, tolerance: 24),
                    $"Invalid TextBox did not render danger border color #{expectedDangerBorder.R:X2}{expectedDangerBorder.G:X2}{expectedDangerBorder.B:X2} ({useFluent2}/{isDark})."
                );

                // 4. CalendarDatePicker button icon is unclipped (>= 20 DIP tall) and renders visible pixels.
                CalendarDatePicker datePicker = Assert.Single(DualHostThemePixelParityTests.FindAll<CalendarDatePicker>(surface));
                Button? calendarButton = datePicker.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "PART_Button");
                Assert.NotNull(calendarButton);
                Assert.True(
                    calendarButton.Bounds.Height >= 20 && calendarButton.Bounds.Width >= 20,
                    $"CalendarDatePicker icon button looks clipped: {calendarButton.Bounds.Width}x{calendarButton.Bounds.Height}."
                );
                Assert.True(
                    RegionHasPixelDistinctFrom(frame, calendarButton, window, expectedInputBg, tolerance: 20),
                    $"CalendarDatePicker icon did not render visible pixels ({useFluent2}/{isDark})."
                );

                // 5. Time-only TimePicker stretches full-width matching sibling CalendarDatePicker.
                TimePicker timePicker = Assert.Single(DualHostThemePixelParityTests.FindAll<TimePicker>(surface));
                Point dateOrigin = datePicker.TranslatePoint(new Point(0, 0), window)!.Value;
                Point timeOrigin = timePicker.TranslatePoint(new Point(0, 0), window)!.Value;
                Assert.True(
                    Math.Abs(timePicker.Bounds.Width - datePicker.Bounds.Width) <= 2,
                    $"Expected TimePicker full width matching CalendarDatePicker ({timePicker.Bounds.Width} vs {datePicker.Bounds.Width}, {useFluent2}/{isDark})."
                );
                Assert.True(
                    Math.Abs(timeOrigin.X - dateOrigin.X) <= 2,
                    $"Expected TimePicker left edge aligned with CalendarDatePicker ({timeOrigin.X} vs {dateOrigin.X}, {useFluent2}/{isDark})."
                );
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static bool RegionHasPixelDistinctFrom(
        WriteableBitmap frame,
        Control control,
        Window window,
        Color background,
        int tolerance,
        int insetY = 2
    )
    {
        Point origin = control.TranslatePoint(new Point(0, 0), window)!.Value;
        int x0 = (int)Math.Max(0, origin.X + 2);
        int y0 = (int)Math.Max(0, origin.Y + insetY);
        int x1 = (int)Math.Min(frame.PixelSize.Width - 1, origin.X + control.Bounds.Width - 2);
        int y1 = (int)Math.Min(frame.PixelSize.Height - 1, origin.Y + control.Bounds.Height - insetY);
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                Color c = DualHostThemePixelParityTests.SamplePixel(frame, x, y);
                if (
                    Math.Abs(c.R - background.R) > tolerance
                    || Math.Abs(c.G - background.G) > tolerance
                    || Math.Abs(c.B - background.B) > tolerance
                )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool BorderHasPixelNear(
        WriteableBitmap frame,
        Control control,
        Window window,
        Color expected,
        int tolerance
    )
    {
        Point origin = control.TranslatePoint(new Point(0, 0), window)!.Value;
        int xStart = (int)Math.Max(0, origin.X);
        int xEnd = (int)Math.Min(frame.PixelSize.Width - 1, origin.X + control.Bounds.Width - 1);
        int yTop = (int)Math.Max(0, origin.Y);
        int yBottom = (int)Math.Min(frame.PixelSize.Height - 1, origin.Y + control.Bounds.Height - 1);
        int xMid = (xStart + xEnd) / 2;

        for (int dy = -1; dy <= 3; dy++)
        {
            Color top = DualHostThemePixelParityTests.SamplePixel(frame, xMid, yTop + dy);
            Color bottom = DualHostThemePixelParityTests.SamplePixel(frame, xMid, yBottom - dy);
            if (IsNear(top, expected, tolerance) || IsNear(bottom, expected, tolerance))
            {
                return true;
            }
        }

        return false;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompositeDateTimeInput_InNarrowColumn_DoesNotOverlapOverflowOrMisalignHeights(bool useFluent2)
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: true, isDark: false, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-narrow-dt","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"px-narrow-dt","path":"/","value":{"when":"2025-07-15T19:00:00Z"}}}""");
            manager.Process(
                """
                {"version":"1.0","updateComponents":{"surfaceId":"px-narrow-dt","components":[
                  {"id":"root","component":"Column","children":["dt"]},
                  {"id":"dt","component":"DateTimeInput","label":"Event Date & Time","enableDate":true,"enableTime":true,"value":{"@path":"/when"}}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-narrow-dt");
            A2UiSurface.SetHostServices(surface, sp);

            var columnHost = new Border { Width = 320, HorizontalAlignment = HorizontalAlignment.Left, Child = surface };
            var window = new Window
            {
                Width = 480,
                Height = 240,
                RequestedThemeVariant = ThemeVariant.Light,
                Content = columnHost,
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                CalendarDatePicker datePicker = Assert.Single(DualHostThemePixelParityTests.FindAll<CalendarDatePicker>(surface));
                TimePicker timePicker = Assert.Single(DualHostThemePixelParityTests.FindAll<TimePicker>(surface));
                Point dateOrigin = datePicker.TranslatePoint(new Point(0, 0), window)!.Value;
                Point timeOrigin = timePicker.TranslatePoint(new Point(0, 0), window)!.Value;
                Point colOrigin = columnHost.TranslatePoint(new Point(0, 0), window)!.Value;

                Assert.True(datePicker.Bounds.Width > 80 && timePicker.Bounds.Width > 80, $"Unexpected narrow widths: date={datePicker.Bounds.Width}, time={timePicker.Bounds.Width}");
                Assert.True(dateOrigin.X + datePicker.Bounds.Width <= timeOrigin.X + 0.5, $"DatePicker overlaps TimePicker: dateRight={dateOrigin.X + datePicker.Bounds.Width}, timeLeft={timeOrigin.X}");
                Assert.True(timeOrigin.X + timePicker.Bounds.Width <= colOrigin.X + columnHost.Bounds.Width + 1.0, $"TimePicker overflows 320px column: timeRight={timeOrigin.X + timePicker.Bounds.Width}, colRight={colOrigin.X + columnHost.Bounds.Width}");
                Assert.True(Math.Abs(datePicker.Bounds.Height - timePicker.Bounds.Height) <= 2.0, $"DatePicker/TimePicker height mismatch: {datePicker.Bounds.Height} vs {timePicker.Bounds.Height}");
                Assert.True(timePicker.Bounds.Width >= 96, $"TimePicker squished below 96px minimum: {timePicker.Bounds.Width}");

                Button? flyoutButton = timePicker.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "PART_FlyoutButton");
                Assert.NotNull(flyoutButton);
                Point flyoutOrigin = flyoutButton.TranslatePoint(new Point(0, 0), window)!.Value;
                Assert.True(
                    Math.Abs(flyoutButton.Bounds.Height - datePicker.Bounds.Height) <= 1.5,
                    $"TimePicker PART_FlyoutButton height mismatch vs CalendarDatePicker: {flyoutButton.Bounds.Height} vs {datePicker.Bounds.Height} (useFluent2={useFluent2})"
                );
                Assert.True(
                    Math.Abs(flyoutOrigin.Y - dateOrigin.Y) <= 1.5,
                    $"TimePicker PART_FlyoutButton Y mismatch vs CalendarDatePicker: {flyoutOrigin.Y} vs {dateOrigin.Y} (useFluent2={useFluent2})"
                );
                Assert.True(
                    Math.Abs(flyoutButton.Bounds.Width - timePicker.Bounds.Width) <= 1.0,
                    $"TimePicker PART_FlyoutButton inset horizontally: {flyoutButton.Bounds.Width} vs {timePicker.Bounds.Width} (useFluent2={useFluent2})"
                );
                Assert.Null(flyoutButton.FocusAdorner);

                double flyoutMidY = flyoutOrigin.Y + (flyoutButton.Bounds.Height / 2);
                TextBox? dateBox = datePicker.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(tb => tb.Name == "PART_TextBox");
                Assert.NotNull(dateBox);
                Point dateBoxOrigin = dateBox.TranslatePoint(new Point(0, 0), window)!.Value;
                double dateMidY = dateBoxOrigin.Y + (dateBox.Bounds.Height / 2);

                foreach (string partName in (string[])["PART_HourTextBlock", "PART_MinuteTextBlock"])
                {
                    TextBlock? part = timePicker.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(tb => tb.Name == partName);
                    Assert.NotNull(part);
                    Assert.Equal(VerticalAlignment.Center, part.VerticalAlignment);
                    Assert.Equal(new Thickness(0), part.Padding);

                    Point partOrigin = part.TranslatePoint(new Point(0, 0), window)!.Value;
                    double partMidY = partOrigin.Y + (part.Bounds.Height / 2);
                    Assert.True(
                        Math.Abs(partMidY - flyoutMidY) <= 1.5,
                        $"TimePicker {partName} vertical midpoint {partMidY} misaligned vs flyout button {flyoutMidY} (useFluent2={useFluent2})."
                    );
                    Assert.True(
                        Math.Abs(partMidY - dateMidY) <= 2.0,
                        $"TimePicker {partName} vertical midpoint {partMidY} misaligned vs CalendarDatePicker {dateMidY} (useFluent2={useFluent2})."
                    );
                }

                Color expectedFocus = Color.Parse(DesignTokenTestHelper.Default.GetHexRgb("color.stroke.focus", dark: false, composer: true));
                flyoutButton.Focus();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(expectedFocus, Assert.IsType<SolidColorBrush>(timePicker.BorderBrush).Color);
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
    public void CompositeDateTimeInput_InAutoSizedRow_KeepsReadableTimePickerWidth(bool useFluent2)
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: true, isDark: false, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-row-dt","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"px-row-dt","path":"/","value":{"when":"2025-12-15T17:00:00Z"}}}""");
            manager.Process(
                """
                {"version":"1.0","updateComponents":{"surfaceId":"px-row-dt","components":[
                  {"id":"root","component":"Row","align":"center","children":["dt","proj"]},
                  {"id":"dt","component":"DateTimeInput","label":"Due","enableDate":true,"enableTime":true,"value":{"@path":"/when"}},
                  {"id":"proj","component":"Text","text":"Backend","variant":"caption"}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-row-dt");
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
                TimePicker timePicker = Assert.Single(DualHostThemePixelParityTests.FindAll<TimePicker>(surface));
                Assert.True(timePicker.Bounds.Width >= 96, $"TimePicker squished in auto-sized row: width={timePicker.Bounds.Width}");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TimePickerPopup_SelectedItem_UsesBrandHighlightAndContrastingForeground(bool useFluent2, bool isDark)
    {
        DualHostThemePixelParityTests.RunWithTheme(useFluent2, useComposer: false, isDark, (surface, sp) =>
        {
            var manager = new SurfaceManager();
            manager.Process($$$"""{"version":"1.0","createSurface":{"surfaceId":"px-tp-popup","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}""");
            manager.Process("""{"version":"1.0","updateDataModel":{"surfaceId":"px-tp-popup","path":"/","value":{"when":"17:00:00"}}}""");
            manager.Process(
                """
                {"version":"1.0","updateComponents":{"surfaceId":"px-tp-popup","components":[
                  {"id":"root","component":"DateTimeInput","label":"Due time","enableDate":false,"enableTime":true,"value":{"@path":"/when"}}
                ]}}
                """
            );

            surface.Surface = manager.GetSurface("px-tp-popup");
            A2UiSurface.SetHostServices(surface, sp);

            var window = new Window
            {
                Width = 480,
                Height = 360,
                RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = surface,
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Popup? popup = null;
            try
            {
                TimePicker timePicker = Assert.Single(DualHostThemePixelParityTests.FindAll<TimePicker>(surface));
                popup = timePicker.GetVisualDescendants().OfType<Popup>().FirstOrDefault(p => p.Name == "PART_Popup");
                Assert.NotNull(popup);
                popup.Open();
                Dispatcher.UIThread.RunJobs();

                TimePickerPresenter presenter = Assert.IsType<TimePickerPresenter>(popup.Child);
                presenter.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
                Color expectedBrandBg = Color.Parse(tokens.GetHexRgb("color.brand.bg", dark: isDark));
                Color expectedBrandFg = Color.Parse(tokens.GetHexRgb("color.brand.fg", dark: isDark));

                if (useFluent2)
                {
                    Border? highlight = presenter.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.Name == "HighlightRect");
                    Assert.NotNull(highlight);
                    Assert.Equal(expectedBrandBg, Assert.IsType<SolidColorBrush>(highlight.Background).Color);
                }
                else
                {
                    Rectangle? highlight = presenter.GetVisualDescendants().OfType<Rectangle>().FirstOrDefault(r => r.Name == "HighlightRect");
                    Assert.NotNull(highlight);
                    Assert.Equal(expectedBrandBg, Assert.IsType<SolidColorBrush>(highlight.Fill).Color);
                }

                List<ListBoxItem> selectedItems = [.. presenter.GetVisualDescendants()
                    .OfType<DateTimePickerPanel>()
                    .SelectMany(p => p.Children.OfType<ListBoxItem>())
                    .Where(item => item.IsSelected)];
                Assert.NotEmpty(selectedItems);

                foreach (ListBoxItem item in selectedItems)
                {
                    ContentPresenter? cp = item.GetVisualDescendants()
                        .OfType<ContentPresenter>()
                        .FirstOrDefault(p => p.Name == "PART_ContentPresenter");
                    Assert.NotNull(cp);
                    Assert.True(
                        cp.Background is null || (cp.Background is ISolidColorBrush sb && sb.Color.A == 0),
                        $"Expected transparent selected background inside TimePickerPresenter, got {cp.Background} (useFluent2={useFluent2}, isDark={isDark})."
                    );
                    Assert.Equal(expectedBrandFg, Assert.IsType<SolidColorBrush>(cp.Foreground).Color);
                }
            }
            finally
            {
                popup?.Close();
                window.Close();
            }
        });
    }

    private static bool IsNear(Color actual, Color expected, int tolerance) =>
        Math.Abs(actual.R - expected.R) <= tolerance
        && Math.Abs(actual.G - expected.G) <= tolerance
        && Math.Abs(actual.B - expected.B) <= tolerance;
}
