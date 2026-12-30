# Implementation Plan: Documentation Onboarding Fixes and Playground Polish

**Branch**: `011-docs-onboarding-fixes` | **Date**: 2026-12-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/011-docs-onboarding-fixes/spec.md`

## Summary

Fix the Avalonia and Blazor quick-start examples (and compile-test them as real fixtures inside `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests`, including Blazor revisit safety), rewrite `README.md` (`<= 140` lines, enforced by a Tier 0 test), simplify `src/PackageReadme.md` (`Status` column, version-agnostic, NuGet CommonMark-safe), and clean up `site/index.html` while preserving its strict CSP, `./composer/` anchor, 4 showcase images, and static-site E2E invariants. Fix the standalone Playground `#payload=` async overwrite race (preserving both valid payloads and invalid/oversized error banners), align the standalone heading to `"A2UI Blazor Playground"`, and default both the standalone Playground and hosted multi-mode Blazor Gallery (`/server`, `/wasm`, `/auto`) to `v1_0/basic/login-form.json` (gallery heading `"Login Form"`, rendered card heading `"Welcome back"`). Replace `--source` local-feed instructions with a two-source `nuget.config` across `docs/getting-started.md`, `site/index.html`, `tools/pack.ps1`, and `tools/pack.sh`, close adopter gaps across `docs/getting-started.md`, `docs/custom-catalogs.md`, `docs/architecture.md`, `docs/theming.md`, `TELEMETRY.md`, and `CHANGELOG.md` (`0.8.0` only), and separate human contributor guidance (`CONTRIBUTING.md`) from extracted maintainer visual QA procedures (`docs/visual-qa.md`).

## Technical Context

**Language/Version**: C# 14 / .NET SDK `11.0.101` (`global.json`) targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`), Razor, Avalonia AXAML, Markdown (GitHub Flavored & NuGet CommonMark), HTML/CSS, PowerShell 5.1+ / `pwsh` / Bash

**Primary Dependencies**: Existing repository packages only (zero new NuGet dependencies): `Avalonia` `12.2.2`, `Avalonia.Headless.XUnit`, `Microsoft.Extensions.DependencyInjection`, `bunit`, `xunit.v3` (`3.2.2`) on MTP, `Microsoft.Playwright`

**Storage**: Git-tracked source, documentation, fixture, script, and PNG files (`site/images/` retains all 4 committed PNGs)

**Testing**: Tier 0/1 (`A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`), Tier 3 static-site E2E (`A2Ui.Wasm.E2E.Tests` with `Layer=PagesStaticSite`)

**Target Platform**: Cross-platform .NET 10 library consumers (desktop & WASM), GitHub, NuGet.org, GitHub Pages

**Project Type**: Multi-package .NET SDK, dual UI renderers (Avalonia + Blazor), sample web/desktop hosts, packaging scripts, and documentation suite

**Performance Goals**: Offline Tier 0 documentation invariants complete in < 2s with zero network I/O; `README.md <= 140` lines; Playground async catalog load preserves `#payload=` deterministically

**Constraints**: Zero decorative emojis; zero edits to read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`); exact strict meta CSP on `site/index.html` (`default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`); zero `MarkupString` or inline `style=` in Blazor; exact `GalleryHostCodeSamples` parity across 4 locations + compiled test fixtures; zero warnings in `Release`/`CI` (`TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`); preserve `lock-step:a2ui` (`0.8.0`) vs. Composer preview (`0.2.0-preview.1`) package separation; no SpecKit IDs in source comments

**Scale/Scope**: 1 sample Razor component edit (`GalleryWorkspace.razor`), 2 compiled quick-start test fixtures, 2 pack script stderr updates, 4 test suites updated/extended, ~11 owned documentation/HTML files updated plus 1 new `docs/visual-qa.md`

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle / Standard | Pre-Research | Post-Design | Notes |
| :--- | :---: | :---: | :--- |
| **I. Upstream Protocol Authority** | PASS | PASS | Zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; event form and `login-form.json` conform to `specification/v1_0/` and `catalogs/basic/v1/`; `docs/getting-started.md` links read-only `catalogs/basic/v1/examples/`. |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS | PASS | Zero changes to the 8 `src/` library packages; all retain `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />`; zero `AgUi.Protocol` coupling or `#if BROWSER` divergence introduced. |
| **III. Test-First & Cross-Renderer Verification** | PASS | PASS | Compiles both Avalonia and Blazor quick-start fixtures; tests Blazor render/dispose/re-render; adds deterministic `TaskCompletionSource`-backed bUnit race tests for valid/invalid `#payload=`; adds `Readme_DoesNotExceedMaximumLineCount` Tier 0 test; updates `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`). |
| **IV. Security, Strict CSP & Input Safety** | PASS | PASS | `site/index.html` retains exact meta CSP `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`, zero inline styles/scripts, zero external requests; `GalleryWorkspace.razor` changes only heading text, default example lookup, and async overwrite guard (zero `MarkupString`, zero inline styles). |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS | PASS | Reuses existing `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests` projects for compiled fixtures (no new `.csproj`); keeps `GalleryCorpusLoader` unchanged; preserves `src/PackageReadme.md` version-agnostic with `Status` column; preserves `lock-step:a2ui` (`0.8.0`) vs. Composer preview (`0.2.0-preview.1`) separation; defers `SECURITY.md` and button-width parity fix as scoped. |
| **VI. Observability & Public API Hygiene** | PASS | PASS | Zero public API changes in `src/`; `TELEMETRY.md` labels per-package constants (`A2UiTelemetry`, `A2UiBlazorTelemetry`, `A2UiAvaloniaTelemetry`, `A2UiAgUiTelemetry`, `AgUiTelemetry`) and names `OpenTelemetry.Extensions.Hosting`; `Release`/`CI` stay zero-warning. |
| **Technical Standards: Human-facing documentation and communication (`v1.2.0`)** | PASS | PASS | Zero decorative emojis; audience separation (`README.md` consumer pitch, `CONTRIBUTING.md` human guide, `docs/visual-qa.md` maintainer visual QA); NuGet CommonMark safety on `src/PackageReadme.md`; live version freshness (`0.8.0`, `0.2.0-preview.1`); all 4 curated PNGs retained in `site/images/`. |
| **Technical Standards: Source comments & Blazor conventions** | PASS | PASS | Braced Blazor revisit guard matches `csharp_prefer_braces = true:error` (`IDE0011`) with zero suppressions; Avalonia quick-start drops unused `using Blazejewicz.A2Ui.Avalonia;`; zero planning IDs in C#/Razor/fixture comments. |

