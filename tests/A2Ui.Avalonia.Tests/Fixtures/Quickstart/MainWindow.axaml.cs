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
