# Blazejewicz.A2Ui — .NET 10 SDK with Avalonia and Blazor renderers for A2UI

`Blazejewicz.A2Ui` is a `.NET 10` (`net10.0` LTS) / C# 14 client SDK with native **ASP.NET Core Blazor** and **Avalonia `12.2.2`** renderers implementing the [A2UI (Agent-to-User Interface)](https://github.com/google/A2UI) protocol (`v0.9`, `v0.9.1`, and `v1.0`).

> **SDK requirement:** Package **consumers** only need the **.NET 10 SDK** (`net10.0`). Building this **repository** from source uses the pinned **.NET 11.0.101 SDK** via `global.json` (still targeting `net10.0` exclusively).

## Which package do I install?

| Goal | Single Package to Install | Transitive Note | Train / Version |
|---|---|---|---|
| Web UI (ASP.NET Core Blazor) | `Blazejewicz.A2Ui.Blazor` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.7.0`) |
| Desktop UI (Avalonia 12) | `Blazejewicz.A2Ui.Avalonia` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.7.0`) |
| AG-UI streaming bridge | `Blazejewicz.A2Ui.AgUi` | Includes `Blazejewicz.A2Ui.Core` & `Blazejewicz.AgUi.Protocol` | `lock-step:a2ui` (`0.7.0`) |
| A2UI Composer iframe bridge | `Blazejewicz.A2Ui.Composer.Blazor` or `Blazejewicz.A2Ui.Composer.Avalonia` | Includes `Blazejewicz.A2Ui.Composer` & renderer | Preview (`0.2.0-preview.1`) |

See [`docs/getting-started.md`](docs/getting-started.md) for local-feed packing (`tools/pack.ps1 -Local` / `bash tools/pack.sh --local`) and next steps.

### 5-minute Hello World — Blazor

Register services in `Program.cs`:

```csharp
builder.Services.AddA2UiBlazor();
```

Render a `v1.0` surface in any Razor component:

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

### 5-minute Hello World — Avalonia

Configure services and process `v1.0` messages:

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

### 30-second repository map

* `src/` — 8 AOT-compatible `net10.0` libraries (`lock-step:a2ui` train + preview `A2Ui.Composer*` bridge packages).
* `samples/` — Symmetric Blazor & Avalonia Galleries (`A2Ui.Gallery.Shared`), `A2Ui.Avalonia.Shell`, split `A2Ui.CustomCatalog.Sample*`, and standalone WASM Composer hosts (`A2Ui.Wasm.slnx`).
* `tests/` — Tier 0/1 unit & contract tests (`A2Ui.Renderer.ContractTests`), isolated Avalonia Skia visual tests (`A2Ui.Avalonia.VisualTests`), Tier 2 Playwright + AxeCore (`A2Ui.Blazor.E2E.Tests`), and Tier 3 WASM / Pages E2E (`A2Ui.Wasm.E2E.Tests`).
* `tools/` — Verification (`verify.ps1` / `verify.sh`), packing (`pack.ps1` / `pack.sh`), DTCG token generator (`A2Ui.TokenGen`), pure `.NET` PNG visual diff (`A2Ui.VisualDiff`, `visual-diff.ps1` / `visual-diff.sh`), local real Composer proxy (`composer-dev.mjs`), and GitHub Pages assembler (`assemble-pages.ps1` / `assemble-pages.sh`).
* `docs/` — [`getting-started.md`](docs/getting-started.md), [`theming.md`](docs/theming.md), [`composer-dx.md`](docs/composer-dx.md), and [`custom-catalogs.md`](docs/custom-catalogs.md).
* `specification/`, `catalogs/basic/v1/`, `conformance/` — Read-only upstream A2UI reference schemas and conformance suites.

## Overview

A2UI is a declarative protocol that allows autonomous agents and large language models to send streaming, updatable user interfaces across process and network boundaries. `Blazejewicz.A2Ui` provides state management, data binding, protocol version normalization, validation, remote procedure call execution, AG-UI streaming integration, and desktop/web UI controls for .NET applications.

