# Implementation Plan: DX Inner Loop, Symmetric Galleries, Local Composer, and GitHub Pages

**Branch**: `feat/milestone-007` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/007-dx-inner-loop-composer-and-pages/spec.md`

## Summary

Milestone 7 delivers a frictionless producer inner loop, symmetric interactive Galleries with in-process telemetry and static `/playground/` hosting, a single-origin local real A2UI Composer dev proxy with opt-in `?catalog=sample`, same-origin statically compiled Composer with browser-native `DecompressionStream("gzip")` WASM loading on GitHub Pages, and a compile-checked 5-minute adopter front door — while keeping all 8 `src/` NuGet packages pure `.NET 10`, AOT-safe, strict-CSP, and untouched at `0.6.0` (`lock-step:a2ui`) / `0.2.0-preview.1` (`A2Ui.Composer*`).

Key technical decisions (documented in [research.md](research.md)):
1. Gate `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild` in `Directory.Build.props` to `Release`/`CI` only, move `GenerateDocumentationFile` gating (`IsPackable != 'false'`) to `Directory.Build.targets`, remove all 17 redundant `CS1591` suppressions, align `AGENTS.md` §4 and §5 with constitution `v1.1.0`, add deterministic `Properties/launchSettings.json` profiles (`5121`/`5122`), and add `tools/pack.ps1` + clean up `tools/pack.sh`.
2. Add non-packable `samples/A2Ui.Gallery.Shared/` consolidating the 3 duplicated 79-example corpus loaders, `#payload=<base64url>` codec (`64 KiB` decoded cap), `ActivityListener` + `MeterListener` telemetry collector, dynamic Kitchen Sink builder, and Host Integration Code snippets.
3. Split `samples/A2Ui.CustomCatalog.Sample` into core (`SampleCustomCatalog` + Composer metadata), `.Avalonia`, and `.Blazor` non-packable projects so Blazor WASM never pulls Avalonia and Avalonia WASM never pulls Blazor.
4. Publish `A2Ui.Blazor.Gallery.Client` statically as `/playground/` (`playground.html`, `environment: "StandalonePlayground"`, relative `examples.json`, strict `<meta>` CSP) without impacting server-hosted `/wasm` and `/auto`.
5. Keep `src/A2Ui.Composer*` untouched (`0.2.0-preview.1`); implement direct-open notices, opt-in `?catalog=sample`, and native `DecompressionStream("gzip")` loaders strictly inside the two sample WASM Composer hosts.
6. Add `tools/composer-dev.mjs` (Node `24`, `.composer-src/` cached build, single loopback origin `http://127.0.0.1:4200`), update `.github/workflows/pages.yml` and `tools/assemble-pages.{sh,ps1}` (same-origin GA4-stripped `/composer/`, stale fingerprint/Brotli purge, `{{VERSION}}` stamping), update `GitHubPagesStaticSiteE2eTests`, and add `README.md` / `docs/getting-started.md` / `site/index.html` onboarding backed by compiling parity tests.

## Technical Context

**Language/Version**: C# 14 on `.NET 11.0.101` SDK (`global.json`, `latestMinor`) targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`); JavaScript ES modules (Node `24` via `.nvmrc` and `tests/composer-pin.json` for local Composer tooling and Pages build only); PowerShell 5.1+ / Bash scripts

