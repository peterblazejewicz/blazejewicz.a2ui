# Research: Theming Parity, Token-Driven Tests, and Cached Visual Diff

**Feature**: `008-theming-parity-and-visual-diff` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

All decisions below are grounded in verified repository state (`Avalonia` `12.2.2`, `net10.0` LTS, `.NET 11.0.101` SDK, `xUnit v3` `3.2.2` on MTP, `SkiaSharp` `3.119.4`, `Microsoft.Playwright` `1.66.1`, `Deque.AxeCore.Playwright` `4.14.0`).

---

## R1 — Avalonia `x:Double` → `Thickness` Token Binding (`A2UiSpacing`)

- **Decision**: Introduce an internal attached-property helper `Blazejewicz.A2Ui.Avalonia.Themes.A2UiSpacing` in `src/A2Ui.Avalonia/Themes/A2UiSpacing.cs` exposing three `StyledProperty<double>` attached properties (`UniformPadding`, `VerticalMargin`, `HorizontalMargin`) whose change callbacks call `AvaloniaObject.SetValue(prop, value, BindingPriority.Style)` (`new Thickness(v)`, `new Thickness(0, v)`, `new Thickness(v, 0)`) and clear when `double.IsNaN(v)`. Remove hardcoded local C# `Spacing` / `Margin` / `Padding` assignments in catalog entries where they shadow style setters, replacing them with style classes in `A2UiDefaultStyles.axaml` and `A2UiComposerStyles.axaml`. Preserve `InteractiveCatalogEntries.cs:79` (`Spacing = 6` on the v0.9 `ordered`/`unordered` list marker row, asserted by `LayoutCatalogEntryTests.cs:511, 518`).
- **Rationale**:
  - In Avalonia `12.2.2`, `ResourceNodeExtensions.GetResourceObservable` does not exist (`Avalonia.Base.xml` only exposes `FindResource`, `TryFindResource`, `TryGetResource`, and `StyledElement.ResourcesChanged`), and `{DynamicResource}` does not auto-convert a boxed `x:Double` resource to `Thickness`.
  - Local C# assignments (`StackPanel.Spacing = 8`, `Separator.Margin = new Thickness(0, 4)`) run at `BindingPriority.LocalValue` and override style setters (`BindingPriority.Style`), so they must be replaced with classes for live theme switching to work.
  - Using `A2UiSpacing` keeps direct `{DynamicResource A2UiSpaceXs}`, `{DynamicResource A2UiSpaceL}`, and `{DynamicResource A2UiControlDividerSpacing}` references in `.axaml`, reacts automatically to `UseComposerTheme` toggling, `surface.Resources[...]` overrides, and `UseDefaultStyles = false`, leaks zero event subscriptions, keeps the exact 70 emitted Avalonia resource keys, and makes every key statically scannable in `.axaml` for the Tier 0 unused-token invariant.
- **Alternatives considered**:
  - *Emit duplicate `Thickness` tokens from `TokenEmitters.cs`*: Inflates the generated key count beyond 70 and drifts from the 1:1 DTCG token-to-resource contract.
  - *Read `TryFindResource` once in C# catalog entries*: Does not react dynamically when `UseComposerTheme` or `surface.Resources` changes after control creation.
  - *Subscribe to `StyledElement.ResourcesChanged` in every catalog entry*: Boilerplate per control and prone to subscription leaks if controls detach/reattach.

---

## R2 — Omitting `font.lineHeight.*` from Avalonia XAML (`TokenEmitters.EmitAvalonia`)

