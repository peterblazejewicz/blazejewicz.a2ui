# Implementation Plan: GitHub Pages Static WASM Showcase and Zero-Install Composer Evaluation

**Branch**: `feat/milestone-004` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/004-github-pages-wasm-showcase/spec.md`

**Note**: This plan is produced by `/speckit-plan` and feeds `/speckit-tasks`.

## Summary

Publish a zero-install, strict-CSP GitHub Pages static showcase (`https://peterblazejewicz.github.io/blazejewicz.a2ui/`) so `.NET` evaluators can try both trimmed WebAssembly Composer hosts in one click with zero cloning, zero SDK setup, and zero Chrome 142+ Local Network Access prompts. The implementation spans six focused slices with **zero NuGet version bumps** and **zero changes to `src/` libraries**: (1) add a zero-JS, strict-CSP landing page under `site/index.html` + `site/css/site.css` with configurable base-URL placeholders generating all 4 encoded `https://a2ui-project.github.io/composer/?renderer=...` deep links, relative intra-site links, canonical GitHub `blob/main/docs/...` links, quick-start snippets with the clarified `tools/pack.sh` vs. `dotnet pack` availability note, and the Avalonia `<canvas>` vs. Blazor DOM accessibility note; (2) add document-level `<meta http-equiv="Content-Security-Policy">` tags (omitting `frame-ancestors`) to both `A2Ui.{Blazor,Avalonia}.Composer.Host/wwwroot/index.html` files while relying on `a2ui-composer-bridge.js` + published `composer-config.json` allowlists for origin isolation; (3) add pure-shell deterministic assembly scripts (`tools/assemble-pages.sh` + `tools/assemble-pages.ps1`, zero Node.js dependency) outputting `_site/` (`.nojekyll`, landing page, both hosts with locked `composer-config.json`, verbatim `catalogs/basic/v1/catalog.json`) and ignore `/_site/` in `.gitignore`; (4) add Tier 0 static HTML/CSP invariants to `ArchitectureInvariantTests.cs` and Tier 3 plain-static-server Playwright smoke tests (`PlainStaticSiteServer.cs` + `GitHubPagesStaticSiteE2eTests.cs`, `Layer=PagesStaticSite`) verifying zero custom headers, zero `.br` rewriting, full `FR-006`/`FR-009` Composer flow, untrusted-origin rejection, and uncompressed byte measurement (deferring any custom Brotli loader per Q4 Option A); (5) add `.github/workflows/pages.yml` (`build` + smoke gate + `deploy` with minimal privileges and `cancel-in-progress: false`, zero Node.js) and widen `.github/workflows/ci.yml`'s `tier3-wasm-e2e` PR path filter to include `site`, `tools`, and `pages.yml`; (6) update `README.md` and `docs/composer-dx.md` with live showcase links, GitHub Pages constraints, and measured uncompressed payload sizes.

## Technical Context

**Language/Version**: HTML5 / CSS3 (landing page), Bash & PowerShell 5.1+ (assembly scripts), GitHub Actions YAML, C# 14 on .NET 11 SDK (`11.0.101`, `rollForward: latestMinor` via `global.json`) targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`)

**Primary Dependencies**: Existing repo packages unchanged — Avalonia `12.2.2`, ASP.NET Core Blazor `10.0.16`, `Microsoft.Extensions.DependencyInjection` `10.0.14`, xUnit v3 (`3.2.2`), `Microsoft.Playwright` (`1.66.1`); GitHub Actions (`actions/checkout@v4`, `actions/setup-dotnet@v4`, `actions/configure-pages@v5`, `actions/cache@v4`, `actions/upload-pages-artifact@v3`, `actions/deploy-pages@v4`); zero new NuGet packages and zero Node.js dependency

**Storage**: N/A (static `_site/` file artifact)

**Testing**: xUnit v3 (`3.2.2`) on Microsoft Testing Platform (MTP), `Microsoft.Playwright` (`1.66.1`), existing Tier 0 `ArchitectureInvariantTests`, existing Tier 3 `WasmStaticHostServer` suites, and `[NEW]` Tier 3 `PlainStaticSiteServer` + `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`)