## Capabilities

* Multi-version A2UI protocol support (`v1.0`, `v0.9.1`, `v0.9`) via `IVersionAdapter`, `SurfaceManager`, RFC 6901 JSON Pointer `DataModel` (with reactive `Subscribe` and forbidden-segment protection), `DynamicValue` bindings (`@path`, `@call`, `@index`, `ObjectValue`), strict Basic Catalog `v1` default (18 components, 14 functions + `@index`, with 12 opt-in extended helpers via `RegisterExtendedHelpers()`), bidirectional `RpcHandler`, UAX 31 / composition validation, and 30/30 upstream core conformance suites guarded by `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners`.
* Extensible custom `@catalogId` authoring using strictly public, AOT-compatible APIs (`GenericComponent.TryGet*`, `DynamicValue.BindingPath`, additive `RegisterCatalog` merging, `A2UiBlazorCatalogBuilderExtensions`, and Avalonia `IRenderContext.DispatchAction`), demonstrated by `samples/A2Ui.CustomCatalog.Sample/` and documented in [`docs/custom-catalogs.md`](docs/custom-catalogs.md).
* Shared renderer-agnostic engine (`Blazejewicz.A2Ui.Core.Rendering`) providing `IUiDispatcher`, `IUrlLauncher`, `CatalogRegistry<TEntry>`, `SurfaceEvaluationSession`, `SurfaceRpcCache`, `CheckEvaluator`, `ActionDispatcher`, `AccessibilityProjection`, `MediaUrlPolicy`, `IconResolver`, and `InputValueCodec`.
* Native Avalonia `12.2.2` renderer (`Blazejewicz.A2Ui.Avalonia`, `<IsAotCompatible>true</IsAotCompatible>`, `<SupportedPlatform Include="browser" />`) with 18 Basic Catalog controls (`CatalogRegistry`, `Controls/A2UiSurface.cs`, `AvaloniaUiDispatcher`), compiled `A2UiDefaultStyles`, platform-safe `IA2UiImageLoader` (`HttpA2UiImageLoader`), built-in 59 Basic Catalog `v1` SVG icons (`IconResolver`), `AvaloniaUrlLauncher`, render-time version scoping, media URL security filtering, `AutomationId` node markers, and in-place control updates.
* ASP.NET Core Blazor renderer (`Blazejewicz.A2Ui.Blazor`, `Microsoft.NET.Sdk.Razor`, `<IsAotCompatible>true</IsAotCompatible>`) with 18 Basic Catalog `v1` controls, pure-C# `MarkdownSubsetRenderer` (zero `MarkupString`), CSP-safe ES module (`wwwroot/js/a2ui-interop.js` for `<dialog>`, `openUrl`, and CSSOM `data-a2ui-weight`), opt-in `@layer a2ui.base, a2ui.composer;` stylesheet, and scoped `AddA2UiBlazor()` DI.
* DTCG `2025.10` Fluent 2 semantic design tokens with shared Blazor and Avalonia light/dark themes, nested `Card` hierarchy, opt-in A2UI Composer parity theme, and theme-replacement support (see [`docs/theming.md`](docs/theming.md)).
* Streaming AG-UI integration split across `Blazejewicz.AgUi.Protocol` (`SseEventParser` and `ToolCallArgsAccumulator` over `AGUI.Abstractions` `1.0.1`) and `Blazejewicz.A2Ui.AgUi` (framework-agnostic `AgentEventBridge` parameterized by `IUiDispatcher`, `AddA2UiAgUi`).
* Sample applications covering desktop and web hosts: connected A2A desktop client (`A2Ui.Avalonia.Shell`, `A2A.V0_3` `1.0.0-preview4`), offline desktop gallery (`A2Ui.Avalonia.Gallery`), Blazor Web App gallery (`A2Ui.Blazor.Gallery` + `A2Ui.Blazor.Gallery.Client`, `/server`, `/wasm`, `/auto`) over 79 `v0.9`, `v0.9.1`, and `v1.0` examples with strict CSP headers, and standalone static WebAssembly Composer hosts (`A2Ui.Blazor.Composer.Host` and `A2Ui.Avalonia.Composer.Host` in `A2Ui.Wasm.slnx`).
* Structured `[LoggerMessage]` logging and `ActivitySource` distributed tracing across all layers (see [`TELEMETRY.md`](TELEMETRY.md)).

