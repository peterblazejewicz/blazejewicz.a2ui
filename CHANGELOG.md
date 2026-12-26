# Changelog

All notable changes to `Blazejewicz.A2Ui` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). While in pre-`1.0` (`0.x`), minor version bumps may contain intentional breaking API changes.

## [0.3.0] - 2026-12-26

### Added
- **`Blazejewicz.A2Ui.Blazor` (new package):** ASP.NET Core Blazor Razor Class Library (`InteractiveServer`, `InteractiveWebAssembly`, `InteractiveAuto`, and Static SSR) implementing all 18 Basic Catalog `v1` controls, native Blazor `@bind:get`/`@bind:set`/`@bind:event="oninput"` on `TextField`, WAI-ARIA APG roving focus on `Tabs`, scoped `AddA2UiBlazor()` DI, opt-in `@layer a2ui` stylesheet, and strict CSP compliance (zero `MarkupString`, zero inline `style="..."`, standalone ES module `wwwroot/js/a2ui-interop.js` for `<dialog>`, `openUrl`, and CSSOM `data-a2ui-weight`).
- **`Blazejewicz.A2Ui.AgUi` (new package):** Framework-agnostic AG-UI streaming event bridge (`AgentEventBridge` parameterized by `IUiDispatcher`, `AgentEventBridgeOptions`, `AddA2UiAgUi`, `IAsyncDisposable`) decoupled from Avalonia.
- **`Blazejewicz.A2Ui.Core.Rendering`:** Shared renderer-agnostic engine (`IUiDispatcher`, async `IUrlLauncher`, generic `CatalogRegistry<TEntry>`, `SurfaceEvaluationSession`, `SurfaceRpcCache`, `CheckEvaluator`, `ActionDispatcher`, `AccessibilityProjection`, `MediaUrlPolicy`, `IconResolver`, `InputValueCodec`, and shared AOT-safe `MarkdownSubsetParser`).
- **Blazor Gallery sample (`samples/A2Ui.Blazor.Gallery` & `.Client`):** Blazor Web App demonstrating `/server`, `/wasm`, `/auto`, and progressive chunked SSE `/wasm-stream` across the 79 golden examples with strict CSP headers.
- **NativeAOT compatibility:** Enabled `<IsAotCompatible>true</IsAotCompatible>` across `Blazejewicz.AgUi.Protocol`, `Blazejewicz.A2Ui.Core`, `Blazejewicz.A2Ui.AgUi`, and `Blazejewicz.A2Ui.Blazor`.
- **3-tier testing pyramid & CI:** Shared `A2Ui.Renderer.ContractTests` library (119 cross-renderer cases covering 18 controls, 79 golden examples, accessibility/security, 7 `conformance/adapter/markdown_subset.yaml` cases, and 8 `conformance/e2e/` YAML scenarios), `A2Ui.Blazor.Tests` (`bUnit` v2 `BunitContext`), `A2Ui.Avalonia.Tests` (`[AvaloniaTheory]` contract driver + full-stack headless E2E), `A2Ui.Blazor.E2E.Tests` (real-browser Playwright + AxeCore WCAG 2.2 AA), and tiered `.github/workflows/ci.yml` (`tier0-tier1`, `tier2-browser-e2e`, `lockstep-pack`).
- **Observability:** Added `A2Ui.Blazor.Renderer` and `A2Ui.AgUi` `ActivitySource`s and structured `[LoggerMessage]` diagnostics; see [TELEMETRY.md](TELEMETRY.md).