**Target Platform**: GitHub Pages static HTTPS hosting (`_site/` under project subpath `/blazejewicz.a2ui/` or root `/`), plus Linux/Windows local assembly and verification

**Project Type**: Static hosting assets, deployment CI workflow, cross-platform assembly scripts, E2E verification, and documentation (zero changes to `src/` libraries)

**Performance Goals**: Plain uncompressed static delivery in Milestone 4 with real cold-start byte totals measured and recorded in `docs/composer-dx.md` (custom ES module Brotli loader deferred); existing Layer 3 compressed first-load budgets retained (`< 2,240,049` bytes `BlazorWasmComposerHostE2eTests.CompressedBudgetBytes`; `< 5,423,711` bytes `AvaloniaWasmComposerHostE2eTests.CompressedBudgetBytes`)

**Constraints**: Strict `<meta>` CSP omitting `frame-ancestors` (landing page: `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`; hosts: `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:`); zero inline `<script>`, zero inline `style="..."`, zero external scripts/fonts/trackers, zero embedded API keys; zero custom HTTP headers (`COOP`/`COEP`, HTTP CSP, `frame-ancestors`); zero server-side `.br` rewriting; `.nojekyll` mandatory; single-threaded WASM only; published `composer-config.json` locked to `["https://a2ui-project.github.io"]` while local dev retains loopback origins; zero Node.js dependency in assembly/Pages workflow; zero NuGet version bumps (`lock-step:a2ui` at `0.5.0`, preview Composer at `0.2.0-preview.1`); zero edits to read-only upstream files; `TreatWarningsAsErrors=true` and `EnforceCodeStyleInBuild=true`

**Scale/Scope**: 1 static landing page + 1 stylesheet, 2 trimmed single-threaded WASM Composer hosts, 1 verbatim upstream `catalog.json`, 2 mirrored shell assembly scripts, 1 Pages workflow + 1 `ci.yml` filter update, 1 Tier 0 invariant test + 1 Tier 3 plain-static E2E suite, 2 doc updates

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle | Pre-Design (Phase 0) | Post-Design (Phase 1) | Verification |
|---|---|---|---|
| **I. Upstream Protocol Authority** | PASS — `catalogs/basic/v1/catalog.json` is copied verbatim to `_site/catalogs/basic/v1/catalog.json`; zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/` | PASS — byte-for-byte parity enforced in `tools/assemble-pages.*` and `GitHubPagesStaticSiteE2eTests` | Assembly self-check + `git diff` |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS — zero edits to `src/` libraries; all 8 retain `<IsAotCompatible>true</IsAotCompatible>`, `<SupportedPlatform Include="browser" />`, `net10.0` / `net10.0-browser`, zero `#if BROWSER` in shared rendering, zero `AgUi.Protocol` in renderers | PASS — both hosts remain single-threaded, trimmed (`PublishTrimmed=true`, `TrimMode=full`), with zero `COOP`/`COEP` dependency | `tools/verify.ps1 -Wasm` + `ArchitectureInvariantTests.cs` |
| **III. Test-First & Cross-Renderer Verification** | PASS — Tier 0 HTML/CSP invariants and Tier 3 plain-static Playwright smoke tests cover both Blazor and Avalonia hosts identically | PASS — `GitHubPagesStaticSiteE2eTests` executes the full `FR-006`/`FR-009` flow on both hosts under zero custom headers and zero `.br` rewriting | `Layer=PagesStaticSite` + `tools/verify.ps1 -Wasm` |
| **IV. Security, Strict CSP & Input Safety** | PASS — strict `<meta>` CSP omitting `frame-ancestors`; zero inline `<script>`, zero inline `style=`, zero API keys/trackers; published `composer-config.json` locked to `https://a2ui-project.github.io`; `a2ui-composer-bridge.js` retained | PASS — untrusted-origin rejection verified directly against unmodified `_site/` before harness `composer-config.json` route override | `ArchitectureInvariantTests.cs` + `GitHubPagesStaticSiteE2eTests` |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS — zero new `.csproj` projects, zero Node.js dependency, Brotli loader deferred (Q4 Option A), Composer `shell/` fork & routed Gallery excluded, zero NuGet version bumps (`0.5.0` / `0.2.0-preview.1`) | PASS — reuses `tools/verify.*` dual-script convention and existing `A2Ui.Wasm.E2E.Tests` project; all 5 `lock-step:a2ui` and 3 preview Composer `.csproj` files untouched | `cupid` `guard`/`review` + `git diff` |
| **VI. Observability & Public API Hygiene** | PASS — zero public API changes; test classes `public sealed`, zero compiler/analyzer/format warnings; zero planning IDs in comments | PASS — XML docs and `.editorconfig` compliance maintained for all new test files; `GenerateDocumentationFile=true` clean | `dotnet format --verify-no-changes` + Release build |

