# Research: Avalonia 12.2 Upgrade, Fluent2 Compatibility, and Gallery Theme Toggles

**Feature**: `002-avalonia-12-2-and-fluent2-compat`  
**Date**: 2026-12-27  
**Spec**: [spec.md](spec.md)

All technical unknowns from `Technical Context` are resolved below against live NuGet metadata and verified repository files.

---

## 1. Avalonia `12.2.2` Lock-Step Version Pin & Package Boundaries

- **Decision**: Upgrade all 6 existing version-coupled Avalonia packages in `Directory.Packages.props` (`Avalonia`, `Avalonia.Browser`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, `Avalonia.Headless.XUnit`) from `12.1.5` to `12.2.2`, and add `Avalonia.Themes.Fluent2` at `12.2.2` exclusively for test and sample projects. Keep `AvaloniaUI.DiagnosticsSupport` at `2.2.3`. Keep `net10.0` across `A2Ui.slnx` and `net10.0-browser` on `samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj`. Add an invariant assertion `ProjectFiles_AvaloniaLibraries_DoNotReferenceAvaloniaThemes` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.
- **Rationale**: Live `dotnet package search --exact-match` checks against `nuget.org` confirmed `12.2.2` is the latest stable `12.2.x` patch for `Avalonia`, `Avalonia.Browser`, `Avalonia.Headless.XUnit`, and `Avalonia.Themes.Fluent2` (with `12.2.0` and `12.2.1` earlier), and `2.2.3` is the latest stable `AvaloniaUI.DiagnosticsSupport`. Keeping `net10.0` / `net10.0-browser` avoids requiring the `.NET 11` runtime for downstream consumers while building under the pinned `.NET 11.0.101` SDK (`global.json`). Asserting zero `Avalonia.Themes.*` references in `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` and `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj` prevents accidental regression of host-owned theme choice.
- **Alternatives considered**:
  - *Adopting `12.2.0` or `12.2.1`*: Rejected because `12.2.2` includes the latest upstream `12.2.x` fixes while staying on the same minor line.
  - *Multi-targeting `net11.0` / `net11.0-browser1.0`*: Rejected because `AGENTS.md` and the constitution mandate `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`) exclusively with no `.NET 11`-only runtime APIs.
  - *Referencing `Avalonia.Themes.Fluent2` directly from `Blazejewicz.A2Ui.Avalonia`*: Rejected because it would force a theme package onto consumers who use `<FluentTheme/>` or custom themes.
- **Assumptions requiring implementation verification**:
  - *Platform assumption*: Published Avalonia `12.2.2` packages (`net10.0` / `net10.0-browser1.0`) restore, compile, trim, and run cleanly under `.NET 11.0.101` SDK outputting `net10.0` / `net10.0-browser`. *Verified by*: `tools/verify.ps1 -Wasm` / `tools/verify.sh --wasm` and `tests/A2Ui.Wasm.E2E.Tests/`.
  - *Platform assumption*: `AvaloniaUI.DiagnosticsSupport` `2.2.3` remains compatible with Avalonia `12.2.2` in Debug builds of `A2Ui.Avalonia.Gallery` and `A2Ui.Avalonia.Shell`. *Verified by*: Debug build of both sample projects during implementation.

---

## 2. Dual-Theme Headless Test Isolation (`PerAssembly`)

