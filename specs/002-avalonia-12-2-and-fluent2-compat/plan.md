# Implementation Plan: Avalonia 12.2 Upgrade, Fluent2 Compatibility, and Gallery Theme Toggles

**Branch**: `feat/milestone-002` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-avalonia-12-2-and-fluent2-compat/spec.md`

**Note**: This plan is produced by `/speckit-plan` and feeds `/speckit-tasks`.

## Summary

Upgrade the 6 version-coupled Avalonia packages in `Directory.Packages.props` from `12.1.5` to `12.2.2` and add `Avalonia.Themes.Fluent2` (`12.2.2`) strictly for test and sample projects—keeping `net10.0` / `net10.0-browser` target frameworks exclusively and zero `Avalonia.Themes.*` references on shipped libraries (enforced in `ArchitectureInvariantTests`). Add serialized dual-theme headless tests (`tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs`) exercising all 18 Basic Catalog `v1` controls across `{FluentTheme, Fluent2Theme} × {Light, Dark}` plus consumer overrides and `A2UiAvaloniaOptions.UseDefaultStyles = false`, adding minimal fallback brushes in `A2UiDefaultStyles.axaml` only when an upstream `12.2.2` defect is reproduced. Evaluate each of the 3 Avalonia sample hosts independently on `<Fluent2Theme/>` with isolated per-sample fallback to `<FluentTheme/>` if blocked (Clarification Q1). Add binary runtime Light/Dark toggles starting in `Light` mode to both `A2Ui.Avalonia.Gallery` (`ThemeDictionaries` + `GalleryViewModel.ToggleThemeCommand`) and `A2Ui.Blazor.Gallery` (in-memory per page session resetting to `Light` on route change/reload, CSP-safe external ES module `gallery-theme.js` syncing `<html data-a2ui-theme="...">`, dark-mode chrome CSS). Finalize `0.5.0` release preparation in `Directory.Build.props`, `CHANGELOG.md`, `README.md`, `AGENTS.md`, and `docs/theming.md` while keeping the 3 preview Composer packages outside `lock-step:a2ui` at `0.1.0-preview.1`.

## Technical Context

**Language/Version**: C# 14 on .NET 11 SDK (`11.0.101`, `rollForward: latestMinor` via `global.json`), targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`)

**Primary Dependencies**: Avalonia `12.2.2` (`Avalonia`, `Avalonia.Browser`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, `Avalonia.Headless.XUnit`, plus new test/sample-only `Avalonia.Themes.Fluent2` `12.2.2`), `AvaloniaUI.DiagnosticsSupport` `2.2.3` (Debug sample builds), ASP.NET Core Blazor `10.0.16`, `CommunityToolkit.Mvvm` `8.4.2`

**Storage**: N/A (in-memory gallery toggle state; no browser storage or persistence)

**Testing**: xUnit v3 (`3.2.2`) on Microsoft Testing Platform (MTP), `Avalonia.Headless.XUnit` (`12.2.2`), bUnit (`2.15.2`), Playwright (`1.66.1`), `Deque.AxeCore.Playwright` (`4.14.0`)

**Target Platform**: Cross-platform desktop (`net10.0`) and browser/WebAssembly (`net10.0`, `net10.0-browser`)

**Project Type**: Multi-renderer .NET UI SDK + desktop/web/WASM sample hosts + release packaging

**Performance Goals**: Trimmed `A2Ui.Avalonia.Composer.Host` first-load compressed size stays below `5,423,711` bytes (`AvaloniaWasmComposerHostE2eTests.CompressedBudgetBytes`); zero extra runtime network fetches for gallery theme toggling

**Constraints**: Strict Blazor CSP (`style-src 'self'` without `'unsafe-inline'`, `script-src 'self' 'wasm-unsafe-eval'`, zero `MarkupString`, zero inline `style="..."`, zero inline `<script>`), `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 `src/` libraries, `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, zero `#if BROWSER` in shared rendering, zero `AgUi.Protocol` in renderers, zero `Avalonia.Themes.*` in shipped libraries, `net10.0` / `net10.0-browser` TFMs only, `A2UiRowPanel` and Composer bridge protocol unchanged

