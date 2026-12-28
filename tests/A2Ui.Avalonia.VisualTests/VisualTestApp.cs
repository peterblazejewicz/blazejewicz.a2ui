using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

[assembly: AvaloniaTestApplication(typeof(Blazejewicz.A2Ui.Avalonia.VisualTests.VisualTestApp))]
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]

namespace Blazejewicz.A2Ui.Avalonia.VisualTests;

/// <summary>
/// Headless Avalonia application configured with real Skia rasterization and bundled Inter font
/// for isolated visual tests.
/// </summary>
public sealed class VisualTestApp : Application
{
    public override void Initialize() => this.Styles.Add(new FluentTheme());

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<VisualTestApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont();
}