- **Decision**: Keep `tests/A2Ui.Avalonia.Tests/TestApp.cs` unchanged (`[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]` with `new FluentTheme()` in `TestApp.Styles`) for existing test classes. Add a dedicated `tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs` (placed in a non-parallel xUnit collection) that temporarily swaps `FluentTheme` for `Fluent2Theme` inside `Application.Current.Styles` within a strict `try`/`finally` block (restoring the original styles and `RequestedThemeVariant` unconditionally in `finally`). Exercise all 18 Basic Catalog `v1` controls (highlighting `Tabs`/`TabItem`, `TextField`/`TextBox`, `Card` including 2- and 3-level nested cards, `Divider`, `Modal`, and `Button` variants `default`, `primary`, `borderless`, plus local renderer styling extension `danger`), consumer resource overrides, and `A2UiAvaloniaOptions.UseDefaultStyles = false` across `{FluentTheme, Fluent2Theme} × {Light, Dark}`.
- **Rationale**: In Avalonia, attaching `Fluent2Theme` only to a child `Window.Styles` while `FluentTheme` remains in `Application.Current.Styles` causes both theme dictionaries to merge, masking missing-brush defects that only happen when a host uses `<Fluent2Theme/>` alone. Swapping `Application.Current.Styles` inside a serialized `try`/`finally` accurately models a real `<Fluent2Theme/>`-only host without forcing a separate test project or breaking `TestApp` assumptions for existing tests.
- **Alternatives considered**:
  - *Attaching `Fluent2Theme` on `Window.Styles` only*: Rejected because `FluentTheme` resources in `Application.Current.Styles` would fill gaps and produce false positives.
  - *Replacing `TestApp.Styles` globally with `Fluent2Theme`*: Rejected because existing tests must continue verifying `<FluentTheme/>` compatibility and Milestone 2 requires dual-theme coverage of both.
  - *Creating a second headless test project*: Rejected as unnecessary solution complexity (Constitution Principle V).
- **Assumptions requiring implementation verification**:
  - *Runtime assumption*: `Avalonia.Themes.Fluent2` `12.2.2` loads and swaps cleanly inside `Avalonia.Headless.XUnit` `12.2.2` under `AvaloniaTestIsolationLevel.PerAssembly` without leaking theme state across tests. *Verified by*: `tests/A2Ui.Avalonia.Tests/` execution in Tier 0/1 verification.

---

## 3. Minimal Fallback Brush Policy (`A2UiDefaultStyles.axaml`)

- **Decision**: Do not add speculative WinUI 3 fallback brushes preemptively. Add targeted, consumer-overridable fallback brush entries to `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` only if `DualThemeCompatibilityTests` or sample verification reproduces an actual missing brush or broken contrast under Avalonia `12.2.2` + `<Fluent2Theme/>` (such as upstream `#22567`). Never hand-edit generated `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` or `A2UiComposerTokens.axaml`.
- **Rationale**: Constitution Principle V forbids speculative fallback branches for unverified issues, and `A2UiTokens.axaml` is generated deterministically from `tokens/fluent2.tokens.json` (guarded by `tests/A2Ui.Core.Tests/DesignTokenTests.cs` and `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check`). Placing any verified upstream theme-compatibility fallback in `A2UiDefaultStyles.axaml` keeps it overridable by host `ResourceDictionary` entries and preserves `UseDefaultStyles = false` and zero token-generator drift.
- **Alternatives considered**:
  - *Pre-populating guessed WinUI 3 keys (`LayerFillColorAltBrush`, `DividerStrokeColorDefaultBrush`, etc.)*: Rejected as unverified YAGNI bloat.
  - *Editing `tokens/fluent2.tokens.json` for Avalonia-only upstream theme bugs*: Rejected because canonical DTCG tokens represent renderer-neutral semantic tokens, not framework-specific upstream bug workarounds.

---

## 4. Per-Sample `<Fluent2Theme/>` Adoption Gate & WASM Size Budget

- **Decision**: Evaluate each Avalonia sample host independently on `<Fluent2Theme/>`:
  - `samples/A2Ui.Avalonia.Gallery` (`App.axaml` + `A2Ui.Avalonia.Gallery.csproj`)
  - `samples/A2Ui.Avalonia.Shell` (`App.axaml` + `A2Ui.Avalonia.Shell.csproj`)
  - `samples/A2Ui.Avalonia.Composer.Host` (`App.cs` + `A2Ui.Avalonia.Composer.Host.csproj`)
  If an upstream `12.2.2` control-template defect (such as `#22939` or `#23200`) or trimmed WASM failure blocks clean Basic Catalog rendering in a sample, fall back **only that sample** to `<FluentTheme/>` with a documented upstream issue link (Clarification Q1) and keep unaffected samples on `<Fluent2Theme/>`. Measure `A2Ui.Avalonia.Composer.Host` published compressed bytes against the existing budget in `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` (`CompressedBudgetBytes = 5_423_711`, previously measured `4,930,646` bytes + 10% headroom).
