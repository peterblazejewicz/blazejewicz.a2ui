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
                Surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"hello","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
                Surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"hello","components":[{"id":"root","component":"Text","text":"Hello A2UI!"}]}}""");
            }
        }
        """";

    /// <summary>Minimal Avalonia DI registration and surface setup snippet.</summary>
    public const string AvaloniaQuickstartCSharp = """"
        using Blazejewicz.A2Ui.Avalonia;
        using Blazejewicz.A2Ui.Core.Surfaces;
        using Microsoft.Extensions.DependencyInjection;

        var hostServices = new ServiceCollection().AddA2UiAvalonia().BuildServiceProvider();
        var surfaces = hostServices.GetRequiredService<SurfaceManager>();
        surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"hello","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
        surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"hello","components":[{"id":"root","component":"Text","text":"Hello A2UI!"}]}}""");
        var surface = surfaces.GetSurface("hello");
        """";

    /// <summary>Minimal Avalonia AXAML hosting an <c>A2UiSurface</c>.</summary>
    public const string AvaloniaQuickstartAxaml = """
        <a2ui:A2UiSurface xmlns:a2ui="using:Blazejewicz.A2Ui.Avalonia.Controls"
                          a2ui:A2UiSurface.HostServices="{Binding HostServices}"
                          Surface="{Binding Surface}" />
        """;
}