- **Decision**: Add `s_avaloniaOmittedPaths = new HashSet<string>(StringComparer.Ordinal) { "font.lineHeight.heading", "font.lineHeight.body" }` in `tools/A2Ui.TokenGen/TokenEmitters.cs` and exclude those paths inside `EmitAvalonia` (alongside `compositeAxes`). Keep `TokenParser.ToAvaloniaKey` and `ResolvedToken.AvaloniaKey` unchanged.
- **Rationale**:
  - Per verified `Avalonia.Themes.Fluent2` (`12.2.2`) and `Avalonia.Themes.Fluent` (`12.2.2`) inspection, neither built-in theme defines any `*LineHeight*` resource key; Avalonia `TextBlock.LineHeight` defaults to `double.NaN` (`Auto`, driven by font metrics).
  - Emitting unitless CSS multipliers (`1.25`, `1.5`) as raw `x:Double` risks crushing text to `~1.5px` if accidentally bound to `TextBlock.LineHeight`.
  - Omitting them strictly in `EmitAvalonia` keeps DTCG `2025.10` JSON and Blazor CSS (`--a2ui-font-line-height-heading`, `--a2ui-font-line-height-body`) intact, preserves `DesignTokenTests.cs:165-167` (which asserts `lineHeightHeading.AvaloniaKey == "A2UiFontLineHeightHeading"` on the resolved model without forcing `AvaloniaKey` nullable), reduces `A2UiTokens.axaml` from 72 to **70** unique keys (**60** wired + **10** allowlisted), and reduces `A2UiComposerTokens.axaml` from 46 to **44** unique keys.
- **Alternatives considered**:
  - *Keep emitting `1.25`/`1.5` with warning comment*: Rejected by Clarification Q1 (Option B); leaves the trap resource present in XAML.
  - *Emit `NaN` placeholders in XAML*: Rejected during clarification; silently discards JSON values `1.25`/`1.5` and creates a misleading heading override trap across `Heading1`–`Heading5`.
  - *Compute per-size DIP keys in `TokenEmitters.cs`*: Rejected; introduces synthetic keys not present in the canonical DTCG source.

---

## R3 — `CheckHelper` Validation Callout `Border` Wrapping & Affected Tests

- **Decision**: Update `CheckHelper.AddErrorTextBlocks` (`src/A2Ui.Avalonia/Catalog/Entries/CheckHelper.cs:108-129`) to wrap each failing message `TextBlock` (`TextWrapping = TextWrapping.Wrap`, retaining `ValidationError` / `ValidationWarning` / `ValidationInfo` class) inside a `new Border { Classes = { styleClass }, Child = textBlock }`. Style `Border.ValidationError`, `Border.ValidationWarning`, and `Border.ValidationInfo` in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` using the corresponding `*SurfaceBrush`, `*BorderBrush`, `BorderThickness="{DynamicResource A2UiStrokeWidth}"`, `CornerRadius="{DynamicResource A2UiRadiusControl}"`, and `themes:A2UiSpacing.UniformPadding="{DynamicResource A2UiSpaceXs}"`. Update the 5 verified test files whose direct-child assertions assume `StackPanel.Children[1]` is a bare `TextBlock`:
  1. `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaHeadlessTestDriver.cs:1047` (`ExtractValidationState`)
  2. `tests/A2Ui.Avalonia.Tests/Catalog/CheckHelperTests.cs:85, 156, 179, 200, 209`
  3. `tests/A2Ui.Avalonia.Tests/Catalog/V10ComponentUpdatesTests.cs:427, 449, 471`
  4. `tests/A2Ui.Avalonia.Tests/UpstreamRefinementsAndAdapterConformanceTests.cs:353`
  5. `tests/A2Ui.Avalonia.Tests/Catalog/DateTimeInputCatalogEntryTests.cs:191, 206`
- **Rationale**: Matches Blazor's per-message tinted callout box (`.a2ui-validation-error[data-severity="error"|"warning"|"info"]` in `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css:693-720`), wires all 6 `*SurfaceBrush`/`*BorderBrush` tokens plus `A2UiRadiusControl` and `A2UiSpaceXs`, preserves `TextBlock.Validation*` selectors, and avoids interfering with `AvaloniaHeadlessTestDriver.CollectSnapshots` (which only emits nodes with non-empty `AutomationId`, so validation `Border`s are never misclassified as `Card`).
- **Alternatives considered**:
  - *Single outer `Border` around all messages* or *styling only the invalid input control*: Rejected by Clarification Q2 (Option A); diverges from Blazor's per-message callout design.

---

## R4 — Shared `DesignTokenTestHelper` in `tests/A2Ui.TestHelpers/`

- **Decision**: Add `<ProjectReference Include="../../tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj" />` to `tests/A2Ui.TestHelpers/A2Ui.TestHelpers.csproj` and add `tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj` under `<Folder Name="/tools/">` in `A2Ui.Wasm.slnx` (required because `A2Ui.TestHelpers` is already in `A2Ui.Wasm.slnx:18`). Implement `DesignTokenTestHelper` in `tests/A2Ui.TestHelpers/` using public `TokenParser.ParseFile` / `TokenParser.Resolve` APIs (zero `InternalsVisibleTo` needed on `A2Ui.TokenGen`, zero Avalonia dependency in `A2Ui.TestHelpers`) exposing primitive formatters (`GetHexRgb`, `GetHexArgb`, `GetCssRgb`, `GetCssValue`, `GetDimensionPx`, `GetFontWeight`). Refactor hardcoded Fluent 2 / Composer assertions in:
  - `tests/A2Ui.Core.Tests/DesignTokenTests.cs`
  - `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs`
  - `tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs`
  - `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs`
  Keep synthetic consumer overrides (`#123456`, `#654321`, `rgb(18, 52, 86)`, `12`, `14`), structural chrome (`ModalClose`, `Brushes.Transparent`, `CornerRadius(0)`), synthetic formatter tests (`EmitArtifacts_RemConversionAndSingleAxisAndEqualAxisCompositePadding_MatchContract`), and the 80-pair `DesignTokenContrastTests` intact.