### Changed (Breaking Pre-`1.0` Changes & Migration)
- **Target frameworks & SDK:** Dropped `net8.0`; all 17 projects now target `.NET 10` (`net10.0`) exclusively (built and tested with the `.NET 11.0.101` SDK pinned in `global.json`).
- **Strict Basic Catalog `v1` default:** `FunctionRegistry.CreateDefault()` now registers only the 13 Basic Catalog `v1` functions (+ `formatString` in `ExpressionParser`, plus `@index`). The 12 extended helper functions are opt-in via `FunctionRegistryBuilder.RegisterExtendedHelpers()`. Non-standard `SurfaceComponent` and `SurfaceCatalogEntry` were removed.
- **Core API & error handling overhaul:**
  - Replaced `StrictMode` and `ReportErrorsOnly` with `A2UiErrorHandlingMode`, `A2UiDiagnostic`, and `A2UiProcessResult`.
  - Replaced `InternalOperation` with the closed `A2UiOperation` union and added `TryParse` / `TryProcess` APIs.
  - Replaced `Surface.ProtocolVersion` with `A2UiProtocolVersion Surface.Version` and added `Surface.Changed`; internalized `Surface.UpdateComponents`.
  - Closed `ChildList`, `ComponentAction`, and `ExpressionToken` unions; consolidated `Accessibility`, `Choices`, and `Tabs` types into `Blazejewicz.A2Ui.Core.Components` and metadata DTOs into `ExtensionMetadata`.
  - Unified `UserActionEventArgs` and version-aware `A2UiActionSerializer` in `Blazejewicz.A2Ui.Core` (retiring Avalonia's legacy `UserActionEventArgs`).
  - Added `ServiceLifetime` overload to `AddA2UiCore`, refactored `RpcHandler` to async-native handlers with `IRendererMessageTransport`, and removed dead `OneOf` and `CommunityToolkit.Mvvm` dependencies.
- **Avalonia decoupling & DI upgrades:**
  - Removed the `AgUi.Protocol` dependency from `Blazejewicz.A2Ui.Avalonia`. Consumers using `AgentEventBridge` should add a package reference to `Blazejewicz.A2Ui.AgUi` and pass `AvaloniaUiDispatcher`.
  - Removed `HttpClient` and `UrlLauncher` from `A2UiAvaloniaOptions`.
  - Made `A2UiSurface` DI-native, auto-refreshing, and `IDisposable`; stamped `AutomationId` markers across rendered controls; removed `InternalsVisibleTo` from `Blazejewicz.A2Ui.Avalonia`.
- **NuGet lockstep train (`lock-step:a2ui`):** Expanded from 3 to 5 packages (`Blazejewicz.AgUi.Protocol`, `Blazejewicz.A2Ui.Core`, `Blazejewicz.A2Ui.AgUi`, `Blazejewicz.A2Ui.Avalonia`, `Blazejewicz.A2Ui.Blazor`) with exact `[version]` intra-repository pins.

### Fixed
- **Upstream `v1.0` compliance (`a2ui-project/a2ui@dcc9f182`):** Fixed canonical `BasicCatalogIdV10` URI, made `deleteSurface` a silent no-op for unknown `surfaceId`, aligned `FunctionResponse` `oneOf`, emitted `RendererError` `surfaceId: ""` sentinel, enforced `CallAgentFunction` rules and `RendererAction.CatalogId`, supported `v1.0` `@` mixins and `Video.posterUrl`, fixed `DataModel` non-object root and `"."`/`""` scope resolution, centralized 14 normative `A2UiErrorCodes`, fixed `CheckRule.message` first-error semantics, gated `List.listStyle` and `Text.variant` `h1`–`h5` to `v0.9`, and removed the `v1.0` empty-catalog fallback.
- **Avalonia parity:** Fixed spurious initial-sync `DateTimeInput` write-back, locale-invariant `DateOnly.TryParse` in `CreateDatePicker`, stale `AutomationProperties.Name` when clearing `DateTimeInput.label`, and `Image`/`DateTimeInput` accessibility name preservation.
- **Blazor ergonomics:** Preserved caret position during rapid SignalR typing and applied server-pushed `updateDataModel` resets while focused via native `@bind:get`/`@bind:set`/`@bind:event="oninput"`; scoped echo guard to unbound fields; fixed `TestHarness.razor` circuit callback capture; switched `WasmStreamDemo.razor` fallback serialization to reflection-free `JsonObject`.

### Security
- Hardened `MediaUrlPolicy` against unsafe schemes, disallowed MIME types (including `data:image/svg+xml` and `data:text/html`), embedded userinfo, and leading-whitespace bypasses.
- Validated `Icon.svgPath` and expanded `RegexSubset` with missing upstream ReDoS AST checks.
- Enforced literal escaping of raw HTML across both renderers (shared `MarkdownSubsetParser`, zero `MarkupString` in Blazor) and strict CSP (`style-src 'self'`, zero `'unsafe-inline'`).

## [0.2.0] - Baseline
- Initial `lock-step:a2ui` packaging across `Blazejewicz.AgUi.Protocol`, `Blazejewicz.A2Ui.Core`, and `Blazejewicz.A2Ui.Avalonia` (`net8.0;net10.0`), A2UI `v0.9`–`v1.0` core SDK, Avalonia 12 renderer, Gallery and Shell samples, and `tools/pack.sh`.
