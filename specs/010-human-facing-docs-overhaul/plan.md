# Implementation Plan: Human-Facing Documentation Overhaul

**Branch**: `feat/docs-overhaul` | **Date**: 2026-12-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/010-human-facing-docs-overhaul/spec.md`

## Summary

Overhaul all owned human-facing documentation in `Blazejewicz.A2Ui` (strictly zero decorative emojis) to separate the concise consumer-facing GitHub `README.md` (`<= 140` lines) from a single version-agnostic, NuGet.org CommonMark-safe `src/PackageReadme.md` packed via `src/Directory.Build.props` (removing root `Directory.Build.props` packing to prevent duplicate archive entries). Add dedicated `CONTRIBUTING.md` (with a 9-row paired `tools/` script index and registered in `A2Ui.slnx` `/Solution Items/`), `docs/architecture.md`, root `NOTICE` (keeping `LICENSE` verbatim), minimal zero-emoji `.github/` issue/PR templates, and `/docs/ideas/` in `.gitignore`. Add a backward-compatible `frame` subcommand (`PngFramingEngine`) to `tools/A2Ui.VisualDiff` reusing existing SkiaSharp packages to deterministically frame 4 curated `forms` showcase PNGs (`<= 150 KiB` each) into `site/images/`, copied by `tools/assemble-pages.{ps1,sh}`, embedded same-origin in `site/index.html`, and verified by `GitHubPagesStaticSiteE2eTests`. Refresh `docs/getting-started.md`, `docs/theming.md`, `docs/custom-catalogs.md`, `docs/composer-dx.md`, `TELEMETRY.md`, and 6 sample READMEs, sync `AGENTS.md` §3, extend `QuickstartSnippetTests` to `src/PackageReadme.md`, and enforce 4 offline Tier 0 documentation invariants in `ArchitectureInvariantTests.cs`.

## Technical Context

**Language/Version**: C# 14 / .NET SDK `11.0.101` (`global.json`) targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`), Markdown (GitHub Flavored & NuGet CommonMark), HTML/CSS, PowerShell 5.1+ / `pwsh` / Bash

**Primary Dependencies**: Existing `SkiaSharp` and `SkiaSharp.NativeAssets.Linux` (`tools/A2Ui.VisualDiff`), `xUnit v3` on MTP, `bUnit`, `Avalonia.Headless.XUnit`, `Microsoft.Playwright` (zero new NuGet packages)

**Storage**: Git-tracked files (`site/images/*.png`, Markdown, HTML/CSS, MSBuild XML, YAML, `.gitignore`)

**Testing**: Tier 0/1 (`A2Ui.Core.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Avalonia.Tests`), Tier 2 visual (`A2Ui.Avalonia.VisualTests`), Tier 2/3 E2E (`A2Ui.Blazor.E2E.Tests`, `A2Ui.Wasm.E2E.Tests` including `Layer=PagesStaticSite`)

**Target Platform**: Cross-platform .NET 10 library consumers (desktop & WASM), GitHub, NuGet.org, GitHub Pages

**Project Type**: Multi-package .NET SDK, dual UI renderers (Avalonia + Blazor), CLI tooling, static Pages showcase, and documentation suite

**Performance Goals**: Offline Tier 0 documentation invariants complete in `< 2s` with zero network I/O; each curated showcase PNG `<= 150 KiB`; root `README.md <= 140` lines

