# Implementation Plan: DTCG Fluent 2 Design Tokens and Replaceable Styling

**Branch**: `feat/milestone-001` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/001-dtcg-fluent2-tokens-and-styling/spec.md`

**Note**: This plan is produced by `/speckit-plan` and feeds `/speckit-tasks`.

## Summary

Establish two canonical W3C DTCG `2025.10` JSON design-token sources (`tokens/fluent2.tokens.json` and `tokens/composer.tokens.json`) using a strictly bounded 5-type subset, compiled deterministically by a zero-dependency pure-.NET tool (`tools/A2Ui.TokenGen`) into:
- Blazor cascade-layered CSS custom-property files (`src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css` inside `@layer a2ui.base`, imported via relative `@import` by `a2ui-default.css`, and `src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css` inside `@layer a2ui.composer`, both declaring `@layer a2ui.base, a2ui.composer;`)
- Avalonia compiled `ResourceDictionary` files (`src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` and `A2UiComposerTokens.axaml` with `Light`/`Dark` `ThemeDictionaries`, merged into `A2UiDefaultStyles.axaml` and `A2UiComposerStyles.axaml`)

Under pre-`1.0` SemVer (Clarifications Q1–Q3), Milestone 1 introduces a clean Fluent 2 semantic token taxonomy (intentionally replacing `0.4.0` `--a2ui-*` and `A2Ui*` keys, migrating styles, C# lookups, tests, samples, and docs in one pass), adds a first-class `A2UiAvaloniaOptions.UseDefaultStyles` opt-out (`true` by default), removes the unused `Avalonia.Themes.Fluent` package reference from `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` (adding direct references to `tests/A2Ui.Avalonia.Tests/` and `tests/A2Ui.Composer.Tests/`), and verifies byte-for-byte drift protection, determinism, WCAG 2.2 AA contrast, strict CSP, and all three consumer customization workflows across both renderers. `<VersionPrefix>` remains `0.4.0` until Milestone `002` completes.

## Technical Context

**Language/Version**: C# 14 on .NET 11 SDK (`11.0.101`, `rollForward: latestMinor` via `global.json`), targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`)

**Primary Dependencies**: Zero new NuGet or npm packages. Existing pinned versions in `Directory.Packages.props`: Avalonia `12.1.5` (unchanged until Milestone `002`), ASP.NET Core Blazor `10.0.16`, `Microsoft.Extensions.Options` `10.0.14`; `tools/A2Ui.TokenGen` uses `System.Text.Json` BCL only

**Storage**: Repository-tracked JSON, CSS, AXAML, and Markdown files (UTF-8 without BOM, LF via `.gitattributes`)

**Testing**: xUnit v3 (`3.2.2`) on Microsoft Testing Platform (MTP), `Avalonia.Headless.XUnit` (`12.1.5`), bUnit (`2.15.2`), Playwright (`1.66.1`), `Deque.AxeCore.Playwright` (`4.14.0`)

**Target Platform**: Cross-platform desktop (`net10.0`) and browser/WebAssembly (`net10.0`, `net10.0-browser`)

**Project Type**: Multi-renderer .NET UI SDK (`Blazejewicz.A2Ui.Blazor`, `Blazejewicz.A2Ui.Avalonia`) + internal pure-.NET build-time generator (`tools/A2Ui.TokenGen`)

**Performance Goals**: In-process token generation and drift check complete in under 1 second inside Tier 0 unit tests; zero runtime reflection or external font/network fetches on render

**Constraints**: Strict Blazor CSP (`style-src 'self'` without `'unsafe-inline'`, zero `MarkupString`, zero inline `style="..."`, zero inline `<script>`), no `.razor.css` isolation, `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 `src/` libraries, `TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, zero `#if BROWSER` divergence in shared rendering, zero `AgUi.Protocol` dependency in renderers, zero Node.js/npm requirement for core builds or token generation, `<VersionPrefix>` held at `0.4.0`