All gates pass with zero violations and zero complexity exemptions.

## Project Structure

### Documentation (this feature)

```text
specs/011-docs-onboarding-fixes/
├── plan.md                                      # This file
├── research.md                                  # Phase 0 decisions & rationale
├── data-model.md                                # Entities, state transitions & validation rules
├── quickstart.md                                # End-to-end validation guide
├── contracts/
│   ├── quickstart-fixtures.md                   # Compiled Avalonia/Blazor fixtures & sync contract
│   ├── docs-and-static-site-invariants.md       # README, PackageReadme, site/index.html, pack & CONTRIBUTING contracts
│   └── playground-launch-state.md               # GalleryWorkspace.razor & E2E/bUnit contracts
└── checklists/
    └── requirements.md                          # Spec quality checklist
```

### Affected Repository Paths (repository root)

```text
README.md                                                                # Rewrite <= 140 lines, light pair only, inline terms, grouped docs
CONTRIBUTING.md                                                          # .NET 10 runtime, human vs agent rules, repo map, first change, component table, Tiers 0-3, extract §§5-6
CHANGELOG.md                                                             # 2-3 sentence plain-language summary (breaking changes first) for [0.8.0] only
TELEMETRY.md                                                             # Label per-package telemetry constants; name OpenTelemetry.Extensions.Hosting
AGENTS.md                                                                # Sync §3 reference to docs/visual-qa.md
src/PackageReadme.md                                                     # Status column (Pre-1.0 / Preview); synced quick starts; NuGet CommonMark-safe
docs/
├── getting-started.md                                                   # Synced quick starts, nuget.config, interactive event form, AG-UI flush/SSE, dark-mode opt-out, Version column
├── architecture.md                                                      # 3-sentence round-trip flow above diagram + echoed core term definitions
├── custom-catalogs.md                                                   # Add MetricCard.razor, MetricCard.razor.cs, MetricCardCatalogEntry.cs, @catalogId JSON
├── theming.md                                                           # Document button-width difference in stretched columns; update link to visual-qa.md
└── visual-qa.md                                                         # New: visual QA & screenshot regeneration extracted from CONTRIBUTING.md §§5-6
site/index.html                                                          # Plain-language opening, keep ./composer/ + CSP + 4 PNGs + 11 tokens, remove Base URL & --source
tools/
├── pack.ps1                                                             # Stderr nuget.config + no --source (stdout unchanged)
└── pack.sh                                                              # Stderr nuget.config + no --source (stdout unchanged)
samples/
├── A2Ui.Gallery.Shared/Snippets/GalleryHostCodeSamples.cs               # Updated Avalonia & Blazor quick-start constants
└── A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor         # Heading split, v1_0/basic/login-form.json default, #payload= overwrite guard
tests/
├── A2Ui.Core.Tests/ArchitectureInvariantTests.cs                        # Add Readme_DoesNotExceedMaximumLineCount (<= 140)
├── A2Ui.Avalonia.Tests/
│   ├── Fixtures/Quickstart/
│   │   ├── .editorconfig                                                # No root = true; [*.cs] generated_code = true
│   │   ├── MainWindow.axaml                                             # Exact Avalonia quick-start XAML fixture
│   │   └── MainWindow.axaml.cs                                          # Exact Avalonia quick-start C# fixture
│   └── QuickstartSnippetTests.cs                                        # Compile & render MyApp.MainWindow; sync fixtures + 3 docs + GalleryHostCodeSamples
├── A2Ui.Blazor.Tests/
│   ├── Fixtures/Quickstart/
│   │   └── HelloQuickstartPage.razor                                    # Exact Blazor quick-start Razor fixture (braced revisit guard)
│   ├── QuickstartSnippetTests.cs                                        # Render, dispose, re-render HelloQuickstartPage; sync fixture + 3 docs + GalleryHostCodeSamples
│   └── GalleryWorkspaceTests.cs                                         # TCS async #payload= tests (valid & invalid), heading split, login-form.json default
└── A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs          # VerifyPlaygroundAsync: "A2UI Blazor Playground", "Login Form", "Welcome back", #payload= load
```

**Structure Decision**: Reuse all existing project boundaries without adding any new `.csproj` files or NuGet packages. Compiled quick-start fixtures live inside `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/` and `tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/` so they compile directly under the real Avalonia XAML and Razor SDK toolchains. Visual QA procedures move cleanly into `docs/visual-qa.md`, which is automatically covered by `ArchitectureInvariantTests.EnumerateOwnedLivingDocs`.

## Complexity Tracking

No Constitution Check violations and no complexity exemptions.
