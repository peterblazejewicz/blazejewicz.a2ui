# Implementation Plan: Composer Gallery Coverage, Component Highlighting, Theme Presets, and Node.js LTS Governance

**Branch**: `feat/milestone-003` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/003-composer-gallery-and-highlight-dx/spec.md`

**Note**: This plan is produced by `/speckit-plan` and feeds `/speckit-tasks`.

## Summary

Elevate `Blazejewicz.A2Ui.Composer*` to `0.2.0-preview.1` (outside `lock-step:a2ui`, leaving `Directory.Build.props` at `0.5.0`) across five cohesive slices: (1) extract a shared, non-mutating `BasicCatalogComposerData` helper in `src/A2Ui.Composer/` covering all 18 Basic Catalog `v1` `ComponentUsages`, 5 curated multi-component `Demos` (retaining `"Interactive Button"` and `"Profile Form"`), and additive custom `@catalogId` merging; (2) default `SupportsHighlight` to `true` inside `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` (keeping bare `A2UiComposerOptions.SupportsHighlight = false`) and wire zero-layout-shift `HIGHLIGHT_COMPONENT` end-to-end in Blazor (strict-CSP CSS `outline` + `::after` `attr(...)` label) and Avalonia (`AdornerLayer.SetAdorner` preserving `host.Content`); (3) add pure-BCL `ComposerThemePreset` / `ComposerThemePresetParser` driving `?preset=fluent2|composer` (defaulting to `fluent2`, orthogonal to `SET_THEME`) via external CSP-safe `preset-init.js` on Blazor and `args[0]` parsing on Avalonia; (4) pin local `nvm` auto-switching DX via root `.nvmrc` (`24`), switch `.github/workflows/composer-nightly.yml` to `node-version-file: .nvmrc` (no `package.json` added in Milestone 3), add an automated Node pin parity test in `ArchitectureInvariantTests.cs`, and publish `docs/composer-dx.md` + updated `docs/theming.md`; (5) update preview `.csproj` versions, `CHANGELOG.md`, `AGENTS.md`, and `README.md` while keeping core `.NET` builds Node-free and both trimmed WASM hosts within existing compressed transfer budgets.

## Technical Context

**Language/Version**: C# 14 on .NET 11 SDK (`11.0.101`, `rollForward: latestMinor` via `global.json`), targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`)