- **Rationale**: Reuses the existing `TokenParser` (zero duplicated DTCG alias resolution) and shares one helper across all test projects already referencing `A2Ui.TestHelpers` (`A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.E2E.Tests`). Formatting expected strings independently from raw `ColorValue`/`DimensionValue`/`FontWeightValue` records avoids tautological reuse of `TokenEmitters`' private formatters in `DesignTokenTests`. Also note `A2UiComposerStyles.axaml:19` previously hardcoded `Padding="16"` — switching it to `themes:A2UiSpacing.UniformPadding="{DynamicResource A2UiSpaceL}"` lets `DefaultStylesTests.cs:129` derive `16` from `space.l` too.
- **Alternatives considered**:
  - *Duplicate JSON parsing inside each test project*: Violates DRY and risks divergence in alias/mode resolution.
  - *Add `InternalsVisibleTo` for every test project on `A2Ui.TokenGen`*: Unnecessary because `TokenParser.ParseFile`, `TokenParser.Resolve`, and value records are already `public`.

---

## R5 — `tools/A2Ui.TokenGen --watch` Design

- **Decision**: Add `--watch` to `tools/A2Ui.TokenGen/Program.cs`:
  - Reject `--check` + `--watch` together (exit `1` with stderr message).
  - Extract `WriteArtifacts(string repoRoot, IReadOnlyList<GeneratedArtifact> artifacts)` for shared atomic write-temp-then-`File.Move(..., overwrite: true)` behavior.
  - Expose `internal static int RunWatch(string repoRoot, CancellationToken cancellationToken, TimeSpan? debounce = null, TextWriter? stdout = null, TextWriter? stderr = null)` (using existing `<InternalsVisibleTo Include="A2Ui.Core.Tests" />`) so unit tests can drive `--watch` deterministically.
  - Wire `Console.CancelKeyPress` to cancel the token and exit `0`.
  - Perform an initial generation pass; if invalid JSON, log to stderr and keep watching.
  - Watch `Path.Combine(repoRoot, "tokens")` with `FileSystemWatcher` subscribed to `Changed`, `Created`, and `Renamed` (matching `e.Name` case-insensitively against `fluent2.tokens.json` and `composer.tokens.json` without a brittle `Filter` that misses editor temp-file renames), ~150 ms debounce, short `IOException` retry (3 × 30 ms) for transient Windows locks, and per-pass exception handling (`InvalidOperationException`, `JsonException`, `IOException`, `UnauthorizedAccessException`) so invalid/half-written JSON leaves previous valid artifacts untouched and zero `.tmp` files.
