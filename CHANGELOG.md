# Changelog

All notable changes to `Blazejewicz.A2Ui` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). While in pre-`1.0` (`0.x`), minor version bumps may contain intentional breaking API changes.

## [Unreleased]

The website redesign changes no packages.

### Changed
- **Redesigned website:** The landing page, Playground, and renderer host pages share one look in light and dark, with self-hosted fonts and a tab icon. Every page, including Composer, has the same header. In Composer, a labelled teal frame marks this project's renderers. The host pages explain themselves when opened directly.
- **Blazor gallery and Playground:** Examples, surface, and inspector stand side by side, and choosing a message shows the surface after that message. Both open with the v1.0 Flight Status example instead of Login Form.

## [0.8.0] - 2026-12-29

**Summary:** Breaking change: the non-standard `danger` button variant and its three tokens were removed (use custom `Button.variant` passthrough for destructive styles; validation error callouts are unchanged). This release also brings Blazor and Avalonia closer to visual and behavioral parity with a two-suite blind parity harness, an expanded 10-scenario showcase, unified form anatomy, and Avalonia block-level Markdown and safe media cards.

Lock-step release for `lock-step:a2ui` (`AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`). Preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) remain independent at `0.2.0-preview.1` outside `lock-step:a2ui`.

### Removed (Breaking Pre-`1.0` Change)
- **Removed non-standard `danger` button variant and tokens:** Dropped `color.danger.bg`, `color.danger.bg-hover`, and `color.danger.fg` from `tokens/fluent2.tokens.json` and `tokens/composer.tokens.json`, regenerated all 4 token artifacts (`71` base/Blazor [`69+2`], `67` Avalonia [`57+10`], `41` Avalonia Composer keys, `76` WCAG 2.2 AA pairs), and removed `.a2ui-button[data-variant="danger"]`, `Button.danger`, and the `"danger"` branch in `ButtonCatalogEntry`. Validation callout tokens (`color.danger.surface`, `color.danger.text`, `color.danger.border`) remain intact. Consumers wanting a destructive button style should use the safe ASCII custom-variant passthrough (`data-variant` on Blazor, class on Avalonia).

### Added
- **Two-suite blind behavioral parity harness:** Added shared declarative corpus `tests/A2Ui.Renderer.ContractTests/Behaviors/basic-catalog-behaviors.json` (covering all 18 Basic Catalog `v1` components, all 8 orthogonal `ChoicePicker` modes, 4 `DateTimeInput` states, `Slider` live readout, Markdown link/image stripping, `Image.variant`, safe inline `data:` URLs, and `@checks` validation), Layer 4 runner `tools/verify-behavioral-parity.mjs` wired into `.github/workflows/composer-nightly.yml` (Suite 1: Upstream Angular ⇔ Blazor WASM + Avalonia WASM resize/render checks), and Tier 1/2 `BasicCatalogBehavioralParityContractSuite` (Suite 2: Blazor ⇔ Avalonia).
- **Expanded 10-scenario visual showcase (`120` PNGs):** Expanded `ThemeShowcaseMatrix` from 4 to 10 scenarios (`80` Avalonia + `40` Blazor), replacing the `1×1` PNG with a `160×90` PNG in `GalleryKitchenSink`, and added real-Skia tests for dual host-theme pixel parity, form anatomy, and media/Markdown layout.
- **Avalonia block-level Markdown, `Image.variant`, and safe media cards:** Multi-block Markdown renders stacked `Heading1`–`Heading5` blocks, bullet list rows, paragraphs, and `Border.InlineCode` pills while preserving single-block fast paths and `MarkdownSubsetParser` link/image stripping. `ImageCatalogEntry` now applies all 6 Basic Catalog `Image.variant` sizes (including circular `40×40` `avatar` `EllipseGeometry` clip and `mediumFeature` default). `VideoCatalogEntry` and `AudioPlayerCatalogEntry` render compact styled `Border.MediaCard` cards preserving `MediaUrlPolicy.FormatSafeUrl` inline base64 summaries and `AudioPlayer.description`, with `CatalogRegistry.CreateDefault` wiring async safe `posterUrl` thumbnail decoding via `IA2UiImageLoader` and deterministic bitmap disposal on replacement, cancellation, or failure.

