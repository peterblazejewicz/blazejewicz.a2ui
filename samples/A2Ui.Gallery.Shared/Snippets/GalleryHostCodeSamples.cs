namespace Blazejewicz.A2Ui.Gallery.Shared.Snippets;

/// <summary>
/// Shared quickstart host integration snippets displayed in both galleries' Host Integration Code tabs.
/// </summary>
public static class GalleryHostCodeSamples
{
    /// <summary>Minimal Blazor DI registration snippet.</summary>
    public const string BlazorQuickstartCSharp = """
        builder.Services.AddA2UiBlazor();
        """;

    /// <summary>Minimal Blazor Razor component rendering a v1.0 A2UI surface.</summary>
    public const string BlazorQuickstartRazor = """"
        @using Blazejewicz.A2Ui.Blazor.Components
        @using Blazejewicz.A2Ui.Core.Surfaces
        @inject SurfaceManager Surfaces
        <A2UiSurface SurfaceId="hello" />
        @code {
            protected override void OnInitialized()
            {
                // The SurfaceManager outlives this page, so create the surface only once.
                if (Surfaces.GetSurface("hello") is not null) { return; }
                Surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"hello","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
                Surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"hello","components":[{"id":"root","component":"Text","text":"Hello A2UI!"}]}}""");
            }
        }
        """";

    /// <summary>Minimal Avalonia window code-behind configuring DI and processing a v1.0 A2UI surface.</summary>
    public const string AvaloniaQuickstartCSharp = """"
        using Avalonia.Controls;
        using Blazejewicz.A2Ui.Avalonia.Controls;
        using Blazejewicz.A2Ui.Core.Surfaces;
        using Microsoft.Extensions.DependencyInjection;

        namespace MyApp;

        public partial class MainWindow : Window
        {
            public MainWindow()
            {
                InitializeComponent();
                var hostServices = new ServiceCollection().AddA2UiAvalonia().BuildServiceProvider();
                Closed += (_, _) => hostServices.Dispose();
                A2UiSurface.SetHostServices(this, hostServices);
                var surfaces = hostServices.GetRequiredService<SurfaceManager>();
                surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"hello","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
                surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"hello","components":[{"id":"root","component":"Text","text":"Hello A2UI!"}]}}""");
            }
        }
        """";

    /// <summary>Minimal Avalonia window AXAML hosting an <c>A2UiSurface</c>.</summary>
    public const string AvaloniaQuickstartAxaml = """
        <Window xmlns="https://github.com/avaloniaui"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                xmlns:a2ui="using:Blazejewicz.A2Ui.Avalonia.Controls"
                x:Class="MyApp.MainWindow">
          <a2ui:A2UiSurface SurfaceId="hello" />
        </Window>
        """;
}