- **Rationale**: Explicit CLI watch mode supports smooth token iteration without introducing MSBuild `BeforeTargets` mutations that break incremental/parallel builds and `.githooks/pre-commit`.
- **Alternatives considered**:
  - *MSBuild `BeforeTargets` auto-regeneration*: Rejected by spec and constitution (mutates checked-in `src/` files during builds).
  - *Polling loop*: Higher idle CPU and slower feedback than `FileSystemWatcher` with debounce.

---

## R6 — Isolated `tests/A2Ui.Avalonia.VisualTests/`, CPM Skia Packages & MTP Filter

- **Decision**:
  - Add three exact CPM entries in `Directory.Packages.props` (matching `tests/A2Ui.Avalonia.Tests/obj/project.assets.json` transitive resolution of `Avalonia.Skia 12.2.2`):
    - `Avalonia.Skia` `12.2.2`
    - `SkiaSharp` `3.119.4`
    - `SkiaSharp.NativeAssets.Linux` `3.119.4`
    (`Avalonia.Fonts.Inter` `12.2.2` is already declared in `Directory.Packages.props:18`.)
  - Create non-packable `tests/A2Ui.Avalonia.VisualTests/A2Ui.Avalonia.VisualTests.csproj` (`net10.0`, `OutputType=Exe`, `IsPackable=false`, `IsTestProject=true`, MTP runner settings matching `A2Ui.Avalonia.Tests`, references `A2Ui.Avalonia`, `A2Ui.Gallery.Shared`, `A2Ui.TestHelpers`, `Avalonia.Skia`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, `Avalonia.Themes.Fluent2`, `Avalonia.Headless.XUnit`, `xunit.v3`). Add it to `A2Ui.slnx` only (not `A2Ui.Wasm.slnx`).
  - Configure `VisualTestApp` with `.UseSkia()`, `new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }`, and `.WithInterFont()`.
  - Move `AvaloniaSkiaFrameSmokeTests.cs` from `tests/A2Ui.Avalonia.Tests/E2E/` to `tests/A2Ui.Avalonia.VisualTests/`, retag `[Trait("Category", "NightlySkia")]` → `[Trait("Category", "Visual")]`, and assert non-null, non-blank rendered frames (`0` skipped tests). Retain `UseHeadlessDrawing = true` in `tests/A2Ui.Avalonia.Tests/TestApp.cs`.
  - Update Tier 0/1 MTP filter in `tools/verify.ps1`, `tools/verify.sh`, `.github/workflows/ci.yml:36`, and `AGENTS.md` to repeat `--filter-not-trait` (verified AND semantics on xUnit v3 MTP v1 `3.2.2`):
    `--filter-not-trait Category=E2E --filter-not-trait Category=Visual --ignore-exit-code 8`
  - Add `-Visual` / `--visual` switch to `tools/verify.ps1` / `tools/verify.sh` executing `tests/A2Ui.Avalonia.VisualTests/` (`--filter-trait Category=Visual`), and add a lightweight path-filtered `tier2-avalonia-visual` job in `.github/workflows/ci.yml` running on `push` to `main` and PRs touching `src/`, `tokens/`, `tests/`, or `tools/A2Ui.TokenGen/`.
- **Rationale**: Keeps `tests/A2Ui.Avalonia.Tests/` fast with `UseHeadlessDrawing = true` and zero assembly-level `AvaloniaTestApplication` conflict (`AvaloniaTestIsolationLevel.PerAssembly` allows only one `AvaloniaTestApplication` per test assembly). Pinning `SkiaSharp.NativeAssets.Linux 3.119.4` prevents `DllNotFoundException: libSkiaSharp` on Linux CI for standalone `tools/A2Ui.VisualDiff` (since `SkiaSharp 3.119.4` directly pulls only Win32 and macOS native assets; Linux assets normally arrive only transitively through `Avalonia.Skia`).
- **Alternatives considered**:
  - *Enable `.UseSkia()` in `tests/A2Ui.Avalonia.Tests/TestApp.cs`*: Slows down every Tier 1 Avalonia unit test.
  - *Use `Category=NightlySkia`*: Does not match spec `Category=Visual` convention and leaves the CI job unaligned.