### Changed
- **Reconciled Blazor CSS & control composition:** Completed `@layer a2ui.base` styles for text fields, textareas, dual date/time pairs (`false`/`false` defaults, partial-value guards), choice picker chip/filter/option groups, audio player (`<figcaption>` above `<audio>`), button/checkbox wrappers, slider header/readout, modal close layout, full `1px` validation borders, and `color: inherit; font-weight: inherit;` on `.a2ui-button .a2ui-text`. Maintained strict CSP (`0` violations) and WCAG 2.2 AA (`0` violations).
- **Avalonia dual host-theme fidelity (`FluentTheme` & `Fluent2Theme`):** Scoped all native control overrides strictly under `a2ui|A2UiSurface` with `{DynamicResource}` (zero `Avalonia.Themes.*` dependencies, zero host-control mutation), fixed `Separator` `ClearValue`, weighted `Grid` spacing (`A2UiWeightedRow`/`A2UiWeightedColumn`), `TabControl` bottom rule + top-only `A2UiSpacing.TopPadding`, `CalendarDatePicker`/`TimePicker` template resets, muted `TextBox.PlaceholderForeground`, `.invalid` danger borders, and safe ASCII custom `Button.variant` class passthrough.
- **Unified Avalonia form anatomy & orthogonal `ChoicePicker`:** Implemented persistent stacked `TextBlock.FieldLabel`, placeholder-only `PlaceholderText`, error-severity-only `.invalid` class toggling, `DateTimeInput` `false`/`false` defaults & 2-column `*,*` `Grid`, orthogonal 8-state `ChoicePicker` (filter `TextBox`, `RadioButton`, plain `CheckBox`, chip `WrapPanel`; removed `ComboBox`/`AutoCompleteBox`/`ListBox`), live right-aligned `Slider` readout, and visible below-button validation callouts.
- **Documentation:** Updated [`docs/theming.md`](docs/theming.md) for `0.8.0` token counts, the 10-scenario matrix, two-suite behavioral parity, custom `Button.variant` guidance (including Avalonia `TextBlock.Body` note), and intentional cross-renderer differences.
- **`v1.0` 1:1:1 visual parity hardening:** Fixed narrow-column composite `DateTimeInput` overlap/height alignment (`CalendarDatePicker` `MinWidth="0"`, `TimePicker` `MinWidth="96"` with `8,0` padding and `VerticalAlignment="Stretch"`), capped Avalonia `A2UiRadiusPill` at `18` DIP in `A2Ui.TokenGen` (keeping CSS `999px`) for stadium chips, switched feature `Image.variant` scaling to `StretchDirection.DownOnly` (no upscaling small thumbnails), resolved Avalonia single-block Markdown headings (`#`–`#####`) to `Heading1`–`Heading5` when variant defaults to `Body`, kept `Slider` and `spaceBetween`/`spaceAround`/`spaceEvenly` `Row` children stretched inside centered `Column` containers with rounded numeric readouts (`0.##`) across Avalonia and Blazor, tightened `Modal` sizing/top-right close button placement, stretched Avalonia `TabItem:selected` pipe, and reported async-content height changes via read-only `Children` `DesiredSize.Height` summation in `A2UiComposerHost.LayoutUpdated`.

## [0.7.0] - 2026-12-28

Lock-step release for `lock-step:a2ui` (`AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`). Preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) remain independent at `0.2.0-preview.1` outside `lock-step:a2ui`.

