# Blazejewicz.A2Ui

[![CI](https://github.com/peterblazejewicz/blazejewicz.a2ui/actions/workflows/ci.yml/badge.svg)](https://github.com/peterblazejewicz/blazejewicz.a2ui/actions/workflows/ci.yml)
[![Live Showcase](https://img.shields.io/badge/demo-GitHub%20Pages-0f6cbd)](https://peterblazejewicz.github.io/blazejewicz.a2ui/)
[![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512bd4)](https://dotnet.microsoft.com/)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache--2.0-blue)](LICENSE)

`Blazejewicz.A2Ui` is a **.NET 10** (`net10.0` LTS) / C# 14 client SDK with native **ASP.NET Core Blazor** and **Avalonia `12.2.2`** renderers for the [A2UI (Agent-to-User Interface)](https://github.com/a2ui-project/a2ui) protocol (`v0.9`, `v0.9.1`, and `v1.0`). It lets AI agents stream declarative, interactive UIs into desktop and web apps with two-way data binding, client-side validation, and bidirectional RPC.

## Showcase

Try both trimmed WebAssembly renderers zero-install in the [Live Showcase](https://peterblazejewicz.github.io/blazejewicz.a2ui/) and [Interactive Playground](https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/), or open them directly in same-origin A2UI Composer: [Blazor (Fluent 2)](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Fblazor-composer%2F) · [Blazor (Composer)](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Fblazor-composer%2F%3Fpreset%3Dcomposer) · [Avalonia (Fluent 2)](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Favalonia-composer%2F) · [Avalonia (Composer)](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Favalonia-composer%2F%3Fpreset%3Dcomposer).

| Blazor — Fluent 2 (Light) | Avalonia — Fluent 2 (Light) |
|---|---|
| ![Blazor Fluent 2 Light forms showcase](site/images/blazor-fluent2-light-forms.png) | ![Avalonia Fluent 2 Light forms showcase](site/images/avalonia-fluent2-light-forms.png) |

| Blazor — Composer (Dark) | Avalonia — Composer (Dark) |
|---|---|
| ![Blazor Composer Dark forms showcase](site/images/blazor-composer-dark-forms.png) | ![Avalonia Composer Dark forms showcase](site/images/avalonia-composer-dark-forms.png) |

## Highlights

* **Multi-version protocol parity:** Supports `v0.9`, `v0.9.1`, and `v1.0` via `IVersionAdapter`, RFC 6901 `DataModel`, 18 Basic Catalog `v1` components, 14 default functions + `@index` (plus 12 opt-in helpers), bidirectional RPC, and 30/30 upstream core conformance suites.
* **Strict-CSP Blazor & theme-agnostic Avalonia 12:** Blazor emits zero `MarkupString` and zero inline styles under `style-src 'self'`; Avalonia ships zero `Avalonia.Themes.*` dependencies and works under `<Fluent2Theme />`, `<FluentTheme />`, or custom host themes.
* **Single-source DTCG `2025.10` theming:** Shared Fluent 2 light/dark semantic tokens and an opt-in A2UI Composer parity overlay keep both renderers aligned.
* **Extensible custom catalogs:** Add custom `@catalogId` components using strictly public, AOT-compatible APIs (no reflection or `InternalsVisibleTo`).
* **NativeAOT, browser-portable & observable:** All 8 libraries declare `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` with OpenTelemetry `ActivitySource`, `Meter`, and `[LoggerMessage]` instrumentation.
* **AG-UI streaming bridge:** Framework-agnostic `AgentEventBridge` over `AGUI.Abstractions` (`1.0.1`) parameterized by `IUiDispatcher`.

## Overview, Author & Credits

Agents send streaming JSON UI envelopes; `Blazejewicz.A2Ui.Core` validates identifiers (UAX 31), component trees, regexes, and media URLs, maintains reactive surface state, and renders native controls across Blazor and Avalonia.

Maintained by **Piotr Błażejewicz (Peter Blazejewicz)**. Implements the open [A2UI specification](https://github.com/a2ui-project/a2ui) and integrates with [A2UI Composer](https://github.com/a2ui-project/composer). See [`NOTICE`](NOTICE) for full attribution.

## Installation

Package **consumers** need only the **.NET 10 SDK** (`net10.0`). See [`docs/getting-started.md`](docs/getting-started.md) for local-feed packing and full onboarding.

| Goal | Single Package to Install | Transitive Note | Train / Version |
|---|---|---|---|
| Web UI (ASP.NET Core Blazor) | `Blazejewicz.A2Ui.Blazor` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.8.0`) |
| Desktop UI (Avalonia 12) | `Blazejewicz.A2Ui.Avalonia` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.8.0`) |
| AG-UI streaming bridge | `Blazejewicz.A2Ui.AgUi` | Includes `Blazejewicz.A2Ui.Core` & `Blazejewicz.AgUi.Protocol` | `lock-step:a2ui` (`0.8.0`) |
| A2UI Composer iframe bridge | `Blazejewicz.A2Ui.Composer.Blazor` or `Blazejewicz.A2Ui.Composer.Avalonia` | Includes `Blazejewicz.A2Ui.Composer` & renderer | Preview (`0.2.0-preview.1`) |

## Quick Start

### Blazor

Register services in `Program.cs` (add `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css` in your layout):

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

### Avalonia

Requires Avalonia `12.2.2`+, `Microsoft.Extensions.DependencyInjection`, `<Fluent2Theme />` or `<FluentTheme />` in `App.axaml`; replace `MyApp` with your namespace:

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

**Example output:** Both renderers display a styled surface containing the text `Hello A2UI!` with Fluent 2 typography and colors (`<div class="a2ui-surface" data-a2ui-surface-id="hello">` in Blazor, a `TextBlock` inside `A2UiSurface` in Avalonia).

## Documentation

* [`docs/getting-started.md`](docs/getting-started.md) — Complete onboarding tutorial (CSS, render modes, themes, events, local feed, AG-UI)
* [`docs/architecture.md`](docs/architecture.md) — Pipeline diagram, threading/lifecycle, 18 components, and 14+12 functions
* [`docs/theming.md`](docs/theming.md) — Fluent 2 semantic tokens, Composer parity overlay, and theme swapping
* [`docs/custom-catalogs.md`](docs/custom-catalogs.md) — Authoring custom `@catalogId` components
* [`docs/composer-dx.md`](docs/composer-dx.md) — Embedding and previewing inside A2UI Composer
* [`TELEMETRY.md`](TELEMETRY.md) — OpenTelemetry quickstart, spans, metrics, and `[LoggerMessage]` reference
* [`CHANGELOG.md`](CHANGELOG.md) — Release notes and breaking changes
* [`CONTRIBUTING.md`](CONTRIBUTING.md) — Contributor setup, `tools/` script index, verification, and screenshot recipe
* [`AGENTS.md`](AGENTS.md) — Engineering standards and repository guide for AI agents

## Feedback & Contributing

Report bugs or request features via [GitHub Issues](https://github.com/peterblazejewicz/blazejewicz.a2ui/issues), and read [`CONTRIBUTING.md`](CONTRIBUTING.md) for SDK prerequisites (source builds use `.NET 11.0.101` via `global.json`, outputting `net10.0`), verification gates, and PR expectations.

## License

Licensed under the Apache License 2.0. See [`LICENSE`](LICENSE) and [`NOTICE`](NOTICE).
