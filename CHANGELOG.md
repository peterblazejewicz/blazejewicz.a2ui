# Changelog

All notable changes to `Blazejewicz.A2Ui` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). While in pre-`1.0` (`0.x`), minor version bumps may contain intentional breaking API changes.

## [0.4.0] - 2026-12-27

### Added
- **Unified `DataModelChangedEventArgs`:** Added `Blazejewicz.A2Ui.Core.Rendering.DataModelChangedEventArgs : EventArgs` (`SurfaceId`, `Path`, `Value`, optional `ComponentId`), adopted by both Avalonia and Blazor `A2UiSurface` controls and `SurfaceEvaluationSession`.
- **Built-in Basic Catalog `v1` SVG icons:** Added `IIconPathProvider` and 59 validated 24×24 SVG icon paths in `IconResolver` (`BuiltInIconNames`, `TryResolveBuiltInSvgPath`, `TryResolveSvgPath`, `HasExplicitSvgPath`), shared across Avalonia (`PathIcon`) and Blazor (`<svg>`).
- **Platform-safe Avalonia image loading:** Added `IA2UiImageLoader` and `HttpA2UiImageLoader` (lazy `HttpClient`, `HttpClientHandler` on browser WASM, `SocketsHttpHandler` with `AllowAutoRedirect = false` and manual HTTP(S)-only redirect validation on desktop, `ImageBaseUri` support for relative URLs, inline `data:image/*` decoding, async `MemoryStream` buffering for .NET 10 WASM streaming, and sanitized diagnostic log URLs).
- **Cross-platform Avalonia URL launcher & DI parity:** Added `AvaloniaUrlLauncher` (`TopLevel.Launcher`), `A2UiAvaloniaOptions` fluent catalog registration / `MediaUrlPolicy` / `ImageBaseUri` / `MonospaceFontFamily` / `IconPathProvider` / `MaxImageBytes` validation, `A2UiSurface.SurfaceId` binding with lazy renderer initialization, and `A2UiAvaloniaTelemetry.ActivitySourceName` alias.
- **Core & Blazor DI composability:** Added `FunctionRegistryBuilder.CreateDefault()`, `RegisterBasicCatalog()`, `RegisterOrReplace()`, `AddA2UiFunctions()`, `IFunctionRegistry.RegisteredFunctions`, `CatalogRegistry<TEntry>.RegisteredCatalogIds`, scoped bindable `BlazorUiDispatcher` (with automatic per-surface binding and unbinding so `AddA2UiBlazor()` and `AddA2UiAgUi()` compose cleanly), `IOptions<A2UiBlazorOptions>` integration, and `IRendererMessageTransport` forwarding to `RpcHandler`.
- **Browser platform analyzer & AOT compatibility:** Enabled `<SupportedPlatform Include="browser" />` across all 8 `src/` packages and `<IsAotCompatible>true</IsAotCompatible>` on `Blazejewicz.A2Ui.Avalonia` and the three preview Composer packages.
- **Opt-in A2UI Composer theme:** Added `_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css` (`@layer a2ui.composer`) and `Blazejewicz.A2Ui.Avalonia.Themes.A2UiComposerStyles` (plus `A2UiAvaloniaOptions.UseComposerTheme`), mirroring upstream `a2ui-project/composer` `samples/shared/basic-catalog.css` design tokens and component geometry (light `#FFFFFF` / dark `#1C1E22`, primary `#3F51B5`, 24px card/button corners), enabled in both standalone WASM Composer hosts.
- **Explicit Blazor theme override:** `a2ui-default.css` now honors `data-a2ui-theme="light|dark"`, `data-theme="light|dark"`, `.a2ui-light`, `.a2ui-dark`, and `.dark-theme` on `:root` in addition to `prefers-color-scheme: dark`.
- **Preview A2UI Composer bridge packages:** Added `Blazejewicz.A2Ui.Composer`, `Blazejewicz.A2Ui.Composer.Blazor`, and `Blazejewicz.A2Ui.Composer.Avalonia` (`0.1.0-preview.1`, versioned outside `lock-step:a2ui`, tested against `a2ui-project/composer` commit `00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`) with `A2Ui.Composer.Tests` (unit, bUnit, and headless Avalonia).
- **Explicit `<LockStepTrain>` opt-in:** Gated `lock-step:<train>` package tagging and exact `[version]` intra-repository dependency pinning in `Directory.Build.targets` and `tools/pack.sh` on `<LockStepTrain>` so preview packages remain outside `lock-step:a2ui`.
- **Standalone WebAssembly Composer hosts & multi-origin Playwright E2E:** Added `samples/A2Ui.Blazor.Composer.Host` (`net10.0`), `samples/A2Ui.Avalonia.Composer.Host` (`net10.0-browser`), `A2Ui.Wasm.slnx`, `tests/A2Ui.Wasm.E2E.Tests` (trimmed publish verification, Brotli wire-size checks, CSP and origin-isolation checks), and GitHub Actions workflows for Windows core tests, trimmed WASM E2E, and pinned Composer verification.

