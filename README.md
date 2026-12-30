# Blazejewicz.A2Ui

[![CI](https://github.com/peterblazejewicz/blazejewicz.a2ui/actions/workflows/ci.yml/badge.svg)](https://github.com/peterblazejewicz/blazejewicz.a2ui/actions/workflows/ci.yml)
[![Live Showcase](https://img.shields.io/badge/demo-GitHub%20Pages-0f6cbd)](https://peterblazejewicz.github.io/blazejewicz.a2ui/)
[![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512bd4)](https://dotnet.microsoft.com/)
[![License: Apache-2.0](https://img.shields.io/badge/license-Apache--2.0-blue)](LICENSE)

[A2UI (Agent-to-User Interface)](https://github.com/a2ui-project/a2ui) is an open protocol where AI agents send user interfaces as declarative JSON data rather than executable code. `Blazejewicz.A2Ui` is an **independent .NET implementation** for **.NET 10** (`net10.0` LTS) / C# 14 with native **Blazor** (Web & Hybrid) and **Avalonia `12.2.2`** (Desktop & WebAssembly) renderers supporting `v0.9`, `v0.9.1`, and `v1.0`.

> **Status:** Pre-1.0 (`0.x`, breaking changes possible on minor versions) and **not yet published on nuget.org**. Follow [`docs/getting-started.md`](docs/getting-started.md) to pack and consume a local feed.

## Live Demos

- [Interactive Playground](https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/) — browse all 79 golden examples, edit live JSON, and share `#payload=` links in the browser.
- [A2UI Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/) — the upstream A2UI web workbench for previewing, inspecting, and comparing agent-generated UI payloads with both WebAssembly renderers.

| Blazor — Fluent 2 (Light) | Avalonia — Fluent 2 (Light) |
|---|---|
| ![Blazor Fluent 2 Light forms showcase](site/images/blazor-fluent2-light-forms.png) | ![Avalonia Fluent 2 Light forms showcase](site/images/avalonia-fluent2-light-forms.png) |

*The same A2UI JSON payload rendered natively by Blazor and Avalonia using shared Fluent 2 semantic tokens.*

## Why Blazejewicz.A2Ui

One protocol core powers two native .NET renderers with a matching look across desktop and web, so your agent outputs stay consistent without shipping separate front-end stacks.

* **Consistent multi-version protocol support:** `v0.9`, `v0.9.1`, and `v1.0` via `IVersionAdapter`, 18 Basic Catalog `v1` components, 14 default functions + `@index` (12 opt-in helpers), bidirectional RPC, and 30/30 upstream core conformance suites.
* **Safe by default on web and desktop:** Strict-CSP Blazor (zero `MarkupString`, zero inline styles under `style-src 'self'`), UAX 31 and cycle validation, regex/URL safety, and theme-agnostic Avalonia 12 (zero `Avalonia.Themes.*` dependencies).
* **Matching look with custom escape hatches:** Shared DTCG `2025.10` Fluent 2 light/dark tokens, an opt-in Composer parity overlay, and public AOT-compatible custom `@catalogId` catalogs.
* **Ready for streaming and production:** NativeAOT and browser-portable across all 8 libraries, `AgentEventBridge` over `AGUI.Abstractions` (`1.0.1`), and built-in OpenTelemetry `ActivitySource`, `Meter`, and `[LoggerMessage]` telemetry.

## Installation

Packages are **not yet published on nuget.org**; install from a local feed per [`docs/getting-started.md`](docs/getting-started.md). Consumers need only the **.NET 10 SDK** (`net10.0`).

| Goal | Single Package to Install | Transitive Note | Version |
|---|---|---|---|
| Web & Blazor Hybrid UI (Server, WASM, Auto, SSR, [MAUI/WPF/WinForms](docs/getting-started.md#24-blazor-hybrid-maui-wpf-winforms)) | `Blazejewicz.A2Ui.Blazor` | Includes `Blazejewicz.A2Ui.Core` | `0.8.0` |
| Desktop & WebAssembly UI (Avalonia 12) | `Blazejewicz.A2Ui.Avalonia` | Includes `Blazejewicz.A2Ui.Core` | `0.8.0` |
| AG-UI streaming bridge | `Blazejewicz.A2Ui.AgUi` | Includes `Blazejewicz.A2Ui.Core` & `Blazejewicz.AgUi.Protocol` | `0.8.0` |
| A2UI Composer iframe bridge | `Blazejewicz.A2Ui.Composer.Blazor` or `Blazejewicz.A2Ui.Composer.Avalonia` | Includes `Blazejewicz.A2Ui.Composer` & renderer | `0.2.0-preview.1` |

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

Both renderers display a styled surface showing `Hello A2UI!` with Fluent 2 typography and colors.

### Core Terms

* **Surface** — a named UI region managed by `SurfaceManager` that holds one component tree and its state.
* **Catalog** — a versioned schema (such as Basic Catalog `v1` or a custom `@catalogId`) defining the allowed component types.
* **Data model** — the reactive JSON state backing a surface, addressed with RFC 6901 pointers like `/email`.

## Documentation

**Use**
* [`docs/getting-started.md`](docs/getting-started.md) — local-feed setup, Blazor Hybrid, events, dark-mode opt-out, and AG-UI streaming
* [`docs/architecture.md`](docs/architecture.md) — round-trip flow, threading, 18 components, and 14+12 functions
* [`TELEMETRY.md`](TELEMETRY.md) — OpenTelemetry quickstart, spans, metrics, and `[LoggerMessage]` reference
* [`CHANGELOG.md`](CHANGELOG.md) — release notes and breaking changes

**Extend**
* [`docs/theming.md`](docs/theming.md) — Fluent 2 tokens, dark mode, Composer overlay, and custom themes
* [`docs/custom-catalogs.md`](docs/custom-catalogs.md) — authoring custom `@catalogId` components
* [`docs/composer-dx.md`](docs/composer-dx.md) — embedding and previewing inside A2UI Composer

**Contribute**
* [`CONTRIBUTING.md`](CONTRIBUTING.md) — setup, first change, verification, and PR expectations (visual QA in [`docs/visual-qa.md`](docs/visual-qa.md))

## Feedback, Credits & License

Report bugs or request features via [GitHub Issues](https://github.com/peterblazejewicz/blazejewicz.a2ui/issues). Maintained by **Piotr Błażejewicz (Peter Blazejewicz)**; builds on the open [A2UI specification](https://github.com/a2ui-project/a2ui) and [A2UI Composer](https://github.com/a2ui-project/composer) (see [`NOTICE`](NOTICE)). Licensed under the Apache License 2.0 ([`LICENSE`](LICENSE)).