### Added
- **Cross-platform local packing (`tools/pack.ps1`):** Added Windows PowerShell 5.1+ parity script matching `tools/pack.sh` lock-step `.nuspec` verification and local-feed `dotnet add package` guidance (removing the dead `tools/use-local-packages.sh` reference from `tools/pack.sh`).
- **Shared Gallery infrastructure (`samples/A2Ui.Gallery.Shared/`) & split custom catalog sample:** Consolidated the 3 duplicated 79-example corpus loaders into `GalleryCorpusLoader` (plus AOT-safe `GalleryJsonContext`), `GalleryPayloadCodec` (`#payload=<base64url>`, `64 KiB` cap), `GalleryTelemetryCollector` (`ActivityListener` + `MeterListener`, 100-entry ring buffer), dynamic `GalleryKitchenSink`, and `GalleryHostCodeSamples`. Split `A2Ui.CustomCatalog.Sample` into core, `A2Ui.CustomCatalog.Sample.Avalonia`, and `A2Ui.CustomCatalog.Sample.Blazor`.
- **Static web `/playground/`:** Added standalone strict-CSP `playground.html` (`<base href="./" />`, `autostart="false"`), `js/playground-boot.js`, and `PlaygroundApp.razor` in `A2Ui.Blazor.Gallery.Client`, plus `--export-examples <outputPath>` CLI mode in `A2Ui.Blazor.Gallery`.
- **One-command local real A2UI Composer (`tools/composer-dev.mjs`) & opt-in `?catalog=sample`:** Proxies cached pinned `a2ui-project/composer` (Node `24` + Corepack Yarn `4.5.0`, `.composer-src/.a2ui-built-sha` stamp) alongside live `dotnet watch` (or `--published`) Blazor (`5121`) and Avalonia (`5122`) hosts on one loopback origin (`127.0.0.1:4200`), with deterministic `Properties/launchSettings.json` profiles and opt-in `MetricCard`/`RatingBar` loading via `SampleCustomCatalog.IsSampleCatalogRequested` (within existing Layer 3 Brotli budgets).
- **Same-origin `/composer/`, native gzip WASM loaders, and direct-open notices:** Updated `tools/assemble-pages.{ps1,sh}` and `.github/workflows/pages.yml` to build/cache GA4-stripped pinned Composer under `/composer/` (`404.html` fallback), assemble `/playground/`, purge `.br` sidecars and stale `dotnet.native.*.wasm` files, dual-allowlist the Pages origin and `https://a2ui-project.github.io`, and auto-stamp `{{VERSION}}` from `Directory.Build.props`. Added zero-dependency `DecompressionStream("gzip")` boot loaders (`js/host-boot.js` on Blazor, `dotnet.withResourceLoader` with dynamic `import("./_framework/dotnet.js")` in `main.js` on Avalonia) and static `#a2ui-standalone-notice` screens for direct top-level navigation.
- **Adopter front door & compile-checked quickstarts:** Added [`docs/getting-started.md`](docs/getting-started.md), rewrote the top of [`README.md`](README.md) with a 4-row package-selection matrix (`.NET 10` consumer vs. `.NET 11.0.101` repo SDK guidance) and 30-second repository map, updated `site/index.html` with separate single-renderer local-feed commands, and added `QuickstartSnippetTests` in both `A2Ui.Blazor.Tests` and `A2Ui.Avalonia.Tests`.
- **Unused-token invariant & `A2Ui.TokenGen --watch`:** Added Tier 0 `UnusedTokenInvariantTests` guarding all emitted Avalonia (`70` keys = `60` wired + `10` allowlisted) and Blazor (`74` keys = `72` wired + `2` allowlisted) tokens, added `DesignTokenTestHelper` (reusing `TokenParser`), and added opt-in atomic `--watch` mode (`RunWatch`) to `tools/A2Ui.TokenGen`.
- **Isolated Avalonia Skia visual suite & expanded Blazor AxeCore coverage:** Created `tests/A2Ui.Avalonia.VisualTests/` (`UseSkia()`, `UseHeadlessDrawing = false`, `WithInterFont()`, `[Trait("Category", "Visual")]`, `0` skipped tests), added `-Visual`/`--visual` to `tools/verify.{ps1,sh}` and path-filtered `tier2-avalonia-visual` CI job, and expanded `CspAndAccessibilityAxeE2eTests` to Composer Light/Dark overlays and interactive states (tabs, chips, validation callouts, open `<dialog>` modal).
- **Pure `.NET` cached same-OS visual diff workflow:** Added `samples/A2Ui.Gallery.Shared/VisualShowcase/ThemeShowcaseMatrix.cs` (4 deterministic v1.0 scenarios), `tools/A2Ui.VisualDiff/` (`SkiaSharp` pixel diff + self-contained base64 HTML report, zero npm deps), opt-in `Layer=VisualCapture` hooks across Avalonia (32 scenarios) and Blazor (16 scenarios), warm-worktree wrapper scripts `tools/visual-diff.{ps1,sh}` (`.visual-cache/` with isolated `.globalconfig` targets), and manual `workflow_dispatch` workflow `.github/workflows/visual-diff.yml`.

