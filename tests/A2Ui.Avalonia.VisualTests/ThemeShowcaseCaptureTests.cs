using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.VisualShowcase;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.VisualTests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ThemeShowcaseCollection
{
    public const string Name = "ThemeShowcase";
}

/// <summary>
/// Renders all 80 Avalonia Theme Showcase Matrix scenarios with real Skia rasterization.
/// Always verifies non-null, non-blank frames; writes PNG files only when
/// <c>A2UI_VISUAL_CAPTURE_DIR</c> is set (optionally filtered by <c>A2UI_VISUAL_FILTER</c>).
/// </summary>
[Collection(ThemeShowcaseCollection.Name)]
[Trait("Category", "Visual")]
[Trait("Layer", "VisualCapture")]
public sealed class ThemeShowcaseCaptureTests
{
    public static TheoryData<string, string, string, string> MatrixCells()
    {
        var data = new TheoryData<string, string, string, string>();
        string[] hosts = ["fluent", "fluent2"];
        string[] presets = ["fluent2", "composer"];
        string[] modes = ["light", "dark"];
        IReadOnlyList<ThemeShowcaseScenario> scenarios = ThemeShowcaseMatrix.CreateScenarios();

        foreach (string host in hosts)
        {
            foreach (string preset in presets)
            {
                foreach (string mode in modes)
                {
                    foreach (ThemeShowcaseScenario scenario in scenarios)
                    {
                        data.Add(host, preset, mode, scenario.ScenarioId);
                    }
                }
            }
        }

        return data;
    }

    [AvaloniaTheory]
    [MemberData(nameof(MatrixCells))]
    public void ShowcaseScenario_RendersNonBlankFrame_AndSavesPngWhenRequested(
        string host,
        string preset,
        string mode,
        string scenarioId
    )
    {
        string scenarioKey = ThemeShowcaseMatrix.BuildScenarioKey("avalonia", host, preset, mode, scenarioId);
        string? filter = Environment.GetEnvironmentVariable("A2UI_VISUAL_FILTER");
        if (!string.IsNullOrEmpty(filter) && !scenarioKey.Contains(filter, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ThemeShowcaseScenario scenario = ThemeShowcaseMatrix.CreateScenarios()
            .Single(s => string.Equals(s.ScenarioId, scenarioId, StringComparison.Ordinal));
        bool useFluent2 = string.Equals(host, "fluent2", StringComparison.Ordinal);
        bool useComposer = string.Equals(preset, "composer", StringComparison.Ordinal);
        bool isDark = string.Equals(mode, "dark", StringComparison.Ordinal);

        Application app = Application.Current
            ?? throw new InvalidOperationException("Avalonia Application.Current must be initialized.");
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

            var manager = new SurfaceManager();
            foreach (string message in scenario.Messages)
            {
                manager.Process(message);
            }

            Surface surface = Assert.Single(manager.GetSurfaces());
            using var surfaceHost = new A2UiSurface
            {
                Surface = surface,
                VerticalContentAlignment = VerticalAlignment.Top,
            };
            A2UiSurface.SetHostServices(surfaceHost, sp);

            var window = new Window
            {
                Width = ThemeShowcaseMatrix.ViewportWidth,
                Height = ThemeShowcaseMatrix.ViewportHeight,
                RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light,
                Background = isDark
                    ? new SolidColorBrush(Color.Parse(DesignTokenTestHelper.Default.GetHexRgb("color.bg.canvas", dark: true)))
                    : Brushes.White,
                Content = new ScrollViewer { Content = surfaceHost },
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            try
            {
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                Assert.True(frame.PixelSize.Width > 0 && frame.PixelSize.Height > 0);
                Assert.True(AvaloniaSkiaFrameSmokeTests.HasNonUniformPixels(frame), $"Captured Avalonia frame '{scenarioKey}' appears blank/uniform.");

                string? captureDir = Environment.GetEnvironmentVariable("A2UI_VISUAL_CAPTURE_DIR");
                if (!string.IsNullOrWhiteSpace(captureDir))
                {
                    Directory.CreateDirectory(captureDir);
                    string outputPath = Path.Combine(captureDir, $"{scenarioKey}.png");
                    frame.Save(outputPath, PngBitmapEncoderOptions.Default);
                }
            }
            finally
            {
                window.Close();
            }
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
}