**Scale/Scope**: ~74 semantic tokens across `tokens/fluent2.tokens.json` and `tokens/composer.tokens.json` overlay; 4 generated theme assets; 18 Basic Catalog `v1` components across light/dark modes; 46 verified WCAG 2.2 AA contrast pairs; 1 generator tool (~300–350 LOC); `docs/theming.md` + `CHANGELOG.md` unreleased `0.5.0` migration notes

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Pre-Design (Phase 0) | Post-Design (Phase 1) | Verification |
|-----------|----------------------|-----------------------|--------------|
| **I. Upstream Protocol Authority** | PASS — zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; `danger` explicitly labeled local extension | PASS — all generated tokens/styles are host-owned styling per A2UI `v1.0`; zero protocol/DTO changes | Diff check & existing conformance tests |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS — zero `#if BROWSER`, zero `AgUi.Protocol` in renderers, `net10.0` TFM only | PASS — `A2UiTokens`/`A2UiComposerTokens` use compiled `x:Class` XAML (trim/AOT-safe); `tools/A2Ui.TokenGen` is under `tools/`, not `src/` | `ArchitectureInvariantTests.cs` + Release build + WASM publish |
| **III. Test-First & Cross-Renderer Verification** | PASS — red-green tests planned for generator, drift, contrast, overrides, `UseDefaultStyles`, and E2E | PASS — Tier 0/1 (`Core`, `Avalonia`, `Blazor`, `Composer`), Tier 2 (`A2Ui.Blazor.E2E.Tests`), and Tier 3 (`A2Ui.Wasm.E2E.Tests`) all covered | `tools/verify.ps1 -E2E -Wasm` / `tools/verify.sh --e2e --wasm` |
| **IV. Security, Strict CSP & Input Safety** | PASS — zero `MarkupString`, zero inline `style="..."`, CSP-safe system font stacks, same-origin CSS only | PASS — `@import url("./a2ui-tokens.css")` stays same-origin under `style-src 'self'`; generator rejects external font URLs | `ArchitectureInvariantTests.cs` + `CspAndAccessibilityAxeE2eTests` |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS — bounded 5-type DTCG subset, < ~350 LOC tool, zero new packages, `VersionPrefix=0.4.0` unchanged, `lock-step:a2ui` vs preview Composer boundaries intact | PASS — `A2Ui.Avalonia.csproj` drops unused `Avalonia.Themes.Fluent`; no Resolver module, no `oklch` converter, no MSBuild codegen target | `cupid` `guard`/`review` + `ArchitectureInvariantTests.cs` |
| **VI. Observability & Public API Hygiene** | PASS — no new runtime telemetry needed; XML doc comments on `UseDefaultStyles`, `A2UiTokens`, `A2UiComposerTokens`, and updated `MonospaceFontFamily` doc | PASS — compiles cleanly with `GenerateDocumentationFile=true` and zero analyzer/format warnings | `dotnet format --verify-no-changes` + Release build |

All 6 principles pass pre-design and post-design with zero violations.

## Project Structure

### Documentation (this feature)

```text
specs/001-dtcg-fluent2-tokens-and-styling/
├── plan.md                                      # This file (/speckit-plan output)
├── spec.md                                      # Feature specification (clarified)
├── research.md                                  # Phase 0 design decisions
├── data-model.md                                # Phase 1 entities & state machine
├── quickstart.md                                # Phase 1 validation guide
├── checklists/
│   └── requirements.md                          # Spec quality checklist (16/16 passing)
└── contracts/
    ├── dtcg-token-schema.md                     # Bounded DTCG 2025.10 JSON & CLI contract
    ├── token-taxonomy-and-migration.md          # Canonical tokens, WCAG matrix & 0.4.0→0.5.0 map
    └── avalonia-options-api.md                  # UseDefaultStyles, theme dictionaries & .csproj delta
```

### Source Code (repository root)

