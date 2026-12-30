# Quickstart Validation Guide: Blazor Hybrid Documentation and Package Metadata Coverage

**Feature**: `012-blazor-hybrid-docs` | **Date**: 2026-12-30 | **Plan**: [plan.md](plan.md)

Use these commands after implementation to verify every contract in [contracts/](contracts/) and every success criterion in [spec.md](spec.md).

## Prerequisites

- .NET SDK `11.0.101` (pinned via `global.json`; outputs `net10.0` LTS)
- `.NET 10` runtime (including ASP.NET Core 10 runtime) for running tests and samples
- For static-site validation (`Layer=PagesStaticSite`): `wasm-tools-net10` workload and Playwright Chromium (see `docs/composer-dx.md`)
- PowerShell (`pwsh` or Windows PowerShell 5.1+) on Windows, or Bash on macOS/Linux

## 1. Standard Verification Gate (Format, Release Build + XML Docs, Tier 0/1 Tests)

```powershell
# PowerShell 7+ (pwsh)
pwsh -NoProfile -File tools/verify.ps1

# Windows PowerShell 5.1+
powershell -NoProfile -File tools/verify.ps1
```

```bash
# Bash (macOS / Linux)
bash tools/verify.sh
```

**Expected outcome**: Exit code `0`, zero warnings (including XML doc generation under `TreatWarningsAsErrors=true` for `src/A2Ui.Blazor/`), `ArchitectureInvariantTests` passing (`Readme_DoesNotExceedMaximumLineCount`, `PackageReadme_IsNuGetCommonMarkSafe`, `StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`, `LivingDocs_MatchBuildVersionsAndUpstreamUrls`, `OwnedMarkdownDocs_HaveValidRelativeLinks`, `OwnedDocsAndComments_DoNotContainDecorativeEmojis`, `ProjectFiles_TargetFrameworks_StayOnNet10`), `QuickstartSnippetTests` passing across both renderers, and both new `IUrlLauncher` override tests passing in `A2Ui.Blazor.Tests`.

## 2. Targeted Test Filter Check (Fast Inner Loop)

Note: MTP requires `--filter-query` after `--` (legacy `--filter` is ignored).

```powershell
dotnet test tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj --configuration Release --no-build -- --filter-query "/*/Blazejewicz.A2Ui.Blazor.Tests/BlazorSecurityAndDiTests/*"
dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-query "/*/Blazejewicz.A2Ui.Core.Tests/ArchitectureInvariantTests/*"
```

**Expected outcome**: Both `AddA2UiBlazor_CustomIUrlLauncherRegisteredBefore_TakesPrecedenceOverDefault` and `A2UiSurface_OpenUrlButton_DispatchesToCustomIUrlLauncherInWebViewHostAsync` pass; all architecture invariants pass.

## 3. Local NuGet Pack & `.nuspec` Metadata Check

```powershell
# Pack locally (Windows PowerShell 5.1+ / pwsh)
powershell -NoProfile -File tools/pack.ps1 -Local
```

```bash
# Bash (macOS / Linux)
bash tools/pack.sh --local
```

Inspect the generated `Blazejewicz.A2Ui.Blazor.*.nupkg` `.nuspec` entry to verify:
- `<description>` includes `Blazor Hybrid` (`MAUI, WPF, WinForms`)
- `<tags>` contains inherited tags (`a2ui`, `blazor`, etc.), `blazor-hybrid`, `maui`, and `lock-step:a2ui`
- Exact `[version]` dependency pin on `Blazejewicz.A2Ui.Core` is intact

## 4. Static-Site Verification (`site/index.html`)

Assemble the static site locally and run `Layer=PagesStaticSite` E2E checks (requires `wasm-tools-net10` and Playwright Chromium):

```powershell
pwsh -NoProfile -File tools/assemble-pages.ps1 -Output _site -BuildComposer
$env:A2UI_PAGES_SITE_DIR = (Resolve-Path _site).Path
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release -- --filter-trait Category=E2E --filter-trait Layer=PagesStaticSite
```

**Expected outcome**: Exit code `0`, zero CSP violations, zero `<script>`/`<style>`/`[style]` elements, all 4 showcase images decoded, all required deep links and body tokens present (`"Core included transitively"`, version tokens, `"canvas"`, `"ARIA"`, `"WCAG 2.2 AA"`). Clean up `_site/` (gitignored) afterward if desired.

## 5. Lean-Repo Check

```powershell
git diff --stat
```

**Expected outcome**: Zero modifications to `src/A2Ui.AgUi/`, `A2Ui.slnx`, `A2Ui.Wasm.slnx`, `Directory.Build.*`, `Directory.Packages.props`, `.github/workflows/ci.yml`, `site/css/site.css`, `samples/`, `specification/`, `catalogs/basic/v1/`, or `conformance/`.