- **Rationale**: Each sample hosts different control surfaces (Gallery exercises `ListBox`/`ComboBox`/`GridSplitter` + 79 examples; Shell uses connected A2A layouts; Composer Host uses full-trimmed `net10.0-browser` WASM). Per-sample gating matches Clarification Q1 and avoids copying upstream Avalonia templates into sample apps.
- **Alternatives considered**:
  - *Maintaining local copies of upstream Avalonia `TabItem`/`TextBox` templates*: Rejected per Clarification Q1 due to maintenance fragility.
  - *Holding all three samples on `<FluentTheme/>` if only one hits a defect*: Rejected per Clarification Q1.
- **Assumptions requiring implementation verification**:
  - *Runtime assumption*: Full-trimmed `net10.0-browser` publish (`PublishTrimmed=true`, `TrimMode=full`) of `samples/A2Ui.Avalonia.Composer.Host` with Avalonia `12.2.2` and `<Fluent2Theme/>` completes with zero IL/trimming warnings, retains compiled XAML theme resources, and stays within `CompressedBudgetBytes` (`5_423_711` bytes) in `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs`. *Verified by*: `tools/verify.ps1 -Wasm` / `tools/verify.sh --wasm`.

---

## 5. Avalonia Gallery Runtime Light/Dark Toggle

- **Decision**: Change `samples/A2Ui.Avalonia.Gallery/App.axaml` from `RequestedThemeVariant="Dark"` to `RequestedThemeVariant="Light"` (Clarification Q2). Replace the hardcoded dark-only `Gallery*` brushes (`GalleryBackground`, `GalleryPanel`, `GalleryInspector`, `GalleryAccent`, `GalleryText`, `GallerySubtext`, `GallerySurface`, `GalleryBorder`) and the hardcoded `#0E3856` `ListBoxItem:selected` background with `ResourceDictionary.ThemeDictionaries` containing `x:Key="Light"` and `x:Key="Dark"` entries (adding `GallerySelectedItemBackground`). Add `[ObservableProperty] private bool _isDarkTheme`, computed `ThemeToggleLabel`, and `[RelayCommand] private void ToggleTheme()` to `Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels.GalleryViewModel`. Bind a header toggle button in `samples/A2Ui.Avalonia.Gallery/Views/GalleryWindow.axaml` (keeping `GalleryWindow` syncing `RequestedThemeVariant` on both the window and `Application.Current` when hosted by `App`, so modals/popups also switch variant).
- **Rationale**: Replacing dark-only shell brushes with `ThemeDictionaries` uses Avalonia's native dynamic theme switching so both gallery chrome and the embedded `A2UiSurface` (whose `A2UiTokens` already define `Light` and `Dark` `ThemeDictionaries`) update simultaneously with zero code-behind brush mutation. Starting in `Light` mode matches Clarification Q2 and aligns with `A2Ui.Blazor.Gallery`.
- **Alternatives considered**:
  - *Mutating brush colors imperatively in code-behind*: Rejected because `ThemeDictionaries` is idiomatic Avalonia, handles popups/modals automatically, and is cleanly testable in headless tests.
  - *Keeping `Gallery*` chrome permanently dark while only toggling `A2UiSurface`*: Rejected because `FR-007` and `SC-004` require both gallery chrome and rendered surfaces to remain legible in both modes.

---

## 6. Blazor Gallery Runtime Light/Dark Toggle Under Strict CSP