**Constraints**: Zero decorative emojis; zero edits to read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`); verbatim root `LICENSE`; exact strict meta CSP on `site/index.html` (`default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`); zero external HTTP requests on static showcase; exact `GalleryHostCodeSamples` fence parity across 3 consumer docs; zero warnings in `Release`/`CI`; preserve `lock-step:a2ui` (`0.8.0`) vs. Composer preview (`0.2.0-preview.1`) train separation

**Scale/Scope**: 8 packable `src/` library packages (`src/Directory.Build.props`), 4 curated PNGs in `site/images/`, ~24 created/updated doc, config, script, and test files across 8 phases (7 vertical-slice commits)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle / Standard | Pre-Research | Post-Design | Notes |
| :--- | :---: | :---: | :--- |
| **I. Upstream Protocol Authority** | PASS | PASS | Zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; `docs/architecture.md` cites 18 Basic Catalog `v1` components and 14+12 functions verbatim. |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS | PASS | No production rendering code changes; zero new NuGet deps; all 8 `src/` libraries retain `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />`; `PngFramingEngine` lives strictly in non-packable `tools/A2Ui.VisualDiff`. |
| **III. Test-First & Cross-Renderer Verification** | PASS | PASS | Adds 4 deterministic Tier 0 tests in `ArchitectureInvariantTests.cs`, `PngFramingEngine` tests in `VisualDiffTests.cs`, extends `QuickstartSnippetTests` (Blazor + Avalonia), and extends `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`). |
| **IV. Security, Strict CSP & Input Safety** | PASS | PASS | `site/index.html` keeps exact meta CSP `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`, same-origin `./images/...` assets, zero inline scripts/styles, and zero external HTTP requests. |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS | PASS | Single shared `src/PackageReadme.md` (no 8× per-package READMEs); no standalone `tools/README.md` (9-row paired table in `CONTRIBUTING.md`); preserves `lock-step:a2ui` (`0.8.0`) vs. Composer preview (`0.2.0-preview.1`); reuses `SkiaSharp` from `tools/A2Ui.VisualDiff`. |
| **VI. Observability & Public API Hygiene** | PASS | PASS | `TELEMETRY.md` adds copy-paste OpenTelemetry quickstart using existing public constants and fixes `GalleryDataLoaderLog` EventId `1` drift; `Release`/`CI` stay zero-warning with XML docs intact on `src/`. |
| **Technical Standards: Human-facing documentation and communication (`v1.2.0`)** | PASS | PASS | Directly implements and enforces zero emojis, audience separation, NuGet CommonMark safety, reproducibility/freshness, and deterministic curated visuals (`<= 4` PNGs, `<= 150 KiB`). |
| **Technical Standards: Source comments & Blazor conventions** | PASS | PASS | Zero planning IDs (`FR-*`, `SC-*`, `US*`, `T*`) in any new C#/JS/Razor comments; zero Blazor source edits required. |

All gates pass with zero violations and zero complexity exemptions.

## Project Structure

### Documentation (this feature)

```text
specs/010-human-facing-docs-overhaul/
├── plan.md                              # This file
├── research.md                          # Phase 0 decisions & rationale
├── data-model.md                        # Entities, constraints, relationships
├── quickstart.md                        # End-to-end validation guide
├── contracts/
│   ├── visual-framing-cli.md            # A2Ui.VisualDiff frame subcommand contract
│   ├── doc-invariants.md                # 4 Tier 0 invariants + Quickstart + Pages E2E contracts
│   └── packaging-readme.md              # MSBuild NuGet README & assemble-pages image copy contract
└── checklists/
    └── requirements.md                  # Spec quality checklist
```

### Source, Tooling, Documentation, and Test Paths (repository root)

```text
Directory.Build.props                                # Remove PackageReadmeFile & root README pack item
src/
├── Directory.Build.props                            # Add PackageReadmeFile & PackageReadme.md pack item
└── PackageReadme.md                                 # New: single version-agnostic NuGet-safe README
tools/
├── A2Ui.VisualDiff/
│   ├── PngDiffEngine.cs                             # Widen DecodeNormalized from private to internal
│   ├── PngFramingEngine.cs                          # New: deterministic SkiaSharp crop/pad/resize/encode
│   └── Program.cs                                   # Extend with backward-compatible `frame` subcommand
├── assemble-pages.ps1                               # Copy site/images/ -> _site/images/
└── assemble-pages.sh                                # Copy site/images/ -> _site/images/
site/
├── index.html                                       # Same-origin ./images/*.png + Feedback/Author/Credits
├── css/site.css                                     # Layout rules for showcase image previews
└── images/
    ├── blazor-fluent2-light-forms.png               # New: <= 150 KiB framed real capture
    ├── avalonia-fluent2-light-forms.png             # New: <= 150 KiB framed real capture
    ├── blazor-composer-dark-forms.png               # New: <= 150 KiB framed real capture
    └── avalonia-composer-dark-forms.png             # New: <= 150 KiB framed real capture