---

## R7 — Expanded Blazor AxeCore & Deterministic Theme Showcase Matrix Capture

- **Decision**:
  - Place shared Theme Showcase Matrix definitions in `samples/A2Ui.Gallery.Shared/VisualShowcase/ThemeShowcaseMatrix.cs` reusing `GalleryKitchenSink.CreateBasicCatalogMessages()` (`kitchen-sink`) plus three deterministic focused payloads (`nested-cards`, `button-variants`, `validation-callouts`).
  - Expand `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` with:
    1. `AxeWcag22Aa_ComposerOverlay_NestedCardsButtonsAndValidation_HasNoViolationsAsync` (`light` and `dark`, loading `a2ui-composer.css`, asserting 0 CSP violations BEFORE `RunWcag22AaScanAsync`, asserting token-derived colors via `DesignTokenTestHelper`).
    2. `AxeWcag22Aa_InteractiveStates_TabsModalChipsAndValidation_HasNoViolationsAsync` (matrix over `("fluent2"|"composer") × ("light"|"dark")`, switching tabs, toggling ChoicePicker chips so both `aria-pressed="true"` and `"false"` are visible, showing error/warning/info validation callouts, scanning initial state, then opening `<dialog class="a2ui-modal">` and scanning open-modal state; CSP asserted before AxeCore).
  - Add gated screenshot capture tests pinned to `[Trait("Category", "Visual")]` + `[Trait("Layer", "VisualCapture")]` (and **no** `Category=E2E`), triggered only when `A2UI_VISUAL_CAPTURE_DIR` is set (returning cleanly / skipped when unset so `tools/verify -Visual` never writes PNGs, while Tier 0/1 excludes `Category=Visual` and Tier 2 Blazor E2E selects only `Category=E2E`; `tools/visual-diff` invokes `--filter-trait Layer=VisualCapture`):
    - Avalonia (`tests/A2Ui.Avalonia.VisualTests/`): renders all 4 scenarios × `{fluent, fluent2}` × `{fluent2, composer}` × `{light, dark}` = **32 PNGs** using `CaptureRenderedFrame()` (encoded to PNG via `SkiaSharp` / `SKBitmap.Encode` or `WriteableBitmap.Save`).
    - Blazor (`tests/A2Ui.Blazor.E2E.Tests/`): mounts each of the 4 payloads **once** on `/test-harness/{sessionId}` and captures all 4 preset/mode cells in one navigation (`fluent2-light` → `fluent2-dark` → load `a2ui-composer.css` → `composer-dark` → `composer-light`) = **16 PNGs**. Pins `ViewportSize` (`1024×900`), `DeviceScaleFactor = 1`, `ReducedMotion = ReducedMotion.Reduce`, `Animations = ScreenshotAnimations.Disabled`, awaits `document.fonts.ready` + `WaitForRenderSettleAsync`, intercepts `https://example.com/**` via `page.RouteAsync` (so `GalleryKitchenSink.SampleVideoUrl` never hits the network), and screenshots `.a2ui-surface` (excluding `gallery.css` body slate background).
- **Rationale**: Single source of truth in `A2Ui.Gallery.Shared` guarantees both renderers showcase identical A2UI payloads. One-navigation 4-cell capture in Blazor eliminates 12 redundant SignalR circuit handshakes, keeping warm-cache repeat diffs under the `<= 15 s` target.
- **Alternatives considered**:
  - *Capture `/server` gallery page*: Includes sidebar/chrome noise and `gallery.css` slate canvas background.
  - *Run capture inside normal CI E2E assertions*: Wastes time and produces unwanted disk writes outside visual-diff runs.

