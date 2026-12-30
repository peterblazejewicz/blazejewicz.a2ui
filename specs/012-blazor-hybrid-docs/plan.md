# Implementation Plan: Blazor Hybrid Documentation and Package Metadata Coverage

**Branch**: `012-blazor-hybrid-docs` | **Date**: 2026-12-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/012-blazor-hybrid-docs/spec.md`

## Summary

Adopt Option 1 (lean repository, docs-based samples) to surface Blazor Hybrid support (`MAUI`, `WPF`, `WinForms`) and align 2x2 renderer positioning (Blazor = Web + Blazor Hybrid; Avalonia = Desktop + WebAssembly) across `src/A2Ui.Blazor/A2Ui.Blazor.csproj` (`<Description>` and `<PackageTags>`), XML docs in `A2UiBlazorServiceCollectionExtensions.cs` and `BlazorUrlLauncher.cs`, `README.md` (`<= 140` lines), `src/PackageReadme.md`, `docs/getting-started.md` (new `§2.4` concise MAUI recipe with `HostPage` root rule, `MauiUrlLauncher : IUrlLauncher`, `TryDispatchAsync`, WPF/WinForms note, and `§4` `AddA2UiAgUi` `ServiceLifetime.Scoped` clarification), `docs/architecture.md` (2x2 host matrix), `site/index.html` (Quick-Start headings + Blazor card copy, zero layout/CSS edits), and `AGENTS.md` `§3`. Keep `src/A2Ui.AgUi/`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `Directory.Packages.props`, `samples/`, and `.github/workflows/ci.yml` untouched. Add two deterministic unit tests in `tests/A2Ui.Blazor.Tests/BlazorSecurityAndDiTests.cs` pinning `IUrlLauncher` DI override precedence and v1.0 `openUrl` click dispatch under `RendererInfo("WebView", isInteractive: true)`.

## Technical Context

**Language/Version**: C# 14 / .NET SDK `11.0.101` (`global.json`) targeting `net10.0` LTS (`net10.0-browser` for `A2Ui.Avalonia.Composer.Host`), Razor, Markdown (GFM & NuGet CommonMark), HTML

**Primary Dependencies**: Existing repository packages only (zero new NuGet dependencies): `Microsoft.AspNetCore.Components.Web` (`10.0.16`), `Microsoft.Extensions.DependencyInjection` (`10.0.16`), `bunit` (`2.15.2`), `xunit.v3` (`3.2.2`) on MTP, `Microsoft.Playwright` (`1.66.1`)

**Storage**: Git-tracked `.csproj`, `.cs`, `.md`, and `.html` files (zero database or new asset files)

**Testing**: Tier 0/1 (`A2Ui.Core.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Avalonia.Tests` via `tools/verify.{ps1,sh}`), local `.nuspec` verification (`tools/pack.{ps1,sh}`), Tier 3 static-site E2E (`A2Ui.Wasm.E2E.Tests` with `Layer=PagesStaticSite`)

**Target Platform**: .NET 10 consumers across Web (Server, WebAssembly, Auto, Static SSR), Blazor Hybrid (MAUI, WPF, WinForms), and Avalonia (Desktop + WebAssembly); GitHub, NuGet.org, GitHub Pages

**Project Type**: Multi-package .NET SDK documentation, metadata, and DI-contract test update (zero new projects)

**Performance Goals**: Offline Tier 0/1 verification completes cleanly with zero network I/O; `README.md <= 140` lines

**Constraints**: Zero decorative emojis; zero edits to read-only upstream trees (`specification/`, `catalogs/basic/v1/`, `conformance/`); zero edits to `src/A2Ui.AgUi/`; zero runtime code changes in `src/`; zero layout/CSS edits or CSP changes on `site/index.html` (`default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:`); preserve `lock-step:a2ui` (`0.8.0`) and Composer preview (`0.2.0-preview.1`) package separation; preserve verbatim `QuickstartSnippetTests` parity; zero warnings in `Release`/`CI` (`TreatWarningsAsErrors=true`, `GenerateDocumentationFile=true`); no SpecKit IDs in source/XML comments

**Scale/Scope**: 1 `.csproj` metadata edit, 2 XML doc comment edits in `src/A2Ui.Blazor/`, 5 documentation Markdown files (`README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `docs/architecture.md`, `AGENTS.md`), 1 static HTML file (`site/index.html`), 1 test file extended (`BlazorSecurityAndDiTests.cs`)

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle / Standard | Pre-Research | Post-Design | Notes |
| :--- | :---: | :---: | :--- |
| **I. Upstream Protocol Authority** | PASS | PASS | Zero edits to `specification/`, `catalogs/basic/v1/`, or `conformance/`; documented `MauiUrlLauncher` and test payload use v1.0 `"@call": "openUrl"` (no legacy `call` or invalid `"returnType": "void"`). |
| **II. Renderer-Agnostic Core, AOT & Browser Portability** | PASS | PASS | Zero runtime code changes in `src/`; all 8 `src/` libraries retain `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />`; zero MAUI/WPF/WinForms dependencies or `#if BROWSER` divergence introduced. |
| **III. Test-First & Cross-Renderer Verification** | PASS | PASS | Extends `BlazorSecurityAndDiTests.cs` with two deterministic unit tests covering `IUrlLauncher` DI override precedence (`ValidateScopes = true, ValidateOnBuild = true`) and v1.0 `openUrl` dispatch in a `WebView` host; runs `tools/verify.{ps1,sh}`, `tools/pack.{ps1,sh}`, and `Layer=PagesStaticSite` static-site E2E. |
| **IV. Security, Strict CSP & Input Safety** | PASS | PASS | `site/index.html` retains exact strict meta CSP, zero `<script>`/`<style>`/`[style]`, and zero CSS/layout changes; `MauiUrlLauncher` snippet preserves `hasUserActivation`, `url.IsAbsoluteUri`, `{http, https, mailto, tel}` allowlist, and `MediaUrlPolicy` validation. |
| **V. Simplicity, YAGNI & Package Train Discipline** | PASS | PASS | Option 1 keeps repo lean (zero new `.csproj`, `.slnx`, CPM packages, or CI workloads); `<PackageTags>$(PackageTags);blazor-hybrid;maui</PackageTags>` preserves `lock-step:a2ui` tag appended by `Directory.Build.targets`; `src/A2Ui.AgUi/` remains untouched. |
| **VI. Observability & Public API Hygiene** | PASS | PASS | Zero public API signature changes; XML docs in `A2Ui.Blazor` compile cleanly with `GenerateDocumentationFile=true` and zero warnings in `Release`/`CI`. |
| **Technical Standards: Human-facing docs (`v1.2.0`)** | PASS | PASS | Zero decorative emojis; `README.md <= 140` lines; `src/PackageReadme.md` NuGet CommonMark-safe with version-agnostic `Status` column; live versions (`0.8.0`, `0.2.0-preview.1`) preserved; unverified Hybrid engines and behaviors explicitly labeled. |
| **Technical Standards: Source comments & Blazor conventions** | PASS | PASS | Zero planning IDs in XML/C# comments; `MauiUrlLauncher` snippet uses `(string[])[...]` and `.ConfigureAwait(false)` to stay free of `CsWinRT1032` and `CA2007`. |