**Scale/Scope**: 6 upgraded + 1 added Avalonia package entries; 18 Basic Catalog `v1` controls × 2 themes × 2 variants; 3 Avalonia sample hosts evaluated; 2 galleries with 79 golden examples each; 5 `lock-step:a2ui` packages bumped to `0.5.0` (3 preview Composer packages untouched at `0.1.0-preview.1`)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Pre-Design (Phase 0) | Post-Design (Phase 1) | Verification |
|-----------|----------------------|-----------------------|--------------|
| **I. Upstream Protocol Authority** | PASS — zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; `danger` explicitly labeled local extension | PASS — dual-theme matrix cites exact 18 Basic Catalog `v1` components and separates upstream `Button.variant` from local `danger` | Diff check & contract/conformance suites |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS — `net10.0` / `net10.0-browser` only, zero `#if BROWSER`, zero `AgUi.Protocol` in renderers, zero `Avalonia.Themes.*` in shipped libraries | PASS — `ArchitectureInvariantTests` extended with `ProjectFiles_AvaloniaLibraries_DoNotReferenceAvaloniaThemes`; full-trimmed WASM publish checked | `ArchitectureInvariantTests.cs` + `tools/verify.ps1 -Wasm` |
| **III. Test-First & Cross-Renderer Verification** | PASS — dual-theme headless tests + gallery E2E tests + WASM E2E tests across all tiers | PASS — serialized `DualThemeCompatibilityTests` covers 18/18 × 2 themes × 2 variants; `A2Ui.Blazor.E2E.Tests` covers `/server`, `/wasm`, `/auto` Light/Dark + AxeCore | `tools/verify.ps1 -E2E -Wasm` / `tools/verify.sh --e2e --wasm` |
| **IV. Security, Strict CSP & Input Safety** | PASS — external ES module `gallery-theme.js` only; zero inline scripts/styles, zero `MarkupString`, zero `localStorage` | PASS — CSP header unchanged; `setGalleryTheme` normalizes input to `"light"`/`"dark"`; verified by Playwright CSP violation listener | `CspAndAccessibilityAxeE2eTests` + `ArchitectureInvariantTests.cs` |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS — no speculative fallback brushes, no `FlexPanel` rewrite, no copied upstream templates, `lock-step:a2ui` (`0.5.0`) vs. preview Composer (`0.1.0-preview.1`) preserved | PASS — minimal targeted changes only; per-sample fallback policy avoids fragile local template forks | `cupid` `guard`/`review` + `ArchitectureInvariantTests.cs` |
| **VI. Observability & Public API Hygiene** | PASS — no new runtime telemetry required; XML docs/formatting/analyzer warnings remain zero | PASS — `GalleryViewModel` / `GalleryWorkspace` are sample apps; no unrequested public library APIs added | `dotnet format --verify-no-changes` + Release build |

All 6 principles pass pre-design and post-design with zero violations.

## Project Structure

### Documentation (this feature)

```text
specs/002-avalonia-12-2-and-fluent2-compat/
├── plan.md                                      # This file (/speckit-plan output)
├── spec.md                                      # Feature specification (clarified)
├── research.md                                  # Phase 0 design decisions
├── data-model.md                                # Phase 1 entities & state transitions
├── quickstart.md                                # Phase 1 validation guide
├── checklists/
│   └── requirements.md                          # Spec quality checklist (16/16 passing)
└── contracts/
    ├── package-and-theme-boundaries.md          # CPM 12.2.2 pins, library theme bans & 0.5.0 train
    ├── dual-theme-and-sample-gate.md            # Dual-theme matrix, fallback gate & sample checklist
    └── gallery-theme-toggle-contract.md         # Avalonia & Blazor gallery Light/Dark toggle contract
```

### Source Code (repository root)