**Primary Dependencies**: Avalonia `12.2.2` (`Avalonia`, `Avalonia.Browser`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent2` sample/test only, `Avalonia.Headless.XUnit`), ASP.NET Core Blazor `10.0.16`, `Microsoft.Extensions.DependencyInjection` / `Options` / `Logging.Abstractions` `10.0.14`; optional Layer 4 Node.js `24` (Maintenance LTS through 2028-04-30, pinned in `tests/composer-pin.json` with `a2ui-project/composer` commit `00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee` and Yarn `4.5.0`)

**Storage**: N/A (in-memory cloned JSON templates and transient highlight state)

**Testing**: xUnit v3 (`3.2.2`) on Microsoft Testing Platform (MTP), `Avalonia.Headless.XUnit` (`12.2.2`), bUnit (`2.15.2`), Playwright (`1.66.1`), optional Layer 4 `tools/verify-real-composer.mjs`

**Target Platform**: Browser WebAssembly (`net10.0`, `net10.0-browser`) plus cross-platform desktop/headless test execution (`net10.0`)

**Project Type**: Preview Composer bridge libraries (`src/A2Ui.Composer*`), standalone WASM hosts (`samples/A2Ui.*.Composer.Host`), CI/tooling, and docs

**Performance Goals**: Trimmed first-load compressed transfer stays below `2,240,049` bytes (`BlazorWasmComposerHostE2eTests.CompressedBudgetBytes`) and `5,423,711` bytes (`AvaloniaWasmComposerHostE2eTests.CompressedBudgetBytes`); zero extra download of `a2ui-composer.css` when `?preset=` defaults to `fluent2`

**Constraints**: Strict Blazor CSP (`default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:`), zero `MarkupString`, zero inline `style="..."`, zero inline `<script>`, `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 `src/` libraries, `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, zero `#if BROWSER` in shared rendering, zero `Avalonia.Themes.*` in shipped Avalonia libraries, custom `a2ui-composer-bridge.js` retained (no npm `a2ui-bridge` bundling), `net10.0` / `net10.0-browser` TFMs only, pure `.NET` core builds/Tier 0–1 tests with zero Node.js dependency, no `package.json` in Milestone 3, no GitHub Pages workflow in Milestone 3

**Scale/Scope**: 18 Basic Catalog `v1` component usages; 5 curated `v1.0` demos; 2 WASM Composer hosts; 3 preview Composer packages bumped `0.1.0-preview.1` → `0.2.0-preview.1` (5 `lock-step:a2ui` packages untouched at `0.5.0`)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Pre-Design (Phase 0) | Post-Design (Phase 1) | Verification |
|---|---|---|---|
| **I. Upstream Protocol Authority** | PASS — zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; all 18 usages and 5 demos conform to `catalogs/basic/v1/catalog.json` | PASS — component keys, properties, and `A2UiProtocol.BasicCatalogIdV10` match read-only Basic Catalog `v1` | `BasicCatalogComposerData` tests + diff check |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS — no new dependencies on renderers, no `#if BROWSER` in shared rendering, `net10.0` / `net10.0-browser` only, zero `Avalonia.Themes.*` on shipped libraries | PASS — highlight & preset logic live purely inside `A2Ui.Composer*` and sample hosts; `AdornerLayer` and `preset-init.js` require zero changes to `A2Ui.Avalonia`/`A2Ui.Blazor` | `ArchitectureInvariantTests.cs` + `tools/verify.ps1 -Wasm` |
| **III. Test-First & Cross-Renderer Verification** | PASS — unit, bUnit, headless Avalonia, Tier 3 WASM E2E, and Layer 4 real Composer verification planned across both renderers | PASS — `quickstart.md` covers pure-.NET Tier 0/1, Tier 3 WASM E2E (18 usages, 5 demos, highlight, preset, CSP, budgets), and Layer 4 `verify-real-composer.mjs` | `tools/verify.ps1 -Wasm` + `tools/verify-real-composer.mjs` |
| **IV. Security, Strict CSP & Input Safety** | PASS — `MediaUrlPolicy`-compliant media, exact JS equality (zero selector injection), escaped plain-text labels, external `preset-init.js`, origin-locked `a2ui-composer-bridge.js` retained | PASS — Blazor highlight uses `outline` + `::after attr(...)` and `a2ui-composer-host.css`; zero `MarkupString`, inline `style=`, or inline `<script>` | `BlazorWasmComposerHostE2eTests` CSP listener + `ArchitectureInvariantTests.cs` |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS — `.nvmrc`-only (no `package.json`), no npm `a2ui-bridge` bundling, no GitHub Pages workflow, `0.2.0-preview.1` isolated from `lock-step:a2ui` (`0.5.0`) | PASS — zero new `.csproj` projects; minimal additive APIs only; `.specify/memory/constitution.md` untouched | `cupid` `guard`/`review` + `ArchitectureInvariantTests.cs` |
| **VI. Observability & Public API Hygiene** | PASS — XML docs, zero compiler/analyzer/format warnings; no high-cardinality metric tags added | PASS — all `[NEW]` public APIs (`BasicCatalogComposerData`, `ComposerThemePreset`, `ComposerThemePresetParser`, `ActiveHighlight`) are clean, trim/AOT-safe, and documented | `dotnet format --verify-no-changes` + Release build |

All 6 principles pass pre-design and post-design with zero violations.

## Project Structure

### Documentation (this feature)

```text
specs/003-composer-gallery-and-highlight-dx/
├── plan.md                                      # This file (/speckit-plan output)
├── spec.md                                      # Feature specification (clarified Q1–Q4)
├── research.md                                  # Phase 0 design decisions (R1–R8)
├── data-model.md                                # Phase 1 entities, rules & transitions
├── quickstart.md                                # Phase 1 runnable validation guide
├── checklists/
│   └── requirements.md                          # Spec quality checklist (16/16 passing)
└── contracts/
    ├── basic-catalog-composer-data-contract.md  # 18 usages, 5 demos, custom merge API
    ├── highlight-and-preset-contract.md         # DI defaults, highlight visuals, ?preset=
    └── node-pin-and-release-contract.md         # .nvmrc, workflow pin, DX docs, 0.2.0-preview.1
```

### Source Code (repository root)

```text
.nvmrc                                           # [NEW] "24\n" for local nvm auto-switching DX
.github/workflows/composer-nightly.yml           # [MODIFIED] setup-node uses node-version-file: .nvmrc

src/
├── A2Ui.Composer/
│   ├── A2Ui.Composer.csproj                     # [MODIFIED] VersionPrefix 0.1.0→0.2.0 (preview.1, no LockStepTrain)
│   ├── BasicCatalogComposerData.cs              # [NEW] 18 usages, 5 demos, Populate & MergeCustomCatalog
│   └── ComposerThemePreset.cs                   # [NEW] ComposerThemePreset + ComposerThemePresetParser
├── A2Ui.Composer.Blazor/
│   ├── A2Ui.Composer.Blazor.csproj              # [MODIFIED] VersionPrefix 0.1.0→0.2.0 (preview.1, no LockStepTrain)
│   ├── DependencyInjection/
│   │   └── A2UiComposerBlazorServiceCollectionExtensions.cs  # [MODIFIED] Default SupportsHighlight = true before configure
│   ├── Components/
│   │   ├── A2UiComposerHost.razor               # [MODIFIED] Host ref + data-a2ui-highlight-* attrs
│   │   └── A2UiComposerHost.razor.cs            # [MODIFIED] Subscribe HighlightRequested; lazy setHighlight interop
│   └── wwwroot/
│       ├── js/a2ui-composer-blazor.js           # [MODIFIED] Add setHighlight(...) with exact attribute matching
│       └── css/a2ui-composer-host.css           # [NEW] Strict-CSP outline + ::after attr(...) highlight label
└── A2Ui.Composer.Avalonia/
    ├── A2Ui.Composer.Avalonia.csproj            # [MODIFIED] VersionPrefix 0.1.0→0.2.0 (preview.1, no LockStepTrain)
    ├── DependencyInjection/
    │   └── A2UiComposerAvaloniaServiceCollectionExtensions.cs # [MODIFIED] Default SupportsHighlight = true before configure
    └── Controls/
        └── A2UiComposerHost.cs                  # [MODIFIED] ActiveHighlight + AdornerLayer highlight & cleanup

samples/
├── A2Ui.Blazor.Composer.Host/
│   ├── ComposerHostCatalogData.cs               # [MODIFIED] Delegate defaults to BasicCatalogComposerData
│   └── wwwroot/
│       ├── index.html                           # [MODIFIED] Load preset-init.js & a2ui-composer-host.css; remove static composer CSS
│       └── js/preset-init.js                    # [NEW] CSP-safe ?preset=fluent2|composer loader + data-a2ui-preset
└── A2Ui.Avalonia.Composer.Host/
    ├── Program.cs                               # [MODIFIED] Delegate to BasicCatalogComposerData; parse ?preset= from args[0]
    └── wwwroot/main.js                          # [MODIFIED] Mirror data-a2ui-preset on <html>

tests/
├── A2Ui.Core.Tests/
│   └── ArchitectureInvariantTests.cs            # [MODIFIED] Add NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows
├── A2Ui.Composer.Tests/
│   ├── BasicCatalogComposerDataTests.cs         # [NEW] 18 usages, 5 demos, MediaUrlPolicy, non-mutating custom merge
│   ├── ComposerThemePresetParserTests.cs        # [NEW] Missing, mixed-case, duplicate, unknown & ?origin= cases
│   ├── ComposerBridgeSessionTests.cs            # [MODIFIED] Assert SupportsHighlight DI defaults (core false, UI true, opt-out)
│   └── ComposerHostIntegrationTests.cs          # [MODIFIED] Blazor & Avalonia HIGHLIGHT_COMPONENT lifecycle tests
└── A2Ui.Wasm.E2E.Tests/
    ├── Fixtures/WasmStaticHostServer.cs         # [MODIFIED] Support passing ?preset=... query parameter in harness URLs
    └── Suites/
        ├── BlazorWasmComposerHostE2eTests.cs    # [MODIFIED] 18 usages, 5 demos, supportsHighlight, highlight, ?preset=, CSP, budget
        └── AvaloniaWasmComposerHostE2eTests.cs  # [MODIFIED] 18 usages, 5 demos, supportsHighlight, highlight, ?preset=, budget

tools/
└── verify-real-composer.mjs                     # [MODIFIED] Keep existing demo assertions; verify expanded usages/supportsHighlight if clean

docs/
├── composer-dx.md                               # [NEW] Local Composer DX guide (.nvmrc, Chrome 142+ LNA, ?preset=, custom theme, Layer 4)
└── theming.md                                   # [MODIFIED] Document ?preset=fluent2|composer and custom Composer theme swapping

CHANGELOG.md                                     # [MODIFIED] Add 0.2.0-preview.1 preview Composer notes
AGENTS.md                                        # [MODIFIED] Update preview Composer version ref (0.1.0-preview.1 → 0.2.0-preview.1)
README.md                                        # [MODIFIED] Update preview Composer version refs and link docs/composer-dx.md
```

**Structure Decision**: Reuse the existing solution structure (`A2Ui.slnx` and `A2Ui.Wasm.slnx`) with zero new projects and zero changes to `Directory.Build.props`, `Directory.Packages.props`, or core renderers (`A2Ui.Core`, `A2Ui.Avalonia`, `A2Ui.Blazor`).

## Complexity Tracking

No Constitution Check violations; no entries required.