### Changed
- **Frictionless `Debug` inner loop:** Scoped `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` to `Release` and `CI` builds in `Directory.Build.props`, moved `<GenerateDocumentationFile>true</GenerateDocumentationFile>` to `src/Directory.Build.props`, suppressed `EnableGenerateDocumentationFile` for `IsPackable=false` projects in `Directory.Build.targets`, and removed redundant `CS1591` suppressions across `samples/` and `tests/`. Aligned `AGENTS.md` §3–§5 with constitution `v1.1.0`.
- **Symmetric interactive Galleries:** Brought `A2Ui.Blazor.Gallery` and `A2Ui.Avalonia.Gallery` to feature parity over `A2Ui.Gallery.Shared` (Live JSON, `#payload=` share/paste + `hashchange`, message stepper, Action/DataModel/Diagnostics log, `DataModel` JSON inspector, in-process Telemetry panel, Kitchen Sink, Host Code tab, Light/Dark, Fluent 2 ↔ Composer preset, Avalonia `Fluent2Theme` ↔ `FluentTheme`, and Custom Catalog toggle).
- **Avalonia Fluent 2 token parity & CSS-only `font.lineHeight.*` omission:** Wired all 13 previously missing Avalonia tokens (including `Border.ValidationError`/`ValidationWarning`/`ValidationInfo` callouts wrapping the first failing check's `TextBlock.Validation*` and internal `A2UiSpacing` style-priority helper), omitted unitless `font.lineHeight.heading` and `font.lineHeight.body` from Avalonia XAML emission (`70` Avalonia keys, `44` Composer keys; `74` Blazor CSS props unchanged), and refactored hardcoded Fluent 2 / Composer assertions in `DesignTokenTests`, `DefaultStylesTests`, `DualThemeCompatibilityTests`, and `CspAndAccessibilityAxeE2eTests` onto `DesignTokenTestHelper`.

## [0.6.0] - 2026-12-28

Lock-step release for `lock-step:a2ui` (`AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`). Preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) remain independent at `0.2.0-preview.1` outside `lock-step:a2ui`.

### Added
- **30/30 upstream core conformance closure & completeness guard:** Executed all remaining core suites via YAML-driven `ConformanceYamlLoader` (`YamlDotNet`, `MaxDepth = 128`) — `data_model.yaml` (52 cases in `ConformanceDataModelTests`) and `adapter_conformance.yaml` (22 cases in `ConformanceAdapterTests`) — added `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners` to ensure every `conformance/core/*.yaml` file stays wired, and added cross-renderer `AdapterConformanceParityContractSuite` across Avalonia and Blazor.
- **Opt-in permissive `v1.0` adapter mode:** Added `V10VersionAdapter(bool strictMode)` / `StrictMode` (default `true`; `false` drops `createSurface.theme`), `VersionAdapterFactory.GetAdapter(..., bool strictMode)`, and `SurfaceManagerOptions.StrictMode` routing through instance `SurfaceManager.Process` / `TryProcess`.
- **`DataModel` reactivity & safety:** Implemented `IDisposable`, `Subscribe(string path, Action<JsonElement?> listener)`, `TryGetValue(string path, out JsonElement value)` (treating absent and `null`-padded sparse slots as absent), canonical pointer normalization (`internal static DataModel.NormalizePointer`), segment-boundary structural diffing, and rejection of forbidden segments (`__proto__`, `constructor`, `prototype`) with `JsonException` across `Apply`, `Delete`, `TryGetValue`, `Subscribe`, and internal `ResolvePath`.
- **Custom `@catalogId` authoring DX & dogfood sample:** Added version-aware AOT-safe `GenericComponent.TryGetDynamicValue` / `TryGetAction` / `TryGetString` / `TryGetDouble` / `TryGetInt32` / `TryGetBoolean` and `DynamicValue.BindingPath`; added Avalonia `IRenderContext.ProtocolVersion`, `EvaluationContext`, and `DispatchAction(A2UiComponent, ComponentAction)` (preserving `component.CatalogId`); added `CatalogRegistryBuilder<TEntry>.Register(catalogId, entry, protocolVersion)` and `A2UiBlazorCatalogBuilderExtensions` (`Register<TComponent>`, `RegisterOrReplace<TComponent>`, `Register(string, RenderFragment<A2UiComponentContext>)`); added the non-packable zero-`InternalsVisibleTo` sample `samples/A2Ui.CustomCatalog.Sample/` (`MetricCard`, `RatingBar`) with `CustomCatalogContractSuite` and `CustomCatalogComposerTests`; and published [`docs/custom-catalogs.md`](docs/custom-catalogs.md).
- **Shared error codes:** Added `A2UiErrorCodes.UnknownComponentType` and `A2UiErrorCodes.CyclicReference`.

### Changed
- **Additive multi-catalog merging with frozen snapshots:** Repeated `RegisterCatalog` calls for the same `catalogId` on `CatalogRegistryBuilder<TEntry>`, `A2UiAvaloniaOptions`, and `A2UiBlazorOptions` now merge entries additively (throwing on protocol-version mismatch or duplicate component type without partial mutation on collision), and `Populate` copies and freezes each sub-catalog snapshot so post-`Build()` reuse cannot mutate built registries.
- **Adapter conformance refinements:** `BuiltInFunctions.OpenUrl` emits `A2UiErrorCodes.ExpressionError` on denied user activation with `userActivation` propagated through `ActionDispatcher.Dispatch`, `IA2UiEvaluationContext.InvokeActionFunction`, and nested `SurfaceEvaluationSession` argument evaluation; `CheckEvaluationResult` preserves `Code`; and `AccessibilityProjection` falls back to a direct single-child `TextComponent`'s text label.
- **Upstream sync audit (clean no-op):** Audited all 9 curated upstream paths against `a2ui-project/a2ui` `main` at commit `929c45e` (past `dcc9f182`) with zero diffs under `specification/`, `catalogs/basic/v1/`, and `conformance/`.
- **Central Package Management alignment:** Aligned `Microsoft.Extensions.DependencyInjection` from `10.0.14` to `10.0.16` in `Directory.Packages.props` to match `Microsoft.AspNetCore.Components.Web 10.0.16` when referencing both renderers from the same project.

