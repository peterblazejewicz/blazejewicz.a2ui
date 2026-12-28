# Getting Started with Blazejewicz.A2Ui

Build declarative, streaming [A2UI](https://github.com/google/A2UI) (`v0.9`, `v0.9.1`, and `v1.0`) interfaces in **.NET 10** (`net10.0` LTS) with native **ASP.NET Core Blazor** or **Avalonia 12** renderers.

> **SDK requirement:** Package **consumers** only need the **.NET 10 SDK** (`net10.0`). Building this **repository** from source uses the pinned **.NET 11.0.101 SDK** via `global.json` (still outputting `net10.0` exclusively).

## Which package do I install?

| Goal | Single Package to Install | Transitive Note | Train / Version |
|---|---|---|---|
| Web UI (ASP.NET Core Blazor) | `Blazejewicz.A2Ui.Blazor` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.7.0`) |
| Desktop UI (Avalonia 12) | `Blazejewicz.A2Ui.Avalonia` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.7.0`) |
| AG-UI streaming bridge | `Blazejewicz.A2Ui.AgUi` | Includes `Blazejewicz.A2Ui.Core` & `Blazejewicz.AgUi.Protocol` | `lock-step:a2ui` (`0.7.0`) |
| A2UI Composer iframe bridge | `Blazejewicz.A2Ui.Composer.Blazor` or `Blazejewicz.A2Ui.Composer.Avalonia` | Includes `Blazejewicz.A2Ui.Composer` & renderer | Preview (`0.2.0-preview.1`) |

Until public NuGet.org publishing starts, pack a local feed directly from the repository:

```bash
# Windows (PowerShell 5.1+)
powershell -NoProfile -File tools/pack.ps1 -Local

# macOS / Linux (Bash)
bash tools/pack.sh --local
```

Both scripts print copy-paste `dotnet add package` commands pointing at `artifacts/local-feed` with the exact local version stamp.

## Blazor Hello World

Register `AddA2UiBlazor()` in `Program.cs`:

```csharp
builder.Services.AddA2UiBlazor();
```

Render a `v1.0` A2UI surface inside any Razor component:

```razor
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
```

## Avalonia Hello World

Configure services and process `v1.0` A2UI messages:

```csharp
using Blazejewicz.A2Ui.Avalonia;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection;

var hostServices = new ServiceCollection().AddA2UiAvalonia().BuildServiceProvider();
var surfaces = hostServices.GetRequiredService<SurfaceManager>();
surfaces.Process("""{"version":"1.0","createSurface":{"surfaceId":"hello","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""");
surfaces.Process("""{"version":"1.0","updateComponents":{"surfaceId":"hello","components":[{"id":"root","component":"Text","text":"Hello A2UI!"}]}}""");
var surface = surfaces.GetSurface("hello");
```

Host the surface in AXAML:

```xml
<a2ui:A2UiSurface xmlns:a2ui="using:Blazejewicz.A2Ui.Avalonia.Controls"
                  a2ui:A2UiSurface.HostServices="{Binding HostServices}"
                  Surface="{Binding Surface}" />
```

## 30-second repository map

* `src/` — 8 AOT-compatible `net10.0` libraries (`lock-step:a2ui` train + preview `A2Ui.Composer*` bridge packages).
* `samples/` — Symmetric Blazor & Avalonia Galleries (`A2Ui.Gallery.Shared`), `A2Ui.Avalonia.Shell`, split `A2Ui.CustomCatalog.Sample*`, and standalone WASM Composer hosts (`A2Ui.Wasm.slnx`).
* `tests/` — Tier 0/1 unit & contract tests (`A2Ui.Renderer.ContractTests`), isolated Avalonia Skia visual tests (`A2Ui.Avalonia.VisualTests`), Tier 2 Playwright + AxeCore (`A2Ui.Blazor.E2E.Tests`), and Tier 3 WASM / Pages E2E (`A2Ui.Wasm.E2E.Tests`).
* `tools/` — Cross-platform verification (`verify.ps1` / `verify.sh`), packing (`pack.ps1` / `pack.sh`), DTCG token generator (`A2Ui.TokenGen`), pure `.NET` PNG visual diff (`A2Ui.VisualDiff`, `visual-diff.ps1` / `visual-diff.sh`), local real Composer proxy (`composer-dev.mjs`), and GitHub Pages assembler (`assemble-pages.ps1` / `assemble-pages.sh`).
* `docs/` — [`theming.md`](theming.md), [`composer-dx.md`](composer-dx.md), and [`custom-catalogs.md`](custom-catalogs.md).
* `specification/`, `catalogs/basic/v1/`, `conformance/` — Read-only upstream A2UI reference schemas and conformance suites.

## Next steps

* Try the live [Blazor Playground](https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/) and same-origin [A2UI Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/).
* Author custom `@catalogId` components using [`docs/custom-catalogs.md`](custom-catalogs.md).
* Customize Fluent 2 tokens or the Composer parity preset using [`docs/theming.md`](theming.md).
* Run real A2UI Composer locally in one command with `node tools/composer-dev.mjs` (see [`docs/composer-dx.md`](composer-dx.md)).