## Architecture and rendering pipeline

```mermaid
flowchart TD
    subgraph Transport["Agent Transport Layer"]
        SSE["AG-UI SSE Stream<br/>(Blazejewicz.AgUi.Protocol)"]
        A2A["A2A JSON-RPC 2.0<br/>(A2AAgentClient)"]
    end

    subgraph Bridge["Event Bridge (Blazejewicz.A2Ui.AgUi)"]
        EB["AgentEventBridge<br/>(Async Channel + IUiDispatcher)"]
    end

    subgraph Core["Protocol & Rendering Engine (Blazejewicz.A2Ui.Core)"]
        Adapter["IVersionAdapter<br/>(V09VersionAdapter / V10VersionAdapter)"]
        SM["SurfaceManager<br/>(Surface + CompositionValidator)"]
        DM["DataModel<br/>(RFC 6901 JSON Pointers)"]
        Functions["FunctionRegistry (13 + formatString)<br/>+ ExpressionParser + 12 opt-in helpers"]
        RPC["RpcHandler<br/>(Bidirectional Function Execution)"]
        Shared["Core.Rendering<br/>(CatalogRegistry, EvaluationSession, Policies)"]
    end

    subgraph Renderers["UI Renderers"]
        Avalonia["Blazejewicz.A2Ui.Avalonia<br/>(18 Controls + A2UiRenderer + A2UiSurface)"]
        Blazor["Blazejewicz.A2Ui.Blazor<br/>(18 Controls + A2UiSurface + a2ui-interop.js)"]
    end

    SSE --> EB
    EB --> Adapter
    A2A --> Adapter
    Adapter --> SM
    SM --> DM
    SM --> RPC
    SM --> Shared
    Shared --> Functions
    Shared --> Avalonia
    Shared --> Blazor
    Avalonia -- "InputHelper write-back" --> DM
    Blazor -- "InputValueCodec write-back" --> DM
    Avalonia -- "UserActionFired" --> RPC
    Blazor -- "ActionDispatcher" --> RPC
```

### Threading, lifecycle, and validation guarantees

* **Threading and UI dispatch:** `AgentEventBridge` (`Blazejewicz.A2Ui.AgUi`) reads streaming events on a background channel loop and marshals surface mutations through `IUiDispatcher` (`AvaloniaUiDispatcher` on Avalonia, `BlazorUiDispatcher` on Blazor), isolating subscriber exceptions. `SurfaceManager` synchronizes state mutations under `System.Threading.Lock` and raises lifecycle events (`SurfaceCreated`, `ComponentsUpdated`, `DataModelUpdated`, `SurfaceDeleted`) outside the lock to prevent deadlocks.
* **In-place control updates:** `A2UiRenderer` (Avalonia) caches rendered controls by component ID and invokes `ICatalogEntry.Update()` (preserving focus on active input controls and resetting omitted properties) before falling back to `Create()`. On Blazor, `SurfaceStateTracker` coalesces burst surface mutations onto a single render pass on the owning `SynchronizationContext`.
* **Data binding and template expansion:** `DataModel` evaluates RFC 6901 JSON Pointers (`~0`/`~1` unescaping and `v1.0` `null` deletion) and version-scoped `DynamicValue` expressions (`@path`, `@call`, `@index`, `ObjectValue`), expanding `List` `children.template` items with per-index scoped contexts.
* **Security and validation:** Enforces Unicode Standard Annex 31 (UAX 31) identifier syntax (`Uax31Validator`), component hierarchy rules and cycle detection (`CompositionValidator`), linear-time portable regular expression safety (`RegexSubset`), shared media URL scheme allowlisting (`MediaUrlPolicy` + Avalonia `MediaSecurityHelper`), and strict CSP compliance in Blazor (zero `MarkupString`, zero inline `style="..."` or scripts).