### Fixed
- **Avalonia `A2UiComposerHost.SyncSurfaces` attachment ordering:** Added newly created `A2UiSurface` instances to `this._surfacePanel.Children` before assigning `host.Surface = surface` so inherited `HostServices` is available when custom catalogs initialize.

## [0.2.0-preview.1] - 2026-12-27 *(preview Composer packages only)*

Independent preview release for `Blazejewicz.A2Ui.Composer`, `Blazejewicz.A2Ui.Composer.Blazor`, and `Blazejewicz.A2Ui.Composer.Avalonia` (outside `lock-step:a2ui`; core `lock-step:a2ui` packages remain at `0.5.0`).

### Added
- **Shared Basic Catalog `v1` Composer data helper (`BasicCatalogComposerData`):** Extracted reusable, non-mutating `CreateDefaultComponentUsages()` (all 18 Basic Catalog `v1` components with `MediaUrlPolicy`/CSP-safe media), `CreateDefaultDemos()` (5 curated `v1.0` demos retaining `"Interactive Button"` and `"Profile Form"`, plus `"Validated Signup Form"`, `"Tabs, List & Modal"`, and `"Media & Icons Showcase"`), `PopulateBasicCatalogDefaults`, and additive `MergeCustomCatalog`.
- **End-to-end `HIGHLIGHT_COMPONENT` support across both renderers:** Wired strict-CSP zero-layout-shift highlighting in `A2Ui.Composer.Blazor` (`outline` + escaped `::after attr(data-a2ui-highlight-label)` via `a2ui-composer-host.css` and exact-equality JS matching) and `AdornerLayer`-based zero-layout-shift highlighting with `ActiveHighlight` in `A2Ui.Composer.Avalonia` (re-resolving theme brushes on `SET_THEME` and preserving `host.Content`).
- **Runtime `?preset=fluent2|composer` theme preset switching:** Added pure-BCL `ComposerThemePreset` / `ComposerThemePresetParser`, CSP-safe external `preset-init.js` on Blazor (skipping `a2ui-composer.css` on default `fluent2`), and `args[0]` parsing on Avalonia, orthogonal to `SET_THEME` (`light`/`dark`) and preserving `?origin=`.
- **Node.js LTS tooling pin & DX guide:** Added root `.nvmrc` (`24`), switched `.github/workflows/composer-nightly.yml` to `node-version-file: .nvmrc`, added `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` (keeping core `.NET` builds 100% Node-free), and published [`docs/composer-dx.md`](docs/composer-dx.md) alongside updated [`docs/theming.md`](docs/theming.md).

### Changed
- **Default `SupportsHighlight = true` on UI Composer hosts:** `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` now default `A2UiComposerOptions.SupportsHighlight` to `true` before invoking caller `configure` (overridable to `false`), while bare `AddA2UiComposer` / `A2UiComposerOptions` keeps `false` for headless sessions.
- **Refactored both WASM Composer sample hosts:** `A2Ui.Blazor.Composer.Host` and `A2Ui.Avalonia.Composer.Host` now delegate default catalog, demo, and component usage setup to `BasicCatalogComposerData.PopulateBasicCatalogDefaults`.

## [0.5.0] - 2026-12-27

Lock-step release for `lock-step:a2ui` (`AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`). Preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) remain independent at `0.1.0-preview.1`.