.github/
├── ISSUE_TEMPLATE/
│   ├── bug_report.md                                # New: minimal zero-emoji template
│   ├── feature_request.md                           # New: minimal zero-emoji template
│   └── config.yml                                   # New: minimal zero-emoji config
└── PULL_REQUEST_TEMPLATE.md                         # New: minimal zero-emoji PR template
tests/
├── A2Ui.Core.Tests/ArchitectureInvariantTests.cs    # 4 new Tier 0 documentation invariants
├── A2Ui.Blazor.Tests/QuickstartSnippetTests.cs      # Extend to src/PackageReadme.md
├── A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs    # Extend to src/PackageReadme.md
├── A2Ui.Avalonia.VisualTests/VisualDiffTests.cs     # Unit tests for PngFramingEngine
└── A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs # Add img[src] 200 & naturalWidth > 0 checks
docs/
├── architecture.md                                  # New: Mermaid pipeline, threading, 18+14+12 tables
├── getting-started.md                               # Refreshed: full onboarding tutorial
├── theming.md                                       # Refreshed: §1a moved, keep Intentional Differences
├── custom-catalogs.md                               # Refreshed: §6 external-consumer framing
└── composer-dx.md                                   # Refreshed: top 3-path routing + shell clarity
samples/
├── A2Ui.Avalonia.Gallery/README.md                  # Refreshed for 0.8.0
├── A2Ui.Blazor.Gallery/README.md                    # Refreshed for 0.8.0
├── A2Ui.Avalonia.Shell/README.md                    # Refreshed: upstream link + Python/uv prereqs
├── A2Ui.CustomCatalog.Sample/README.md              # New: 5–8 line pointer README
├── A2Ui.Blazor.Composer.Host/README.md              # New: 5–8 line pointer README
└── A2Ui.Avalonia.Composer.Host/README.md            # New: 5–8 line pointer README
A2Ui.slnx                                            # Register CONTRIBUTING.md under /Solution Items/
.gitignore                                           # Add /docs/ideas/
AGENTS.md                                            # Sync §3 with new files & FunctionRegistryExtensions.RegisterExtendedHelpers(FunctionRegistryBuilder)
CONTRIBUTING.md                                      # New: prereqs, verify first, 6-line map, 9-row tools/ index
NOTICE                                               # New: Apache-2.0 §4(d) attribution (LICENSE verbatim)
README.md                                            # Rewritten: concise <= 140 line consumer front door
TELEMETRY.md                                         # Refreshed: OTel quickstart, logger split, EventId 1 fix
```

**Structure Decision**: Reuse existing repo boundaries without introducing any new `.csproj` or NuGet dependency. `PngFramingEngine` lives inside `tools/A2Ui.VisualDiff` (already referencing `SkiaSharp` and exposing internals to `A2Ui.Avalonia.VisualTests`), curated PNGs live under `site/images/` (already watched by `.github/workflows/ci.yml` `tier3-wasm-e2e`), NuGet README packing lives strictly in `src/Directory.Build.props`, and all 4 Tier 0 documentation checks live in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.

## Vertical-Slice Implementation Phases

| Phase | Scope / User Story | Key Deliverables | Verification Gate |
| :--- | :--- | :--- | :--- |
| **Phase 1–2** | Setup & Foundational: Ignore Rule & Visual Framing CLI (`FR-007`, `FR-008`) | `.gitignore` (`/docs/ideas/`), `tools/A2Ui.VisualDiff/{PngDiffEngine.cs,PngFramingEngine.cs,Program.cs}`, `VisualDiffTests.cs` | `tools/verify.{ps1,sh} -Visual` |
| **Phase 3** | **US1** (P1 MVP): Consumer Front Door, Package README & Onboarding (`FR-001`–`FR-004`) | `Directory.Build.props`, `src/Directory.Build.props`, `src/PackageReadme.md`, `README.md` (`<= 140` lines), `docs/getting-started.md`, extended `QuickstartSnippetTests.cs` (Blazor & Avalonia) | `tools/verify.{ps1,sh}` + `tools/pack.{ps1,sh}` `.nupkg` inspection |
| **Phase 4** | **US2** (P2): Curated Framed Screenshots & Static Pages (`FR-008`, `FR-009`) | 4 curated `forms` PNGs in `site/images/` (`<= 150 KiB` each), `tools/assemble-pages.{ps1,sh}`, `site/index.html`, `site/css/site.css`, `GitHubPagesStaticSiteE2eTests.cs` | `tools/verify.{ps1,sh} -Wasm` + `Layer=PagesStaticSite` |
| **Phase 5** | **US3** (P3): Contributor Guide, Architecture, Attribution & Templates (`FR-005`–`FR-007`) | `CONTRIBUTING.md`, `A2Ui.slnx`, `docs/architecture.md`, `NOTICE` (`LICENSE` verbatim), `.github/ISSUE_TEMPLATE/*`, `.github/PULL_REQUEST_TEMPLATE.md` | `tools/verify.{ps1,sh}` |
| **Phase 6** | **US4** (P4): Existing Guides, `TELEMETRY.md` & Sample READMEs (`FR-010`–`FR-012`) | `docs/theming.md`, `docs/custom-catalogs.md`, `docs/composer-dx.md`, `TELEMETRY.md`, 3 refreshed + 3 pointer `samples/*/README.md` | `tools/verify.{ps1,sh}` (`DesignTokenTests`) |
| **Phase 7** | **US5** (P5): Automated Tier 0 Documentation Invariants (`FR-013`–`FR-016`, `FR-018`) | 4 new offline Tier 0 tests in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` + any surfaced doc fixes | `tools/verify.{ps1,sh}` |
| **Phase 8** | Polish & Cross-Cutting: Sync & Full Gate (`FR-007`, `FR-017`, `FR-018`) | `AGENTS.md` §3 sync (new files + `FunctionRegistryExtensions.RegisterExtendedHelpers(FunctionRegistryBuilder)`), upstream/`LICENSE` immutability check, `quickstart.md` scenarios | `tools/verify.{ps1,sh} -E2E -Visual -Wasm` + `tools/pack` + `Layer=PagesStaticSite` |