## Catalog and built-in functions

### Basic Catalog `v1` controls (18 components in Avalonia & Blazor)

| Category | Components |
|----------|------------|
| Display | `Text`, `Image`, `Icon`, `Video`, `AudioPlayer`, `Divider` |
| Layout | `Row`, `Column`, `List`, `Card`, `Tabs`, `Modal` |
| Interactive | `Button`, `TextField`, `CheckBox`, `ChoicePicker`, `DateTimeInput`, `Slider` |

### Built-in functions (`FunctionRegistry` & `ExpressionParser` in `Blazejewicz.A2Ui.Core`)

By default, `FunctionRegistry.CreateDefault()` registers the **13** Basic Catalog `v1` functions and `ExpressionParser` evaluates `formatString` / `${...}` interpolation (**14** Basic Catalog `v1` functions total, plus the `@index` scoped variable for `List` template expansion):

| Category | Functions |
|----------|-----------|
| Formatting | `formatNumber`, `formatCurrency`, `formatDate`, `formatString`, `pluralize` |
| Logical | `and`, `or`, `not` |
| Validation | `required`, `email`, `regex`, `length`, `numeric` |
| Action | `openUrl` |

Applications can opt into **12** additional non-Basic helper functions via `FunctionRegistryBuilder.RegisterExtendedHelpers()` (`FunctionRegistryExtensions.cs`):

| Category | Opt-in Functions |
|----------|------------------|
| Formatting | `capitalize` |
| Arithmetic | `add`, `subtract`, `multiply`, `divide` |
| Comparison | `equals`, `not_equals`, `greater_than`, `less_than` |
| String | `contains`, `starts_with`, `ends_with` |

## Solution structure

The main solution (`A2Ui.slnx`) and isolated WASM host/E2E solution (`A2Ui.Wasm.slnx`) are the authoritative live project inventories and counts (all library and main-solution projects target `net10.0` LTS, built with the `.NET 11.0.101` SDK). `A2Ui.Wasm.slnx` isolates the standalone WASM Composer hosts (`A2Ui.Blazor.Composer.Host`, `A2Ui.Avalonia.Composer.Host`) and multi-origin Playwright E2E suite (`A2Ui.Wasm.E2E.Tests`) so `A2Ui.slnx` does not require `wasm-tools-net10`.