All gates pass with zero violations and zero complexity exemptions.

## Project Structure

### Documentation (this feature)

```text
specs/012-blazor-hybrid-docs/
├── plan.md                                      # This file
├── research.md                                  # Phase 0 decisions & rationale
├── data-model.md                                # Entities & validation rules
├── quickstart.md                                # End-to-end validation guide
├── contracts/
│   ├── package-metadata-and-di.md               # csproj metadata, XML docs & BlazorSecurityAndDiTests contract
│   └── docs-and-static-site.md                  # README, PackageReadme, getting-started, architecture, site & AGENTS contracts
└── checklists/
    └── requirements.md                          # Spec quality checklist (16/16 passing)
```

### Affected Repository Paths (repository root)

```text
src/
├── PackageReadme.md                             # Update table labels (Web & Blazor Hybrid / Desktop & WebAssembly); keep Status column
└── A2Ui.Blazor/
    ├── A2Ui.Blazor.csproj                       # Update <Description>; append blazor-hybrid;maui via $(PackageTags)
    ├── DependencyInjection/
    │   └── A2UiBlazorServiceCollectionExtensions.cs  # XML doc note for Blazor Hybrid & custom IUrlLauncher override
    └── Services/
        └── BlazorUrlLauncher.cs                 # XML doc note for Hybrid hosts overriding IUrlLauncher before AddA2UiBlazor()
README.md                                        # Aligned table labels + Blazor Hybrid link (<= 140 lines; quick starts untouched)
AGENTS.md                                        # Align §3 A2Ui.Blazor summary line
docs/
├── getting-started.md                           # Package table, new §2.4 Blazor Hybrid MAUI recipe, §4 AddA2UiAgUi Scoped wording
└── architecture.md                              # Add concise 2x2 Renderer Host Matrix table
site/
└── index.html                                   # Update Blazor card copy & Quick-Start headings (zero CSS/layout/CSP changes)
tests/
└── A2Ui.Blazor.Tests/
    └── BlazorSecurityAndDiTests.cs              # Add custom IUrlLauncher DI precedence & openUrl WebView dispatch tests
```

**Structure Decision**: Reuse existing project boundaries exclusively. Zero new `.csproj`, `.slnx`, sample app, package dependency, or CI workflow files are added; `src/A2Ui.AgUi/` and all read-only upstream directories remain untouched.

## Complexity Tracking

No Constitution Check violations and no complexity exemptions.