```text
tokens/                                          # [NEW] Canonical W3C DTCG 2025.10 sources
├── fluent2.tokens.json                          # [NEW] Default Fluent 2 theme
└── composer.tokens.json                         # [NEW] Opt-in Composer parity overlay

tools/
└── A2Ui.TokenGen/                               # [NEW] Zero-dep pure-.NET generator (added to A2Ui.slnx)
    ├── A2Ui.TokenGen.csproj
    ├── TokenModel.cs
    ├── TokenParser.cs
    ├── TokenEmitters.cs
    └── Program.cs

src/
├── A2Ui.Blazor/wwwroot/css/
│   ├── a2ui-tokens.css                          # [NEW, GENERATED] @layer a2ui.base Fluent 2 tokens
│   ├── a2ui-composer.css                        # [MODIFIED, GENERATED] @layer a2ui.composer overrides
│   └── a2ui-default.css                         # [MODIFIED] @import tokens + new --a2ui-* + nested Card rules
└── A2Ui.Avalonia/
    ├── A2Ui.Avalonia.csproj                     # [MODIFIED] Remove unused Avalonia.Themes.Fluent
    ├── A2UiAvaloniaOptions.cs                   # [MODIFIED] Add UseDefaultStyles (default true); update XML doc
    ├── Controls/A2UiSurface.cs                  # [MODIFIED] Track _appliedDefaultStyles for UseDefaultStyles
    ├── Catalog/Entries/AvaloniaMarkdownHelper.cs # [MODIFIED] Lookup A2UiFontFamilyMono
    └── Themes/
        ├── A2UiTokens.axaml                     # [NEW, GENERATED] Compiled Fluent 2 ResourceDictionary
        ├── A2UiTokens.axaml.cs                  # [NEW] AvaloniaXamlLoader.Load(this)
        ├── A2UiComposerTokens.axaml             # [NEW, GENERATED] Compiled Composer ResourceDictionary
        ├── A2UiComposerTokens.axaml.cs          # [NEW] AvaloniaXamlLoader.Load(this)
        ├── A2UiDefaultStyles.axaml              # [MODIFIED] Merge A2UiTokens + new keys + nested Card rules
        └── A2UiComposerStyles.axaml             # [MODIFIED] Merge A2UiComposerTokens

samples/
└── A2Ui.Blazor.Composer.Host/wwwroot/css/
    └── host.css                                 # [MODIFIED] Migrate --a2ui-color-bg-canvas / --a2ui-color-fg-default

tests/
├── A2Ui.Core.Tests/
│   ├── A2Ui.Core.Tests.csproj                   # [MODIFIED] ProjectReference to tools/A2Ui.TokenGen
│   ├── DesignTokenTests.cs                      # [NEW] Drift, determinism, CLI --check, retired-0.4.0 scan
│   ├── DesignTokenValidationTests.cs            # [NEW] Fail-fast schema, alias, cycle, mode & overlay checks
│   └── DesignTokenContrastTests.cs              # [NEW] 46-pair WCAG 2.2 AA mathematical contrast checks
├── A2Ui.Avalonia.Tests/
│   ├── A2Ui.Avalonia.Tests.csproj               # [MODIFIED] Direct Avalonia.Themes.Fluent reference
│   ├── Catalog/DefaultStylesTests.cs            # [MODIFIED] Fluent 2, nested Card, overrides, UseDefaultStyles opt-out
│   └── V04WasmReadinessTests.cs                 # [MODIFIED] A2UiFontFamilyMono resource test
├── A2Ui.Blazor.Tests/
│   └── V04WasmReadinessTests.cs                 # [MODIFIED] Updated CSS token & @import layer assertions
├── A2Ui.Composer.Tests/
│   └── A2Ui.Composer.Tests.csproj               # [MODIFIED] Direct Avalonia.Themes.Fluent reference
└── A2Ui.Blazor.E2E.Tests/Suites/
    └── CspAndAccessibilityAxeE2eTests.cs        # [MODIFIED] Light/dark nested Card, Button variants, theme hooks, unlayered override E2E

docs/theming.md                                  # [NEW] Concise Blazor & Avalonia theming/theme-swapping guide
README.md                                        # [MODIFIED] Link to docs/theming.md
CHANGELOG.md                                     # [MODIFIED] Unreleased [0.5.0] visual pivot & 0.4.0→0.5.0 map
A2Ui.slnx                                        # [MODIFIED] Add tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj
```

**Structure Decision**: Reuse the repository's existing layout (`src/`, `tests/`, `samples/`, `tools/`, `docs/`), adding `tokens/` for canonical DTCG JSON inputs and `tools/A2Ui.TokenGen/` as the single internal pure-.NET generator project registered in `A2Ui.slnx` and referenced by `tests/A2Ui.Core.Tests/`. No new shipped NuGet packages are added, and `A2Ui.Wasm.slnx` requires no structural change.

## Complexity Tracking

No Constitution Check violations requiring justification.
