# Quickstart Validation Guide: Milestone 7 DX Inner Loop, Composer & Pages

**Feature**: `specs/007-dx-inner-loop-composer-and-pages`  
**Date**: 2026-12-28

Use this guide to validate each vertical slice end-to-end against [spec.md](spec.md), [data-model.md](data-model.md), and [contracts/](contracts/).

## Prerequisites

- `.NET 11.0.101` SDK (via `global.json`) for building this repository; `.NET 10` SDK only for clean consumer smoke checks.
- Optional for WASM / Composer / Pages slices: `dotnet workload install wasm-tools-net10`, Node `24` (matching `.nvmrc`) + Corepack, and Playwright Chromium.

## 1. Inner Loop & Cross-Platform Local Packing (US1)

1. Introduce a harmless style or missing-XML-doc warning in `samples/A2Ui.Blazor.Gallery` and run:
   ```powershell
   dotnet watch --project samples/A2Ui.Blazor.Gallery/A2Ui.Blazor.Gallery.csproj
   ```
   **Expected**: Warning appears in output; build and Hot Reload do **not** abort.
2. Run Release verification with that warning still present:
   ```powershell
   pwsh tools/verify.ps1
   ```
   **Expected**: Fails with non-zero exit code under `TreatWarningsAsErrors` and `EnforceCodeStyleInBuild`. Revert the test warning afterward.
3. Launch the desktop gallery in `Debug`:
   ```powershell
   dotnet run --project samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj
   ```
   **Expected**: Launches cleanly in 1 command with `AvaloniaUI.DiagnosticsSupport` active.
4. Pack locally on Windows PowerShell 5.1+ (or Bash via `bash tools/pack.sh --local`):
   ```powershell
   powershell -NoProfile -File tools/pack.ps1 -Local
   ```
   **Expected**: Exit `0`, 5 verified packages in `artifacts/local-feed`, `<id> <version>` on stdout, copy-paste `dotnet add package` commands on stderr. Run the printed commands inside a fresh temporary `.NET 10` console app (`dotnet new console -f net10.0`) and verify `exit 0` with zero `NU1101`.

## 2. Symmetric Galleries, Telemetry & Static `/playground/` (US2)

1. Open both `A2Ui.Blazor.Gallery` (`/server`, `/wasm`, `/auto`) and `A2Ui.Avalonia.Gallery`.
2. Click Kitchen Sink ("All Basic Catalog Components"), toggle Light/Dark, Fluent 2 ↔ Composer preset (and `Fluent2Theme` ↔ `FluentTheme` on Avalonia), and `A2Ui.CustomCatalog.Sample` (`MetricCard`, `RatingBar`).
3. Paste a valid `v1.0` payload into the Live JSON Playground, step with `Reset` / `+1` / `All`, interact with controls, inspect Action Log + `DataModel` JSON + Telemetry Panel (`Surface.*`, `Renderer.Render`, `a2ui.errors`), and copy/re-open a `#payload=<base64url>` link (plus confirm a `> 64 KiB` decoded payload shows a clean error).
4. Verify the Host Integration Code tab renders Blazor and Avalonia snippets matching `README.md` / `docs/getting-started.md`.
   See [contracts/gallery-and-playground-contract.md](contracts/gallery-and-playground-contract.md).

## 3. Local Real A2UI Composer & `?catalog=sample` (US3)

```bash
node tools/composer-dev.mjs --route /demos
node tools/composer-dev.mjs --custom-catalog --route /gallery
node tools/composer-dev.mjs --published --route /demos
```

**Expected**: Repeat startup `<= 10 s` after initial `.composer-src/` cache, single origin `http://127.0.0.1:4200`, 0 Chrome LNA prompts, 0 `#allow-origin-btn` dialogs, 0 API key required, and `MetricCard` + `RatingBar` visible with `--custom-catalog`. See [contracts/composer-dev-and-host-contract.md](contracts/composer-dev-and-host-contract.md).

## 4. Same-Origin Static GitHub Pages & Native Gzip Loader (US4)

1. Assemble locally (pure `.NET`, or add `-BuildComposer` / `--build-composer` to include `/composer/`):
   ```powershell
   pwsh tools/assemble-pages.ps1 -Output _site -BuildComposer
   ```
2. Run static-site and WASM verification:
   ```powershell
   $env:A2UI_PAGES_SITE_DIR = (Resolve-Path _site).Path
   dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release -- --filter-trait Layer=PagesStaticSite
   ```
   **Expected**: Same-origin `/composer/`, 0 GA4/tracker requests, 0 `#allow-origin-btn` dialogs, 0 console/page errors, `>= 55%` cold-start transfer reduction (`<= 2.8 MiB` Blazor, `<= 7.5 MiB` Avalonia), non-blank top-level notices on `/blazor-composer/` and `/avalonia-composer/`, 1 `dotnet.native.*.wasm` per host, `/playground/` loads cleanly under strict `<meta>` CSP, and stamped version matches `Directory.Build.props`. See [contracts/pages-and-pack-contract.md](contracts/pages-and-pack-contract.md).

## 5. Adopter Front Door & Full Verification Gate (US5)

```powershell
pwsh tools/verify.ps1 -E2E -Wasm
node tools/verify-real-composer.mjs .composer-src/shell/dist/a2ui-composer/browser samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot
```

**Expected**: Zero compiler/analyzer/format warnings, 100% pass across Tier 0/1 (including `QuickstartSnippetTests` parity against `README.md` and `docs/getting-started.md`), Tier 2 Blazor E2E, Tier 3 WASM E2E (within `2,240,049` B / `5,423,711` B Brotli budgets), `Layer=PagesStaticSite`, and `verify-real-composer.mjs`, with zero edits to read-only upstream files.