- **Decision**:
  1. Set `<html lang="en" data-a2ui-theme="light">` in `samples/A2Ui.Blazor.Gallery/Components/App.razor` so SSR/prerender starts deterministically in `Light` mode even if the OS prefers dark mode (Clarification Q2).
  2. Add a minimal standalone CSP-safe ES module `samples/A2Ui.Blazor.Gallery/wwwroot/js/gallery-theme.js` exporting `setGalleryTheme(theme)` which sets `document.documentElement.setAttribute("data-a2ui-theme", theme === "dark" ? "dark" : "light")`. No inline `<script>`, no `eval`, no `localStorage`, no URL query-string state.
  3. In `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor` (implementing `IAsyncDisposable` alongside `IDisposable`, injecting `IJSRuntime`): hold `_isDarkTheme` (`false` by default) in-memory per page session (Clarification Q3), render `data-a2ui-theme="@(_isDarkTheme ? "dark" : "light")"` on `.gallery-shell`, render an accessible binary toggle button (`<button type="button" class="gallery-theme-toggle" aria-pressed="@(_isDarkTheme ? "true" : "false")" @onclick="ToggleThemeAsync">`), call `setGalleryTheme("light")` inside `OnAfterRenderAsync(firstRender: true)` so Enhanced Navigation between `/server`, `/wasm`, and `/auto` resets `<html data-a2ui-theme="light">` deterministically, and dispose the imported `IJSObjectReference` in `DisposeAsync` (swallowing `JSDisconnectedException`).
  4. Update `samples/A2Ui.Blazor.Gallery/wwwroot/css/gallery.css` to add dark-mode rules scoped to `:root[data-a2ui-theme="dark"]` and `.gallery-shell[data-a2ui-theme="dark"]` covering body, header, nav links, mode badge, toggle button, sidebar, filters, example list items (normal/hover/selected), preview header, surface frame, borders, and event log with WCAG 2.2 AA contrast.
- **Rationale**: `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css` targets `:root[data-a2ui-theme="light|dark"]` on `<html>`, which is rendered statically by `App.razor` outside the interactive `GalleryWorkspace` component. Updating `document.documentElement` via an external ES module keeps `style-src 'self'; script-src 'self' 'wasm-unsafe-eval'` strictly intact with zero inline scripts, zero inline styles, and zero `MarkupString`. Calling `setGalleryTheme("light")` on `firstRender` enforces Clarification Q3 even under Blazor Enhanced Navigation where the document element might otherwise retain a stale attribute from the previous route.
- **Alternatives considered**:
  - *Setting `data-a2ui-theme` only on `<div class="gallery-shell">`*: Rejected because `a2ui-tokens.css` scopes token overrides to `:root[data-a2ui-theme="dark"]`, so `A2UiSurface` would stay light unless `<html>` also updates.
  - *Persisting theme in `localStorage` or `?theme=` query parameter*: Rejected by Clarification Q3.
  - *Adding theme-switching helpers to `Blazejewicz.A2Ui.Blazor`'s `wwwroot/js/a2ui-interop.js`*: Rejected because theme state is a host-application concern, not a library responsibility (Constitution Principle V).
- **Assumptions requiring implementation verification**:
  - *Runtime assumption*: Importing `./js/gallery-theme.js` and toggling `data-a2ui-theme` works identically on `/server`, `/wasm`, and `/auto` with zero CSP violations, zero console/page errors, and zero AxeCore WCAG 2.2 AA violations. *Verified by*: `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs`, `RenderModeAndHydrationE2eTests.cs`, and `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.

---

## 7. `0.5.0` Release Train & Documentation Alignment

- **Decision**: Bump `<VersionPrefix>` in `Directory.Build.props` from `0.4.0` to `0.5.0` (advancing all 5 `lock-step:a2ui` packages: `AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`). Leave the 3 preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) at `<VersionPrefix>0.1.0</VersionPrefix>` (`0.1.0-preview.1`) without `<LockStepTrain>`. Finalize `CHANGELOG.md` under `## [0.5.0]` combining Milestones 1 and 2 (including the per-sample `<Fluent2Theme/>` adoption/fallback table). Update active `12.1.5` references in `README.md` (lines 5, 13, 109) and `AGENTS.md` (line 38) to `12.2.2`, and add a short `<Fluent2Theme/>` compatibility note in `docs/theming.md`.
- **Rationale**: Matches `docs/ideas/post-0.4-roadmap-vision.md`, `Directory.Build.targets` lock-step rules, and `FR-010`.
- **Alternatives considered**:
  - *Bumping Composer preview packages alongside `0.5.0`*: Rejected because Constitution Principle V explicitly isolates the preview Composer train (`0.1.0-preview.1`) until Milestone 3 (`0.2.0-preview.1`).