### Added
- **Canonical W3C DTCG `2025.10` design tokens & generator:** Added `tokens/fluent2.tokens.json` and `tokens/composer.tokens.json` as the single source of truth for cross-renderer design tokens, paired with the zero-dependency pure-.NET generator `tools/A2Ui.TokenGen` (supporting `--check` drift verification).
- **Fluent 2 visual pivot & WCAG 2.2 AA contrast verification:** Adopted Fluent 2 light/dark semantic defaults with a nested `Card` tonal and border hierarchy (`bg.surface-nested`, `stroke.card-nested`), verified against WCAG 2.2 AA across 80 foreground/background and non-text contrast pairs (40 Fluent 2 + 40 Composer across light and dark modes).
- **Avalonia style opt-out & compiled token dictionaries:** Added `A2UiAvaloniaOptions.UseDefaultStyles` (`bool`, defaults to `true`) for clean opt-out and `Application.Styles`-level resource overrides, and added generated compiled `ResourceDictionary` types `A2UiTokens` and `A2UiComposerTokens` in `Blazejewicz.A2Ui.Avalonia.Themes`.
- **Dual-theme compatibility testing & architecture guards:** Added serialized headless tests (`DualThemeCompatibilityTests`) exercising all 18 Basic Catalog `v1` controls (including opened lazy `Modal`, `Tabs`, `ChoicePicker` `ComboBox` + chips, `DateTimeInput`, 3-level nested `Card`, and 4 `Button` variants) across both `<FluentTheme />` and `<Fluent2Theme />` in `Light` and `Dark` variants, plus architecture invariant tests banning `Avalonia.Themes.*` references on shipped Avalonia libraries and locking `net10.0` / `net10.0-browser` TFMs.
- **Runtime Light/Dark Gallery toggles:** Both `A2Ui.Avalonia.Gallery` (via `GalleryThemeResources` `ThemeDictionaries` and `GalleryViewModel.ToggleThemeCommand`) and `A2Ui.Blazor.Gallery` (across `/server`, `/wasm`, and `/auto` via CSP-safe ES module `wwwroot/js/gallery-theme.js` and in-memory per-session state resetting to `Light` on navigation or reload) now start in `Light` mode and provide single-click Light/Dark toggling under strict CSP and WCAG 2.2 AA.
- **Theming documentation:** Added [`docs/theming.md`](docs/theming.md) covering token overrides, Composer parity switching, full theme replacement, and `<FluentTheme />` / `<Fluent2Theme />` compatibility across Blazor and Avalonia.

### Changed (Breaking Pre-`1.0` Changes & Migration)
- **Upgraded Avalonia to `12.2.2` on `.NET 10` targets:** Updated `Avalonia`, `Avalonia.Browser`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, and `Avalonia.Headless.XUnit` from `12.1.5` to `12.2.2`, and added `Avalonia.Themes.Fluent2` (`12.2.2`) for tests and sample hosts only. Zero `Avalonia.Themes.*` dependencies are placed on shipped library packages.
  - Per-sample `<Fluent2Theme />` evaluation outcomes:
    - `samples/A2Ui.Avalonia.Gallery`: **Adopted** `<Fluent2Theme />` (Debug with `AvaloniaUI.DiagnosticsSupport` `2.2.3`, Release, and headless tests clean).
    - `samples/A2Ui.Avalonia.Shell`: **Adopted** `<Fluent2Theme />` (Debug with `AvaloniaUI.DiagnosticsSupport` `2.2.3`, Release, and `ShellParityTests` clean).
    - `samples/A2Ui.Avalonia.Composer.Host`: **Adopted** `<Fluent2Theme />` (full-trimmed `net10.0-browser` publish clean; Tier 3 `A2Ui.Wasm.E2E.Tests` passed at `5,009,733` compressed bytes vs. `5,423,711` budget).
- **Removed unused `Avalonia.Themes.Fluent` dependency from `Blazejewicz.A2Ui.Avalonia`:** Consumers and test projects that rely on `FluentTheme` or `Fluent2Theme` must reference the theme package directly (`tests/A2Ui.Avalonia.Tests` and `tests/A2Ui.Composer.Tests` declare their theme packages directly).
- **Semantic Fluent 2 token taxonomy (`0.4.0` → `0.5.0`):** Replaced `0.4.0` Blazor CSS custom properties and Avalonia resource keys (including `A2UiMonospaceFontFamily` → `A2UiFontFamilyMono` in `AvaloniaMarkdownHelper` and `A2UiAvaloniaOptions.MonospaceFontFamily` docs) with generated Fluent 2 semantic tokens.

#### Blazor CSS Custom Property Migration (`0.4.0` → `0.5.0`)