| Project / Package ID | Group | Path | Notes |
|----------------------|-------|------|-------|
| `Blazejewicz.AgUi.Protocol` | `src/` | `src/AgUi.Protocol/` | AG-UI SSE parser & tool-call delta accumulator over `AGUI.Abstractions` (`<IsAotCompatible>true</IsAotCompatible>`) |
| `Blazejewicz.A2Ui.Core` | `src/` | `src/A2Ui.Core/` | Core protocol DTOs, version adapters, `SurfaceManager`, `DataModel`, functions, validation, RPC, and `Core.Rendering` (`<IsAotCompatible>true</IsAotCompatible>`) |
| `Blazejewicz.A2Ui.AgUi` | `src/` | `src/A2Ui.AgUi/` | Framework-agnostic `AgentEventBridge` over `IUiDispatcher` (`<IsAotCompatible>true</IsAotCompatible>`) |
| `Blazejewicz.A2Ui.Avalonia` | `src/` | `src/A2Ui.Avalonia/` | Native Avalonia `12.2.2` renderer with 18 Basic Catalog controls (`<IsAotCompatible>true</IsAotCompatible>`, `<SupportedPlatform Include="browser" />`, no `AgUi.Protocol` dependency) |
| `Blazejewicz.A2Ui.Blazor` | `src/` | `src/A2Ui.Blazor/` | Blazor Razor Class Library (`Microsoft.NET.Sdk.Razor`) with 18 Basic Catalog `v1` controls, CSP-safe interop (`<IsAotCompatible>true</IsAotCompatible>`, no `AgUi.Protocol` dependency) |
| `Blazejewicz.A2Ui.Composer` | `src/` | `src/A2Ui.Composer/` | Preview (`0.2.0-preview.1`, outside `lock-step:a2ui`) A2UI Composer iframe bridge contract, session, `BasicCatalogComposerData`, theme preset parser, and origin-checked JS module |
| `Blazejewicz.A2Ui.Composer.Blazor` | `src/` | `src/A2Ui.Composer.Blazor/` | Preview (`0.2.0-preview.1`) Blazor `IJSRuntime` transport and `<A2UiComposerHost>` component with `HIGHLIGHT_COMPONENT` support |
| `Blazejewicz.A2Ui.Composer.Avalonia` | `src/` | `src/A2Ui.Composer.Avalonia/` | Preview (`0.2.0-preview.1`) Avalonia WASM `[JSImport]` transport and `A2UiComposerHost` view with `AdornerLayer` highlighting |
| `A2Ui.Core.Tests` | `tests/` | `tests/A2Ui.Core.Tests/` | Unit and telemetry scenario tests for core protocol, adapters, data model, and RPC |
| `AgUi.Protocol.Tests` | `tests/` | `tests/AgUi.Protocol.Tests/` | Unit tests for AG-UI event parsing and accumulator logic |
| `A2Ui.AgUi.Tests` | `tests/` | `tests/A2Ui.AgUi.Tests/` | Unit, lifecycle, and telemetry tests for `AgentEventBridge` using a deterministic fake `IUiDispatcher` |
| `A2Ui.Avalonia.Tests` | `tests/` | `tests/A2Ui.Avalonia.Tests/` | Headless Avalonia UI tests, telemetry scenarios, and specification suites |
| `A2Ui.Avalonia.VisualTests` | `tests/` | `tests/A2Ui.Avalonia.VisualTests/` | Isolated real-Skia Avalonia visual tests, Theme Showcase capture hooks, and `A2Ui.VisualDiff` tests (`[Trait("Category", "Visual")]`) |
| `A2Ui.Blazor.Tests` | `tests/` | `tests/A2Ui.Blazor.Tests/` | bUnit component, security, DI, reactivity, telemetry, and shared contract tests |
| `A2Ui.Composer.Tests` | `tests/` | `tests/A2Ui.Composer.Tests/` | Unit, bUnit, and headless Avalonia tests for the Composer bridge packages |
| `A2Ui.Blazor.E2E.Tests` | `tests/` | `tests/A2Ui.Blazor.E2E.Tests/` | Tier 2 real-browser Playwright + AxeCore E2E tests (`[Trait("Category", "E2E")]`) |
| `A2Ui.Wasm.E2E.Tests` | `tests/` | `tests/A2Ui.Wasm.E2E.Tests/` | Multi-origin Playwright E2E suite in `A2Ui.Wasm.slnx` for trimmed standalone WASM Composer hosts |
| `A2Ui.Renderer.ContractTests` | `tests/` | `tests/A2Ui.Renderer.ContractTests/` | Shared non-test library (`IsTestProject=false`) containing cross-renderer contract and upstream E2E scenarios |
| `A2Ui.TestHelpers` | `tests/` | `tests/A2Ui.TestHelpers/` | Shared non-test library (`IsTestProject=false`) providing `TestLoggerProvider` and `TestActivityListener` |
| `A2Ui.Gallery.Shared` | `samples/` | `samples/A2Ui.Gallery.Shared/` | Non-packable shared 79-example corpus loader, `#payload=` codec, in-process telemetry collector, Kitchen Sink, and host quickstart snippets |
| `A2Ui.Avalonia.Gallery` | `samples/` | `samples/A2Ui.Avalonia.Gallery/` | Offline desktop gallery with 79 specification examples across `v0.9`, `v0.9.1`, and `v1.0` |
| `A2Ui.Avalonia.Shell` | `samples/` | `samples/A2Ui.Avalonia.Shell/` | Connected desktop client communicating with A2A agents over JSON-RPC using `A2A.V0_3` |
| `A2Ui.Blazor.Gallery` | `samples/` | `samples/A2Ui.Blazor.Gallery/` | Blazor Web App gallery host (`/server`, `/wasm`, `/auto`, `/wasm-stream`) with strict CSP headers |
| `A2Ui.Blazor.Gallery.Client` | `samples/` | `samples/A2Ui.Blazor.Gallery.Client/` | Blazor WebAssembly client project for `A2Ui.Blazor.Gallery` |
| `A2Ui.CustomCatalog.Sample` | `samples/` | `samples/A2Ui.CustomCatalog.Sample/` | Non-packable (`<IsPackable>false</IsPackable>`), zero-`InternalsVisibleTo` renderer-agnostic custom `@catalogId` constants and data models (`MetricCard`, `RatingBar`) |
| `A2Ui.CustomCatalog.Sample.Avalonia` | `samples/` | `samples/A2Ui.CustomCatalog.Sample.Avalonia/` | Avalonia custom catalog registration and controls (`MetricCard`, `RatingBar`) |
| `A2Ui.CustomCatalog.Sample.Blazor` | `samples/` | `samples/A2Ui.CustomCatalog.Sample.Blazor/` | Blazor custom catalog registration and components (`MetricCard`, `RatingBar`) |
| `A2Ui.Blazor.Composer.Host` | `samples/` | `samples/A2Ui.Blazor.Composer.Host/` | Standalone static Blazor WASM host for A2UI Composer (`A2Ui.Wasm.slnx`) |
| `A2Ui.Avalonia.Composer.Host` | `samples/` | `samples/A2Ui.Avalonia.Composer.Host/` | Standalone static Avalonia WASM host (`net10.0-browser`, `A2Ui.Wasm.slnx`) |

