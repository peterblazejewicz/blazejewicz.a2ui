# Quickstart Validation Guide

**Feature**: `011-docs-onboarding-fixes` | **Date**: 2026-12-30 | **Plan**: [plan.md](plan.md)

Use this guide to validate the implemented changes end-to-end. Details live in [data-model.md](data-model.md) and [contracts/](contracts/).

## Prerequisites

- `.NET SDK 11.0.101` (`global.json`)
- `.NET 10` runtime + `ASP.NET Core 10` runtime (or `.NET 10` SDK)
- PowerShell 7+ (`pwsh`) or Bash; `wasm-tools-net10` workload and Playwright Chromium for static-site E2E checks

## 1. Standard Repository Verification (Tier 0 + Tier 1)

```powershell
# PowerShell 7+ (or bash tools/verify.sh)
pwsh -NoProfile -File tools/verify.ps1
```

Expected: format clean, zero Release warnings/errors, all Tier 0/1 suites pass (zero-test `"Failed! - Total: 0"` lines for excluded E2E/Visual projects are normal under `--ignore-exit-code 8`).

## 2. Targeted Feature Checks (MTP Filter Syntax)

```powershell
dotnet test tests/A2Ui.Core.Tests --configuration Release --no-build -- --filter-query "/*/*/ArchitectureInvariantTests/*"
dotnet test tests/A2Ui.Avalonia.Tests --configuration Release --no-build -- --filter-query "/*/*/QuickstartSnippetTests/*"
dotnet test tests/A2Ui.Blazor.Tests --configuration Release --no-build -- --filter-query "/*/*/QuickstartSnippetTests/*"
dotnet test tests/A2Ui.Blazor.Tests --configuration Release --no-build -- --filter-query "/*/*/GalleryWorkspaceTests/*"
```

Expected:
- `README.md <= 140` lines, no decorative emojis, live versions match build truth, `src/PackageReadme.md` is NuGet CommonMark-safe, and all relative Markdown links (including `docs/visual-qa.md`) resolve.
- Avalonia quickstart compiles XAML/C# and renders `"Hello A2UI!"`.
- Blazor quickstart compiles, renders `"Hello A2UI!"`, disposes, and re-renders cleanly.
- Playground bUnit tests verify heading split, `v1_0/basic/login-form.json` default, and async `#payload=` preservation (valid + invalid).

## 3. Local-Feed Pack Output Check

```powershell
pwsh -NoProfile -File tools/pack.ps1 -Local -Out artifacts/local-feed
# or: bash tools/pack.sh --local --out artifacts/local-feed
```

Expected: stderr prints a two-source `nuget.config` (`nuget.org` + local feed) and `dotnet add package <id> --version <version>` **without** `--source`; stdout emits only `<id> <version>` lines.

Optional clean-cache smoke check (temporary `NUGET_PACKAGES` directory): create a scratch `net10.0` app with that `nuget.config` and run `dotnet add package Blazejewicz.A2Ui.Avalonia --version <local-version>` (or `Blazor` / `AgUi`) without `--source` to verify transitive restore succeeds.

## 4. Static-Site Assembly and `Layer=PagesStaticSite` E2E

Per [docs/composer-dx.md](../../docs/composer-dx.md#local-assembly-and-smoke-test):

```powershell
dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
pwsh -NoProfile -File tools/assemble-pages.ps1 -Output _site -BuildComposer
$env:A2UI_PAGES_SITE_DIR = (Resolve-Path _site).Path
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite
Remove-Item Env:A2UI_PAGES_SITE_DIR
```

Expected:
- Landing page passes CSP, 4 showcase images, `./composer/` and all required anchors, and all 11 required body tokens.
- Playground displays `"A2UI Blazor Playground"`, `"Login Form"`, and `"Welcome back"`, and preserves `/playground/#payload=...` across async catalog load with zero console/page/CSP errors.