### Changed (Breaking Pre-`1.0` Changes & Migration)
- **Removed synthetic `"valueChanged"` user action in Avalonia:** Input controls (`TextField`, `DateTimeInput`, `ChoicePicker`, `CheckBox`, `Slider`) now update the data model and raise `DataModelChanged` only, matching `A2Ui.Blazor` and the A2UI protocol.
- **Unified `DataModelChanged` payload:** Replaced Avalonia's `Blazejewicz.A2Ui.Avalonia.DataModelChangedEventArgs(string SurfaceId)` record and Blazor's `EventCallback<string>` with `Blazejewicz.A2Ui.Core.Rendering.DataModelChangedEventArgs`, and replaced `SurfaceEvaluationSession`'s two-parameter `Action<string, JsonElement?>?` `onDataModelChanged` callback with `Action<DataModelChangedEventArgs>?`. Avalonia no longer raises `DataModelChanged` on async RPC settlement.
- **Removed `TableCatalogEntry` and `Avalonia.Controls.DataGrid`:** Removed the deprecated, reflection-heavy `Avalonia.Controls.DataGrid` dependency and removed `TableCatalogEntry` from `Blazejewicz.A2Ui.Avalonia`. (`TableComponent`/`TableColumn` DTOs remain in `Blazejewicz.A2Ui.Core`.)
- **Upstream-aligned default styling & tokens (`Blazejewicz.A2Ui.Blazor` & `Blazejewicz.A2Ui.Avalonia`):** Replaced custom `v0.3.0` Blazor CSS token names (`--a2ui-accent`, `--a2ui-surface-bg`, `--a2ui-fg`, `--a2ui-gap`, etc.) with canonical upstream `a2ui-project/a2ui` `web_core` tokens (`--a2ui-color-*`, `--a2ui-spacing-*`, `--a2ui-font-size-*`, and per-component tokens) inside `@layer a2ui, a2ui.composer;`, with minimal WCAG 2.2 AA contrast adjustments on `--a2ui-color-primary` (`#1166cc` light / `#66aaff` dark) and `--a2ui-color-error` (`#c62828` light / `#f28b82` dark) and CSP-safe system font stacks. Updated `A2UiDefaultStyles.axaml` with matching `Light`/`Dark` `ThemeDictionaries` and structural resource keys, keeping `A2UiSurface` background transparent by default until `A2UiComposerStyles` is applied, and removed local `CornerRadius`/`Padding` overrides from `CardCatalogEntry` and `FontSize` from `CheckHelper` so styles control them cleanly.
- **Compiled Avalonia default styles:** Replaced URI-based `StyleInclude` in `A2UiSurface` with `new A2UiDefaultStyles()`.
- **DI and policy signatures:** `AddA2UiAvalonia()` now calls `AddA2UiCore()` automatically and no longer resolves bare DI `HttpClient` for image loading. `CatalogRegistry.CreateDefault` and `ImageCatalogEntry` now accept `IA2UiImageLoader?` instead of `HttpClient?` (wrap custom clients in `HttpA2UiImageLoader`). `MediaUrlPolicy` gained an optional third constructor parameter `maxDataUrlLength`.

### Fixed
- **Cross-platform root-relative media URLs:** Fixed `MediaUrlPolicy` rejecting `/images/logo.png` on Linux, macOS, and WASM due to implicit `file://` parsing.
- **ICU-free currency formatting:** `BuiltInFunctions.FormatCurrency` now uses an explicit invariant-cloned number format (`CurrencySymbol = "$"`, `CurrencyNegativePattern = 1`), producing consistent `-$5.00` output across both ICU and `InvariantGlobalization=true` modes (previously `($5.00)` under ICU).
- **Avalonia dark-theme modal:** Replaced hardcoded `Colors.White` modal card background and local size/padding assignments with the overridable `Border.ModalCard` style in `A2UiDefaultStyles.axaml`.
- **`A2UiSurface` late `HostServices` subscription:** Subscribes to an already-existing surface's change notifications when `HostServices` is attached after visual-tree attachment.
- **Blazor nullability annotation:** Added `[NotNullWhen(true)]` to `A2UiComponentContext.TryGetComponent`.
- **`SurfaceManager.Process(A2UiMessage)`:** Collapsed duplicate validation/adapt blocks so adapter failures respect `A2UiErrorHandlingMode.ReportOnly`.
- **Galleries & contract tests:** Migrated `A2Ui.Avalonia.Gallery` action logging to `A2UiActionSerializer.Serialize` and removed the `"valueChanged"` filter workaround from `AvaloniaHeadlessTestDriver`.
- **Avalonia `Row` overflow & Gallery header clipping:** Added `A2UiRowPanel` water-filling width allocation so wrapping text and nested columns inside horizontal `Row` layouts wrap within finite container widths instead of clipping at the right edge; enabled `TextWrapping.Wrap` on `Video`/`AudioPlayer` placeholders; and added header ellipsis/tooltips and minimum sizing in `A2Ui.Avalonia.Gallery`.
- **Development static web asset loading:** Enabled `UseStaticWebAssets()` and added `Properties/launchSettings.json` in `A2Ui.Blazor.Gallery`, and consolidated out-of-tree static web asset staging (`StageLinkedStaticWebAssets` / `RegisterLinkedStaticWebAssets` with incremental `Inputs`/`Outputs`) into `Directory.Build.targets` for the Composer Blazor package and WASM hosts.

### Security
- Hardened `MediaUrlPolicy` against WHATWG backslash bypasses (`/\evil.com`, backslashes in relative URLs), added `MaxDataUrlLength` (default 2,097,152 characters), and replaced wildcard `audio/*`/`video/*` `data:` checks with an explicit safe subtype allowlist (blocking `audio/svg+xml` and `video/svg+xml`).
- Blocked non-HTTP(S) redirects (including `data:`) and `HTTPS -> HTTP` downgrades in `HttpA2UiImageLoader`, and stripped userinfo, query strings, and fragments from logged image URLs.
- Added control-character and `http`/`https` userinfo checks (including empty-userinfo `https://@host`) to `BuiltInFunctions.OpenUrl`, `AvaloniaUrlLauncher`, and `a2ui-interop.js`, with startup ES module preloading in `A2UiSurface`.
- Isolated `AddA2UiAvalonia()` from bare DI `HttpClient` resolution to prevent leaking host authentication headers to third-party image URLs.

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
