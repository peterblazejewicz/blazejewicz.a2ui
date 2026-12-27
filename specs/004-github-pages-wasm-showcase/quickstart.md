# Quickstart Validation Guide: GitHub Pages Static WASM Showcase

**Feature**: `004-github-pages-wasm-showcase` | **Date**: 2026-12-27 | **Contracts**: [static-site-layout-contract.md](contracts/static-site-layout-contract.md), [static-security-and-pages-workflow-contract.md](contracts/static-security-and-pages-workflow-contract.md)

Use this guide after implementation to verify the static showcase bundle, plain-static-server smoke suite, and repository gates end-to-end.

## Prerequisites

- .NET SDK pinned by `global.json` (`11.0.101`, `rollForward: latestMinor`)
- `wasm-tools-net10` workload:
  ```bash
  dotnet workload install wasm-tools-net10
  ```
- Playwright Chromium installed once for `A2Ui.Wasm.E2E.Tests`:
  ```bash
  dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release
  pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
  ```
- Zero Node.js required for `_site/` assembly, Tier 0/1, or Tier 3 `Layer=PagesStaticSite`.

## 1. Assemble `_site/` Locally

Windows (PowerShell):
```powershell
pwsh tools/assemble-pages.ps1 -Output _site -BaseUrl https://peterblazejewicz.github.io/blazejewicz.a2ui
```

Linux / macOS (Bash):
```bash
bash tools/assemble-pages.sh --output _site --base-url https://peterblazejewicz.github.io/blazejewicz.a2ui
```

Expected result:
- Exit code `0` with all self-checks passing (`.nojekyll`, no unreplaced `{{SITE_BASE_URL` tokens, `_framework/` in both hosts, verbatim `catalogs/basic/v1/catalog.json`, published `composer-config.json` locked to `["https://a2ui-project.github.io"]`).
- Layout matches [static-site-layout-contract.md](contracts/static-site-layout-contract.md).

## 2. Run the Plain-Static-Server Smoke Test

Windows (PowerShell):
```powershell
$env:A2UI_PAGES_SITE_DIR = (Resolve-Path _site).Path
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite
Remove-Item Env:A2UI_PAGES_SITE_DIR
```

Linux / macOS (Bash):
```bash
A2UI_PAGES_SITE_DIR="$PWD/_site" dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite
```

Expected result:
- `brotliResponses == 0`, zero custom HTTP headers, zero CSP/page/console errors.
- Uncompressed cold-start byte totals printed for both `/blazor-composer/` and `/avalonia-composer/` (record these in `docs/composer-dx.md`).
- Full `FR-006` / `FR-009` flow passes on both hosts, plus untrusted-origin rejection against unmodified `_site/`.

## 3. Run Full Repository Verification Gate

Windows:
```powershell
./tools/verify.ps1 -Wasm
```

Linux / macOS:
```bash
bash tools/verify.sh --wasm
```

Expected result:
- Zero warnings/errors across formatting, Release build, Tier 0/1 tests (including new HTML/CSP invariants and existing `NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows`), trimmed WASM publishes, existing Layer 3 compressed-budget tests (`< 2,240,049` B Blazor; `< 5,423,711` B Avalonia), and `Layer=PagesStaticSite`.

## 4. Verify No Version Bumps or Upstream Edits

```bash
git diff --stat -- specification/ catalogs/basic/v1/ conformance/ Directory.Build.props src/A2Ui.Composer*/*.csproj
```

Expected result: empty diff (`lock-step:a2ui` stays `0.5.0`; preview Composer packages stay `0.2.0-preview.1`; upstream read-only trees untouched).

## 5. Post-Merge Live GitHub Pages Check (One-Time Setup + Smoke)

1. In GitHub Repository Settings → **Pages** → **Source**, select **GitHub Actions**.
2. Trigger `.github/workflows/pages.yml` (push to `main` or `workflow_dispatch`).
3. Confirm `https://peterblazejewicz.github.io/blazejewicz.a2ui/` serves the landing page, `.wasm` returns `application/wasm`, `_framework/` assets return HTTP 200, and all 4 deep links open cleanly inside `https://a2ui-project.github.io/composer/?renderer=...` with zero Local Network Access prompts and zero CSP/console errors.