---

## R8 — Pure `.NET` `tools/A2Ui.VisualDiff/`, Warm Worktree Wrapper Scripts & `0.7.0` Release

- **Decision**:
  - Add non-packable `tools/A2Ui.VisualDiff/A2Ui.VisualDiff.csproj` (`net10.0`, `OutputType=Exe`, `IsPackable=false`, added to `A2Ui.slnx`, references `SkiaSharp` and `SkiaSharp.NativeAssets.Linux`, `<InternalsVisibleTo Include="A2Ui.Avalonia.VisualTests" />`). Implements:
    - Exact per-pixel RGBA comparison (dimension mismatch marks entire overlapping+delta region changed and flags mismatch in report).
    - Heatmap PNG generation (dimmed grayscale baseline + bright magenta/red changed pixels).
    - Self-contained single-file HTML report embedding `before`, `after`, and `heatmap` PNGs as base64 `data:image/png;base64,...` URIs alongside `% changed pixels`, dimensions, and summary totals.
    - Exit codes: `0` on successful report generation (even with diffs `> 0%`), `1` when `--fail-on-diff` is set and any scenario has `ChangedPixels > 0`, `2` on invalid CLI args or 0 matched scenarios.
  - Add `tools/visual-diff.ps1` and `tools/visual-diff.sh`:
    - Gitignore `/.visual-cache/` in `.gitignore`.
    - Cache base PNGs under `.visual-cache/<baseSha7>/<renderer>/` with a `.complete` marker file.
    - Reuse a single warm worktree at `.visual-cache/worktree/` detached at `<baseSha>` (skipping worktree rebuild entirely on warm cache hits!). Build with `--disable-build-servers` / `/nr:false` (MSBuild node reuse off) to prevent Windows `VBCSCompiler` file-lock errors.
    - Auto-scope `--renderer` from `git diff --name-only <base>` when omitted (`avalonia` only if only Avalonia files changed, `blazor` only if only Blazor files changed, `all` for shared tokens/core/gallery/unknown).
    - Pass `--filter` (`A2UI_VISUAL_FILTER`) through to both capture runners and `A2Ui.VisualDiff` (failing fast if 0 scenarios match).
  - Add manual-only `.github/workflows/visual-diff.yml` (`on: workflow_dispatch` with optional `base_ref`, `renderer`, and `filter` inputs) installing Playwright Chromium, running `tools/visual-diff.sh`, and uploading the HTML report artifact (never gating PRs).
  - Advance `<VersionPrefix>` in `Directory.Build.props:10` from `0.6.0` to `0.7.0` (verified already dynamic across `tools/pack.{ps1,sh}`, `tools/assemble-pages.{ps1,sh}`, and `GitHubPagesStaticSiteE2eTests.cs`), keeping `A2Ui.Composer*` at `0.2.0-preview.1`, and updating `README.md:11-13`, `docs/getting-started.md:11-13`, `docs/theming.md`, `AGENTS.md`, and `CHANGELOG.md` (finalizing `0.7.0`).
- **Rationale**: Reusing `SkiaSharp` (`3.119.4`, already required transitively by `Avalonia.Skia 12.2.2`) delivers a pure `.NET`, zero-npm PNG diff & HTML report tool matching Clarification Q3 (Option A). Warm-cache skip of base-worktree builds makes repeat single-renderer diffs fast (`<= 15 s`).
- **Alternatives considered**:
  - *Node.js `pixelmatch`/`pngjs`*: Rejected by Clarification Q3 (Option A); adds npm dependencies to a pure `.NET` tool.
  - *Custom zero-dependency BCL PNG codec (`ZLibStream` + CRC32 + scanline filters)*: More error-prone code than reusing `SkiaSharp`, which is already in the dependency graph for `Avalonia.Skia`.
  - *Committed golden PNG baselines in git*: Rejected by roadmap and spec (binary bloat, cross-OS AA flakes).