All 6 principles pass pre-design and post-design with zero violations.

## Project Structure

### Documentation (this feature)

```text
specs/004-github-pages-wasm-showcase/
├── plan.md                                                    # This file (/speckit-plan output)
├── spec.md                                                    # Feature specification (clarified Q1–Q4 + factual wording fixes)
├── research.md                                                # Phase 0 design decisions (R1–R7)
├── data-model.md                                              # Phase 1 entities, validation rules & transitions
├── quickstart.md                                              # Phase 1 runnable validation guide
├── checklists/
│   └── requirements.md                                        # Spec quality checklist (16/16 passing)
└── contracts/
    ├── static-site-layout-contract.md                         # _site/ tree, placeholders, 4 deep links, snippets, CLI contract
    └── static-security-and-pages-workflow-contract.md         # <meta> CSP, pages.yml, ci.yml, Tier 0 & Tier 3 contracts
```

### Source Code (repository root)

```text
.gitignore                                                     # [MODIFIED] Ignore /_site/
README.md                                                      # [MODIFIED] Live showcase links, 4 deep links, catalog.json
docs/composer-dx.md                                            # [MODIFIED] Hosted showcase, Pages constraints, measured uncompressed sizes

.github/workflows/
├── pages.yml                                                  # [NEW] GitHub Pages build + smoke test + deploy workflow (zero Node.js)
└── ci.yml                                                     # [MODIFIED] Include site/, tools/, and pages.yml in tier3-wasm-e2e PR filter

site/
├── index.html                                                 # [NEW] Zero-JS, strict-CSP landing page template ({{SITE_BASE_URL}})
└── css/
    └── site.css                                               # [NEW] Self-hosted responsive light/dark stylesheet

tools/
├── assemble-pages.sh                                          # [NEW] Pure-shell deterministic _site/ assembler (POSIX)
└── assemble-pages.ps1                                         # [NEW] Pure-shell deterministic _site/ assembler (Windows PowerShell)

samples/
├── A2Ui.Blazor.Composer.Host/wwwroot/index.html               # [MODIFIED] Add <meta http-equiv="Content-Security-Policy"> (no frame-ancestors)
└── A2Ui.Avalonia.Composer.Host/wwwroot/index.html             # [MODIFIED] Add <meta http-equiv="Content-Security-Policy"> (no frame-ancestors)

tests/
├── A2Ui.Core.Tests/
│   └── ArchitectureInvariantTests.cs                          # [MODIFIED] Add static HTML/CSP invariants (site + both Composer host index.html)
└── A2Ui.Wasm.E2E.Tests/
    ├── Fixtures/
    │   └── PlainStaticSiteServer.cs                           # [NEW] Plain UseFileServer under /blazejewicz.a2ui/ (0 custom headers, 0 .br)
    └── Suites/
        └── GitHubPagesStaticSiteE2eTests.cs                   # [NEW] Layer=PagesStaticSite full FR-006/FR-009 smoke test + size logging
```

**Structure Decision**: Zero new `.csproj` projects and zero changes to `src/` libraries. The static landing page lives in a minimal top-level `site/` directory; assembly scripts live under `tools/` matching `tools/verify.sh` / `tools/verify.ps1`; and plain-static Playwright verification reuses the existing `tests/A2Ui.Wasm.E2E.Tests/` project with a dedicated `Layer=PagesStaticSite` trait so CI runs it explicitly before deploying Pages.

## Complexity Tracking

No Constitution Check violations; no justified deviations required.