**Primary Dependencies**: Existing repository packages via `Directory.Packages.props` (`Avalonia` `12.2.2`, `Microsoft.AspNetCore.Components.WebAssembly`, `Microsoft.Extensions.DependencyInjection`, `CommunityToolkit.Mvvm`, Serilog); pinned upstream `a2ui-project/composer` (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`, Yarn `4.5.0`) for Composer validation and Pages `/composer/` only

**Storage**: File-based static JSON assets (`catalog.json`, `examples.json`, `composer-config.json`), gitignored `.composer-src/` cache, local NuGet feed (`artifacts/local-feed`); no database

**Testing**: xUnit v3 on Microsoft Testing Platform (MTP); `A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Composer.Tests`, `A2Ui.Renderer.ContractTests` (Tier 0/1); `A2Ui.Blazor.E2E.Tests` (Tier 2 Playwright + AxeCore); `A2Ui.Wasm.E2E.Tests` (Tier 3 WASM + `Layer=PagesStaticSite`); `tools/verify-real-composer.mjs`

**Target Platform**: Windows / Linux / macOS desktop (`Avalonia`), ASP.NET Core Blazor (`Server`, `WebAssembly`, `Auto`), trimmed static WebAssembly (`net10.0` / `net10.0-browser`), GitHub Pages static HTTP hosting

**Project Type**: Multi-package `.NET 10` UI library repository with developer tooling, interactive sample Galleries, WASM Composer hosts, and static GitHub Pages showcase

**Performance Goals**: Repeat `node tools/composer-dev.mjs` startup `<= 10 s`; plain-static cold-start wire transfer reduced `>= 55%` via native gzip (`<= 2.8 MiB` Blazor, `<= 7.5 MiB` Avalonia); default Layer 3 Brotli host budgets preserved (`< 2,240,049` B Blazor, `< 5,423,711` B Avalonia)

**Constraints**: Zero edits to read-only upstream files (`specification/`, `catalogs/basic/v1/`, `conformance/`); strict Blazor CSP (`style-src 'self'`, zero `MarkupString`, zero inline `style=` / `<script>`); 0 KB third-party JS decoders; zero `#if BROWSER` in shared rendering; zero `AgUi.Protocol` in renderers; zero public API breaks in `src/A2Ui.Composer*`; pure `.NET` `A2Ui.slnx` and core CI; Node `24` pin via `.nvmrc` and `node-version-file: .nvmrc`; zero SpecKit planning IDs in source comments

**Scale/Scope**: 79 golden corpus examples, 18 Basic Catalog `v1` components, 2 custom catalog sample components (`MetricCard`, `RatingBar`), 5 library `ActivitySource`s + 1 `Meter` (3 instruments), 26 existing `.csproj` files (18 non-packable) + 3 new non-packable sample `.csproj` files (29 total, 21 non-packable)

## Constitution Check

*GATE: Evaluated against [constitution.md](../../.specify/memory/constitution.md) `v1.1.0` (`cd84e90`). Must pass before Phase 0 research and after Phase 1 design.*

| Principle | Pre-Design | Post-Design | Verification Basis |
|---|---|---|---|
| **I. Upstream Protocol Authority** | PASS | PASS | Zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; `_site/catalogs/basic/v1/catalog.json` copied byte-for-byte; Kitchen Sink derived dynamically from `catalog.json`. |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS | PASS | All 8 `src/` libraries keep `<IsAotCompatible>true</IsAotCompatible>`, `<SupportedPlatform Include="browser" />`, zero `#if BROWSER`, zero `AgUi.Protocol` in renderers, and zero warnings under `TreatWarningsAsErrors=true` in `Release`, pack, publish, and `CI` builds (per `v1.1.0`). Shared gallery helpers live in `samples/A2Ui.Gallery.Shared/`; custom catalog sample split keeps Blazor free of Avalonia and Avalonia free of Blazor. |
| **III. Test-First & Cross-Renderer Verification** | PASS | PASS | Red-green tests for `GalleryPayloadCodec`, `GalleryCorpusLoader`, `QuickstartSnippetTests` parity, and `GitHubPagesStaticSiteE2eTests`; Tier 0/1 stay browser-free; Tier 2 Blazor E2E, Tier 3 WASM E2E, `Layer=PagesStaticSite`, and `verify-real-composer.mjs` cover UI/WASM/Pages changes. |
| **IV. Security, Strict CSP & Input Safety** | PASS | PASS | `playground.html` registered in `ArchitectureInvariantTests.StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`; zero `MarkupString` / inline `style=` / inline `<script>`; `64 KiB` decoded cap on `#payload=`; GA4 stripped from `/composer/`; strict `frame-ancestors` in `composer-dev.mjs`; `composer-config.json` origin allowlist locked in `_site/`. |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS | PASS | No `.NET Aspire`, no vendored Brotli JS, no duplicate workbenches inside Composer hosts, zero edits to `src/A2Ui.Composer*` (`0.2.0-preview.1` unchanged), `lock-step:a2ui` held at `0.6.0`. |
| **VI. Observability & Public API Hygiene** | PASS | PASS | `GenerateDocumentationFile=true` retained on all 8 packable `src/` libraries via `Directory.Build.targets` (`IsPackable != 'false'`); in-app telemetry panel keeps `a2ui.surface_id` on spans only (never on metric tags). |

## Project Structure

### Documentation (this feature)

```text
specs/007-dx-inner-loop-composer-and-pages/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── checklists/
│   └── requirements.md
└── contracts/
    ├── gallery-and-playground-contract.md
    ├── composer-dev-and-host-contract.md
    └── pages-and-pack-contract.md
```

### Repository Paths Affected

```text
Directory.Build.props                                  # Release/CI-only warnings-as-errors & code style
Directory.Build.targets                                # GenerateDocumentationFile gated on IsPackable != 'false'
AGENTS.md                                              # §4 & §5 build-strictness wording aligned to constitution v1.1.0
.gitignore                                             # Add /.composer-src/
A2Ui.slnx / A2Ui.Wasm.slnx                             # Register Gallery.Shared & split CustomCatalog.Sample.* projects
README.md                                              # 4-row matrix, SDK note, Hello World snippets, 30s repo map
docs/getting-started.md                                # New adopter quickstart guide
docs/custom-catalogs.md                                # Update project references for split sample
site/index.html                                        # {{VERSION}}, single-renderer local-feed commands, /playground/ + /composer/ links
.github/workflows/pages.yml                            # Node 24 (.nvmrc), SHA-cached Composer build, --composer-dist
tools/
├── pack.sh                                            # Remove dead use-local-packages.sh ref; emit copy-paste add-package cmds
├── pack.ps1                                           # New Windows PowerShell 5.1+ parity script
├── assemble-pages.sh                                  # --composer-dist/--build-composer, /playground/, GA4 strip, purge, {{VERSION}}
├── assemble-pages.ps1                                 # -ComposerDist/-BuildComposer parity with .sh
└── composer-dev.mjs                                   # Single-origin loopback real Composer dev proxy
samples/
├── A2Ui.Gallery.Shared/                               # New non-packable corpus, payload codec, telemetry, Kitchen Sink, code snippets
├── A2Ui.CustomCatalog.Sample/                         # Core models + catalog.json + Composer metadata (zero renderer refs)
├── A2Ui.CustomCatalog.Sample.Avalonia/                # Avalonia adapter + AddSampleCustomCatalog
├── A2Ui.CustomCatalog.Sample.Blazor/                  # Blazor Razor adapter + CSS + AddSampleCustomCatalog
├── A2Ui.Avalonia.Gallery/                             # Parity UI: Live JSON, #payload=, stepper, telemetry, Kitchen Sink, toggles
├── A2Ui.Blazor.Gallery/                               # --export-examples CLI, uses Gallery.Shared, removes duplicated wwwroot assets
├── A2Ui.Blazor.Gallery.Client/                        # Shared wwwroot, playground.html, playground-boot.js, relative examples.json, parity UI
├── A2Ui.Blazor.Composer.Host/                         # launchSettings.json (5121), ?catalog=sample, host-boot.js gzip + notice
└── A2Ui.Avalonia.Composer.Host/                       # launchSettings.json (5122), ?catalog=sample, main.js gzip + notice
tests/
├── A2Ui.Core.Tests/ArchitectureInvariantTests.cs      # Register playground.html strict CSP check
├── A2Ui.Renderer.ContractTests/Suites/GalleryCorpusLoader.cs # Delegate/replace with A2Ui.Gallery.Shared
├── A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs      # Compiling Avalonia Hello World + doc parity test
├── A2Ui.Blazor.Tests/QuickstartSnippetTests.cs        # Compiling Blazor Hello World + doc parity test
├── A2Ui.Blazor.E2E.Tests/                             # Verify /wasm, /auto telemetry & zero CSP violations
└── A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs # Same-origin /composer/, gzip >=55%, notices, 1 wasm, {{VERSION}}, /playground/
```

*(Plus removing `<NoWarn>$(NoWarn);CS1591</NoWarn>` — keeping `MTP0001` where present — across all 17 non-packable `samples/` and `tests/` `.csproj` files.)*

**Structure Decision**: Reuse the existing multi-project `.NET` solution structure (`A2Ui.slnx` + `A2Ui.Wasm.slnx`), adding only non-packable sample helper/adapter projects under `samples/` to preserve `src/` NuGet purity, isolate Avalonia vs. Blazor WASM dependency graphs, and eliminate 3-way corpus loader duplication. Zero changes to `src/` library packages.

## Complexity Tracking

No Constitution Check violations.

*(Non-violation structural note: splitting `samples/A2Ui.CustomCatalog.Sample` into core + `.Avalonia` + `.Blazor` and introducing `samples/A2Ui.Gallery.Shared` adds 3 non-packable sample projects solely to prevent cross-renderer dependency pollution in trimmed WASM hosts and eliminate 3-way corpus loader duplication.)*