| `0.4.0` Token | `0.5.0` Token |
|--------------|--------------|
| `--a2ui-color-background` | `--a2ui-color-bg-canvas` |
| `--a2ui-color-on-background` | `--a2ui-color-fg-default` |
| `--a2ui-color-surface` | `--a2ui-color-bg-surface` |
| *(new)* | `--a2ui-color-bg-surface-nested` |
| `--a2ui-color-on-surface` | `--a2ui-color-fg-default` |
| `--a2ui-color-primary` | `--a2ui-color-brand-bg` |
| `--a2ui-color-primary-hover` | `--a2ui-color-brand-bg-hover` |
| `--a2ui-color-primary-light` / `-dark` | *(removed; explicit tokens replace `color-mix`)* |
| `--a2ui-color-on-primary` | `--a2ui-color-brand-fg` |
| `--a2ui-color-accent-text` | `--a2ui-color-brand-text` |
| `--a2ui-color-accent-text-hover` | `--a2ui-color-brand-text-hover` |
| `--a2ui-color-secondary` | `--a2ui-color-bg-subtle` |
| `--a2ui-color-secondary-light` / `-dark` | *(removed)* |
| `--a2ui-color-secondary-hover` | `--a2ui-color-bg-subtle-hover` |
| `--a2ui-color-on-secondary` | `--a2ui-color-fg-default` |
| `--a2ui-color-border` | `--a2ui-color-stroke-default` |
| `--a2ui-card-border` | `--a2ui-stroke-width-card solid var(--a2ui-color-stroke-card)` |
| *(new)* | `--a2ui-color-stroke-card-nested` |
| `--a2ui-textfield-border` | `--a2ui-stroke-width solid var(--a2ui-color-stroke-input)` |
| `--a2ui-textfield-color-border-focus` | `--a2ui-color-stroke-focus` |
| `--a2ui-border-width` | `--a2ui-stroke-width` |
| `--a2ui-border-radius` | `--a2ui-radius-control` |
| `--a2ui-card-border-radius` | `--a2ui-radius-card` |
| `--a2ui-button-border-radius` | `--a2ui-radius-button` |
| `--a2ui-textfield-border-radius` | `--a2ui-radius-input` |
| `--a2ui-modal-border-radius` | `--a2ui-radius-modal` |
| `--a2ui-color-input` | `--a2ui-color-bg-input` |
| `--a2ui-color-on-input` | `--a2ui-color-fg-input` |
| `--a2ui-color-error` | `--a2ui-color-danger-bg` / `--a2ui-color-danger-border` |
| `--a2ui-color-error-hover` | `--a2ui-color-danger-bg-hover` |
| `--a2ui-color-on-error` | `--a2ui-color-danger-fg` |
| `--a2ui-color-error-bg` | `--a2ui-color-danger-surface` |
| `--a2ui-color-error-text` | `--a2ui-color-danger-text` |
| `--a2ui-color-warning` | `--a2ui-color-warning-border` |
| `--a2ui-color-warning-bg` | `--a2ui-color-warning-surface` |
| `--a2ui-color-warning-text` | `--a2ui-color-warning-text` |
| `--a2ui-color-info` | `--a2ui-color-info-border` |
| `--a2ui-color-info-bg` | `--a2ui-color-info-surface` |
| `--a2ui-color-info-text` | `--a2ui-color-info-text` |
| `--a2ui-text-caption-color` | `--a2ui-color-fg-muted` |
| `--a2ui-grid-base` / `--a2ui-spacing-*` | `--a2ui-space-{xs,s,m,l,xl}` |
| `--a2ui-font-family` | `--a2ui-font-family-base` |
| `--a2ui-font-family-monospace` | `--a2ui-font-family-mono` |
| `--a2ui-font-size` / `--a2ui-font-size-*` | `--a2ui-font-size-{xs,s,m,l,xl,2xl}` |
| `--a2ui-line-height-headings` | `--a2ui-font-line-height-heading` |
| `--a2ui-line-height-body` | `--a2ui-font-line-height-body` |
| `--a2ui-button-font-weight` | `--a2ui-font-weight-button` |
| `--a2ui-card-padding` | `--a2ui-control-card-padding` |
| `--a2ui-button-padding` | `--a2ui-control-button-padding-y var(--a2ui-control-button-padding-x)` |
| `--a2ui-textfield-padding` | `--a2ui-control-input-padding-y var(--a2ui-control-input-padding-x)` |
| `--a2ui-modal-padding` | `--a2ui-control-modal-padding` |
| `--a2ui-divider-spacing` | `--a2ui-control-divider-spacing` |
| `--a2ui-control-min-height` | `--a2ui-control-min-height` |
| `--a2ui-focus-ring` | `var(--a2ui-stroke-width-focus) solid var(--a2ui-color-stroke-focus)` |
| `--a2ui-focus-offset` | `--a2ui-focus-offset` |
| `--a2ui-card-box-shadow` | `0 2px 4px var(--a2ui-color-shadow-card)` |
| `--a2ui-modal-box-shadow` | `0 10px 25px var(--a2ui-color-shadow-modal)` |
| `--a2ui-modal-backdrop-bg` | `--a2ui-color-overlay-backdrop` |