```text
Directory.Packages.props                         # [MODIFIED] Bump 6 Avalonia pkgs 12.1.5→12.2.2; add Avalonia.Themes.Fluent2 12.2.2
Directory.Build.props                            # [MODIFIED] Bump <VersionPrefix> 0.4.0→0.5.0

src/
└── A2Ui.Avalonia/
    └── Themes/
        └── A2UiDefaultStyles.axaml              # [CONDITIONAL] Minimal fallback brush only if reproduced under Fluent2Theme

samples/
├── A2Ui.Avalonia.Gallery/
│   ├── A2Ui.Avalonia.Gallery.csproj             # [MODIFIED] Evaluate Avalonia.Themes.Fluent2 (fallback to Fluent if blocked)
│   ├── App.axaml                                # [MODIFIED] RequestedThemeVariant="Light", merge GalleryThemeResources, Fluent2/fallback
│   ├── Themes/
│   │   ├── GalleryThemeResources.axaml          # [NEW] Light/Dark ThemeDictionaries for 9 Gallery* shell brushes
│   │   └── GalleryThemeResources.axaml.cs       # [NEW] AvaloniaXamlLoader.Load(this)
│   ├── ViewModels/GalleryViewModel.cs           # [MODIFIED] IsDarkTheme, ThemeToggleLabel, ActiveThemeVariant, ToggleThemeCommand
│   └── Views/
│       ├── GalleryWindow.axaml                  # [MODIFIED] Header Light/Dark toggle button
│       └── GalleryWindow.axaml.cs               # [MODIFIED] Sync RequestedThemeVariant on Window & Application.Current
├── A2Ui.Avalonia.Shell/
│   ├── A2Ui.Avalonia.Shell.csproj               # [MODIFIED] Evaluate Avalonia.Themes.Fluent2 (fallback to Fluent if blocked)
│   └── App.axaml                                # [MODIFIED] Adopt Fluent2Theme or document fallback upstream issue URL
├── A2Ui.Avalonia.Composer.Host/
│   ├── A2Ui.Avalonia.Composer.Host.csproj       # [MODIFIED] Evaluate Avalonia.Themes.Fluent2 (fallback to Fluent if blocked)
│   └── App.cs                                   # [MODIFIED] Adopt Fluent2Theme or document fallback upstream issue URL
├── A2Ui.Blazor.Gallery/
│   ├── Components/App.razor                     # [MODIFIED] <html lang="en" data-a2ui-theme="light">
│   └── wwwroot/
│       ├── js/gallery-theme.js                  # [NEW] Minimal CSP-safe ES module exporting setGalleryTheme(theme)
│       └── css/gallery.css                      # [MODIFIED] Add dark-mode chrome rules for data-a2ui-theme="dark"
└── A2Ui.Blazor.Gallery.Client/
    └── Components/GalleryWorkspace.razor        # [MODIFIED] Binary Light/Dark toggle, in-memory state, firstRender reset, IAsyncDisposable

tests/
├── A2Ui.Core.Tests/
│   └── ArchitectureInvariantTests.cs            # [MODIFIED] Assert zero Avalonia.Themes.* in shipped Avalonia libraries
├── A2Ui.Avalonia.Tests/
│   ├── A2Ui.Avalonia.Tests.csproj               # [MODIFIED] Add Avalonia.Themes.Fluent2 PackageReference
│   ├── Themes/DualThemeCompatibilityTests.cs    # [NEW] Non-parallel 18/18 × {FluentTheme, Fluent2Theme} × {Light, Dark} suite
│   └── GalleryParityTests.cs                    # [MODIFIED] Verify Gallery Light default, toggle to Dark/Light, shell & surface brushes
└── A2Ui.Blazor.E2E.Tests/Suites/
    ├── RenderModeAndHydrationE2eTests.cs        # [MODIFIED] Assert Light default, toggle Dark, route/reload reset across /server,/wasm,/auto
    └── CspAndAccessibilityAxeE2eTests.cs        # [MODIFIED] AxeCore WCAG 2.2 AA & CSP audit for Gallery Light and Dark modes

CHANGELOG.md                                     # [MODIFIED] Finalize ## [0.5.0] combining Milestones 1 and 2 + sample outcomes
README.md                                        # [MODIFIED] Update active Avalonia 12.1.5 refs (lines 5, 13, 109) to 12.2.2
AGENTS.md                                        # [MODIFIED] Update active Avalonia 12.1.5 ref (line 38) to 12.2.2
docs/theming.md                                  # [MODIFIED] Note Fluent2Theme compatibility alongside FluentTheme
```

**Structure Decision**: Reuse the repository's existing layout (`src/`, `samples/`, `tests/`, `docs/`), adding four small files (`tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs`, `samples/A2Ui.Avalonia.Gallery/Themes/GalleryThemeResources.axaml` + `.axaml.cs`, and `samples/A2Ui.Blazor.Gallery/wwwroot/js/gallery-theme.js`). No new projects or solution changes are required.

## Complexity Tracking

No Constitution Check violations requiring justification.
