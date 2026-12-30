# Blazejewicz.A2Ui

Declarative, streaming [A2UI (Agent-to-User Interface)](https://github.com/a2ui-project/a2ui) client SDK for **.NET 10** (`net10.0` LTS) / C# 14 with native **Blazor** (Web & Blazor Hybrid) and **Avalonia 12** (Desktop & WebAssembly) renderers supporting protocol versions `v0.9`, `v0.9.1`, and `v1.0`.

## Packages

| Goal | Package to Install | Transitive Dependencies Included | Status |
|---|---|---|---|
| Web & Blazor Hybrid UI (MAUI, WPF, WinForms) | `Blazejewicz.A2Ui.Blazor` | `Blazejewicz.A2Ui.Core` | Pre-1.0 |
| Desktop & WebAssembly UI (Avalonia 12) | `Blazejewicz.A2Ui.Avalonia` | `Blazejewicz.A2Ui.Core` | Pre-1.0 |
| AG-UI streaming bridge | `Blazejewicz.A2Ui.AgUi` | `Blazejewicz.A2Ui.Core`, `Blazejewicz.AgUi.Protocol` | Pre-1.0 |
| A2UI Composer iframe bridge | `Blazejewicz.A2Ui.Composer.Blazor` or `Blazejewicz.A2Ui.Composer.Avalonia` | `Blazejewicz.A2Ui.Composer`, renderer | Preview |

All library packages are NativeAOT-compatible (`<IsAotCompatible>true</IsAotCompatible>`) and browser-portable.

## Quick Start — Blazor

Register services in `Program.cs` (and load `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css` in your host layout):

```csharp
builder.Services.AddA2UiBlazor();
```

Render a `v1.0` surface in an interactive Razor component:

```razor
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
```

## Quick Start — Avalonia

Requires Avalonia `12.2.2` minimum, `Microsoft.Extensions.DependencyInjection`, and a host theme (`<Fluent2Theme />` or `<FluentTheme />`) in `App.axaml`. Replace `MyApp` with your namespace:

```csharp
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
```

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:a2ui="using:Blazejewicz.A2Ui.Avalonia.Controls"
        x:Class="MyApp.MainWindow">
  <a2ui:A2UiSurface SurfaceId="hello" />
</Window>
```

## Documentation & Links

- [Live WebAssembly Showcase & Playground](https://peterblazejewicz.github.io/blazejewicz.a2ui/)
- [Getting Started Tutorial](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/getting-started.md)
- [Architecture & Basic Catalog Reference](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/architecture.md)
- [Theming Guide](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/theming.md)
- [Custom Catalogs Guide](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/custom-catalogs.md)
- [Composer Developer Guide](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/composer-dx.md)
- [Telemetry & OpenTelemetry](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/TELEMETRY.md)
- [Source Repository & Issue Tracker](https://github.com/peterblazejewicz/blazejewicz.a2ui)

## License

Apache License 2.0. See [LICENSE](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/LICENSE) and [NOTICE](https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/NOTICE).