## WASM hosting and A2UI Composer

The standalone static hosts under `samples/A2Ui.Blazor.Composer.Host/` and `samples/A2Ui.Avalonia.Composer.Host/` demonstrate embedding both renderers inside [A2UI Composer](https://github.com/a2ui-project/composer) using the preview `Blazejewicz.A2Ui.Composer*` packages (`0.2.0-preview.1`, outside `lock-step:a2ui`, tested against commit `00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`). See [`docs/composer-dx.md`](docs/composer-dx.md) for optional `.nvmrc` setup, `?preset=fluent2|composer`, Chrome 142+ Local Network Access prompts, and Layer 4 verification.

* **Recommended WASM publish settings:** `<PublishTrimmed>true</PublishTrimmed>`, `<TrimMode>full</TrimMode>`, `<InvariantGlobalization>true</InvariantGlobalization>`, `<InvariantTimezone>true</InvariantTimezone>`, and `<RunAOTCompilation>false</RunAOTCompilation>`. Building `A2Ui.Avalonia.Composer.Host` (`net10.0-browser`) requires `dotnet workload install wasm-tools-net10`.
* **Static hosting & CSP:** Serve from any subpath with `<base href="./" />`, precompressed Brotli `.br` sidecars, `application/wasm` MIME type, and HTTP headers allowing `script-src 'self' 'wasm-unsafe-eval'`, `style-src 'self'`, and `frame-ancestors 'self' https://a2ui-project.github.io`.
* **Accessibility on WebAssembly:** Avalonia WebAssembly renders onto an HTML `<canvas>` and currently provides only **partial** ARIA accessibility support (desktop Avalonia on Windows UIA, macOS NSAccessibility, and Linux AT-SPI2 is unaffected). For accessible web deployments, prefer **`Blazejewicz.A2Ui.Blazor`**, which renders semantic HTML with WCAG 2.2 AA verification.

### Live GitHub Pages showcase

Try both trimmed WebAssembly Composer hosts in one click with zero cloning, zero local SDK setup, and zero Chrome Local Network Access prompts:

* **Landing page:** [`https://peterblazejewicz.github.io/blazejewicz.a2ui/`](https://peterblazejewicz.github.io/blazejewicz.a2ui/)
* **Interactive Playground:** [`https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/`](https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/)
* **Blazor WASM — Fluent 2 (default):** [Open in A2UI Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Fblazor-composer%2F)
* **Blazor WASM — Composer parity:** [Open in A2UI Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Fblazor-composer%2F%3Fpreset%3Dcomposer)
* **Avalonia WASM — Fluent 2 (default):** [Open in A2UI Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Favalonia-composer%2F)
* **Avalonia WASM — Composer parity:** [Open in A2UI Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Favalonia-composer%2F%3Fpreset%3Dcomposer)
* **Basic Catalog v1 schema:** [`catalogs/basic/v1/catalog.json`](https://peterblazejewicz.github.io/blazejewicz.a2ui/catalogs/basic/v1/catalog.json)

## Build, test, pack, and run

```bash
# Verify formatting and build all projects in A2Ui.slnx
dotnet format A2Ui.slnx --verify-no-changes
dotnet build A2Ui.slnx --configuration Release

# Tier 0 + Tier 1 tests (browser-free, excludes Category=E2E and Category=Visual)
dotnet test A2Ui.slnx --configuration Release --no-build -- --filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8

# Tier 2 Avalonia Skia visual tests
dotnet test tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj --configuration Release --no-build -- --filter-trait Category=Visual

# Cached same-OS before/after visual diff (pure .NET SkiaSharp, self-contained HTML report)
pwsh tools/visual-diff.ps1 -Base HEAD -Renderer all -FailOnDiff
bash tools/visual-diff.sh --base HEAD --renderer all --fail-on-diff

# Tier 2 tests (real-browser Playwright E2E; install Chromium once)
pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
dotnet test tests/A2Ui.Blazor.E2E.Tests/A2Ui.Blazor.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E

# Standalone WASM Composer hosts and multi-origin Playwright E2E (A2Ui.Wasm.slnx)
# Requires `dotnet workload install wasm-tools-net10` for A2Ui.Avalonia.Composer.Host
dotnet format A2Ui.Wasm.slnx --verify-no-changes
dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release
dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release
dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E

# Lockstep NuGet packaging (all 5 src/ packages in lock-step:a2ui)
pwsh tools/pack.ps1
pwsh tools/pack.ps1 -Local
bash tools/pack.sh
bash tools/pack.sh --local

# Sample applications
dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj --configuration Release
dotnet run --project samples/A2Ui.Avalonia.Shell/A2Ui.Avalonia.Shell.csproj --configuration Release
dotnet run --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj --configuration Release
```

## Documentation

* [`AGENTS.md`](AGENTS.md)
* [`CHANGELOG.md`](CHANGELOG.md)
* [`TELEMETRY.md`](TELEMETRY.md)
* [`docs/getting-started.md`](docs/getting-started.md)
* [`docs/theming.md`](docs/theming.md)
* [`docs/composer-dx.md`](docs/composer-dx.md)
* [`docs/custom-catalogs.md`](docs/custom-catalogs.md)
* [`samples/A2Ui.Avalonia.Gallery/README.md`](samples/A2Ui.Avalonia.Gallery/README.md)
* [`samples/A2Ui.Avalonia.Shell/README.md`](samples/A2Ui.Avalonia.Shell/README.md)
* [`samples/A2Ui.Blazor.Gallery/README.md`](samples/A2Ui.Blazor.Gallery/README.md)
* [`specification/v0_9_1/docs/a2ui_protocol.md`](specification/v0_9_1/docs/a2ui_protocol.md) and [`specification/v1_0/docs/a2ui_protocol.md`](specification/v1_0/docs/a2ui_protocol.md)

## License

This project is licensed under the Apache 2.0 License. See [`LICENSE`](LICENSE) for details.