## Labeled Runtime and Platform Assumptions

| Assumption | Verifying Test / Check |
| :--- | :--- |
| Workstation has Skia native libraries and Chromium/Playwright available to run `ThemeShowcaseCaptureTests` / `ThemeShowcaseCaptureE2eTests` once and commit the 4 framed PNGs to `site/images/`. | `A2Ui.Avalonia.VisualTests`, `A2Ui.Blazor.E2E.Tests`, `A2Ui.VisualDiff frame` exit code `0` |
| `.github/workflows/ci.yml` (`tier3-wasm-e2e`) triggers automatically on `site/images/` edits with zero workflow changes. | Path filter `^(src|samples|tests|catalogs|site|tools)/` in `.github/workflows/ci.yml` |
| Static GitHub Pages site serves `./images/*.png` same-origin under strict meta CSP with zero external requests. | `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) and `ArchitectureInvariantTests.StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles` |
| All 4 new documentation invariants run deterministically offline with zero network calls. | `ArchitectureInvariantTests` in Tier 0 (`tools/verify.ps1` / `tools/verify.sh`) |
| `src/PackageReadme.md` packs cleanly once per `.nupkg` across all 8 `src/` libraries with zero warnings. | `tools/pack.ps1 -Local` / `bash tools/pack.sh --local`, `dotnet pack` on Composer packages, and zip-entry check |

## Complexity Tracking

No Constitution Check violations; no deviations or complexity exemptions required.