#### Avalonia Resource Key Migration (`0.4.0` → `0.5.0`)

| `0.4.0` Key | `0.5.0` Key |
|------------|------------|
| `A2UiColorBackgroundBrush` | `A2UiColorBgCanvasBrush` |
| `A2UiColorOnBackgroundBrush` | `A2UiColorFgDefaultBrush` |
| `A2UiColorSurfaceBrush` | `A2UiColorBgSurfaceBrush` |
| *(new)* | `A2UiColorBgSurfaceNestedBrush` |
| `A2UiColorOnSurfaceBrush` | `A2UiColorFgDefaultBrush` |
| `A2UiColorPrimaryBrush` | `A2UiColorBrandBgBrush` |
| `A2UiColorPrimaryHoverBrush` | `A2UiColorBrandBgHoverBrush` |
| `A2UiColorOnPrimaryBrush` | `A2UiColorBrandFgBrush` |
| `A2UiColorAccentTextBrush` | `A2UiColorBrandTextBrush` |
| `A2UiColorSecondaryBrush` | `A2UiColorBgSubtleBrush` |
| `A2UiColorSecondaryHoverBrush` | `A2UiColorBgSubtleHoverBrush` |
| `A2UiColorOnSecondaryBrush` | `A2UiColorFgDefaultBrush` |
| `A2UiColorBorderBrush` | `A2UiColorStrokeDefaultBrush` |
| `A2UiCardBorderBrush` | `A2UiColorStrokeCardBrush` |
| *(new)* | `A2UiColorStrokeCardNestedBrush` |
| `A2UiColorInputBrush` | `A2UiColorBgInputBrush` |
| `A2UiColorOnInputBrush` | `A2UiColorFgInputBrush` |
| `A2UiTextFieldBorderBrush` | `A2UiColorStrokeInputBrush` |
| `A2UiTextFieldBorderFocusBrush` | `A2UiColorStrokeFocusBrush` |
| `A2UiColorErrorBrush` | `A2UiColorDangerBgBrush` / `A2UiColorDangerBorderBrush` |
| `A2UiColorErrorHoverBrush` | `A2UiColorDangerBgHoverBrush` |
| `A2UiColorOnErrorBrush` | `A2UiColorDangerFgBrush` |
| `A2UiColorWarningBrush` | `A2UiColorWarningTextBrush` / `A2UiColorWarningBorderBrush` |
| `A2UiColorInfoBrush` | `A2UiColorInfoTextBrush` / `A2UiColorInfoBorderBrush` |
| `A2UiTextCaptionBrush` | `A2UiColorFgMutedBrush` |
| `A2UiMonospaceFontFamily` | `A2UiFontFamilyMono` |
| `A2UiFontSize{Xs,S,M,L,Xl,2Xl}` | `A2UiFontSize{Xs,S,M,L,Xl,2Xl}` *(values updated to Fluent 2)* |
| `A2UiBorderRadius` | `A2UiRadiusControl` |
| `A2UiBorderThickness` | `A2UiStrokeWidth` |
| `A2UiCardCornerRadius` | `A2UiRadiusCard` |
| `A2UiCardBorderThickness` | `A2UiStrokeWidthCard` |
| *(new)* | `A2UiStrokeWidthCardNested` |
| `A2UiCardPadding` | `A2UiControlCardPadding` |
| `A2UiButtonCornerRadius` | `A2UiRadiusButton` |
| `A2UiButtonPadding` | `A2UiControlButtonPadding` (`Thickness`, composed from `control.button.padding-x` & `padding-y`) |
| `A2UiButtonFontWeight` | `A2UiFontWeightButton` |
| `A2UiTextFieldCornerRadius` | `A2UiRadiusInput` |
| `A2UiTextFieldPadding` | `A2UiControlInputPadding` (`Thickness`, composed from `control.input.padding-x` & `padding-y`) |
| `A2UiModalCornerRadius` | `A2UiRadiusModal` |
| `A2UiModalPadding` | `A2UiControlModalPadding` |

### Fixed
- **CSS Cascade Layers override order:** Switched Blazor stylesheets from `@layer a2ui, a2ui.composer;` (where `a2ui.composer` was nested inside `a2ui` and always beaten by parent `@layer a2ui`) to sibling sublayers `@layer a2ui.base, a2ui.composer;` so `a2ui.composer` reliably overrides `a2ui.base` in both light and dark modes.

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
