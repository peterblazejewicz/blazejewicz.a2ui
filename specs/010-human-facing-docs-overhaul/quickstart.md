# Quickstart Validation Guide: Human-Facing Documentation Overhaul

**Feature**: `010-human-facing-docs-overhaul` | **Date**: 2026-12-29 | **Spec**: [spec.md](spec.md)

This guide lists runnable validation scenarios proving the documentation overhaul works end-to-end. Details live in [data-model.md](data-model.md) and [contracts/](contracts/).

---

## Prerequisites

- .NET SDK `11.0.101` (pinned in `global.json`, outputting `net10.0` LTS)
- PowerShell (`pwsh` or Windows PowerShell 5.1+) on Windows, or Bash on macOS/Linux
- Optional (for screenshot capture, WASM publish, and static-site E2E):
  - `dotnet workload install wasm-tools-net10`
  - Playwright Chromium: `pwsh tests/A2Ui.Blazor.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium` (and `A2Ui.Wasm.E2E.Tests`)

---

## Scenario 1: Tier 0/1 Verification Gate (Invariants, Quickstarts, Tokens, Zero Warnings)

```powershell
# PowerShell (pwsh or Windows PowerShell 5.1+)
pwsh tools/verify.ps1
```

```bash
# Bash (macOS / Linux)
bash tools/verify.sh
```

**Expected outcomes**:
- `dotnet format A2Ui.slnx --verify-no-changes` passes.
- `dotnet build A2Ui.slnx --configuration Release` succeeds with 0 warnings and 0 errors.
- All 4 new `ArchitectureInvariantTests` pass offline (no-emoji `Rune` scan, live package-table version & `a2ui-project/a2ui` URL freshness, code-stripped relative link integrity, MSBuild-coupled NuGet README hygiene).
- `QuickstartSnippetTests` passes in both `A2Ui.Blazor.Tests` and `A2Ui.Avalonia.Tests` against `README.md`, `docs/getting-started.md`, and `src/PackageReadme.md`.
- `DesignTokenTests` passes against updated `docs/theming.md` and `samples/**/README.md`.
- `README.md` is at most 140 lines.

---

## Scenario 2: Deterministic Screenshot Capture & Framing

1. Capture raw `forms` screenshots into a temporary directory (e.g., `.visual-cache/raw-showcase/`):
   - Avalonia (`ThemeShowcaseCaptureTests`): set `A2UI_VISUAL_CAPTURE_DIR` and `A2UI_VISUAL_FILTER` (single substring match per run, e.g., `forms`, or run separately for `avalonia-fluent2-fluent2-light-forms` and `avalonia-fluent2-composer-dark-forms`), then run `A2Ui.Avalonia.VisualTests` with `--filter-trait Layer=VisualCapture`.
   - Blazor (`ThemeShowcaseCaptureE2eTests`): set `A2UI_VISUAL_CAPTURE_DIR` and run `A2Ui.Blazor.E2E.Tests` with `--filter-trait Layer=VisualCapture` (or filter to `forms`).
2. Frame the 4 target PNGs into `site/images/` using the CLI contract in [contracts/visual-framing-cli.md](contracts/visual-framing-cli.md):
   - `blazor-fluent2-light-forms.png`
   - `avalonia-fluent2-light-forms.png`
   - `blazor-composer-dark-forms.png`
   - `avalonia-composer-dark-forms.png`
3. Run visual unit tests (`VisualDiffTests` including `PngFramingEngine` tests):
   ```powershell
   pwsh tools/verify.ps1 -Visual
   ```

**Expected outcomes**:
- Exit code `0` for all 4 `frame` invocations.
- Each PNG in `site/images/` is `<= 153600` bytes (`150 KiB`) with clean uniform framing.
- `VisualDiffTests` and `A2Ui.Avalonia.VisualTests` pass with 0 failures.

---

## Scenario 3: NuGet `.nupkg` README Packing Verification

```powershell
# Pack lock-step:a2ui packages (5 packages) into artifacts/local-feed
pwsh tools/pack.ps1 -Local
# Or on Bash:
# bash tools/pack.sh --local

# Pack independent preview Composer packages (3 packages) into artifacts/local-feed
dotnet pack src/A2Ui.Composer/A2Ui.Composer.csproj --configuration Release -o artifacts/local-feed
dotnet pack src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj --configuration Release -o artifacts/local-feed
dotnet pack src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj --configuration Release -o artifacts/local-feed
```

Inspect every `.nupkg` zip archive under `artifacts/local-feed` (e.g., via `[System.IO.Compression.ZipFile]::OpenRead`).

**Expected outcomes**:
- All 8 `src/` `.nupkg` archives contain **exactly one** `README.md` entry at the archive root (no duplicates).
- The packed `README.md` content matches `src/PackageReadme.md` byte-for-byte.
- Zero warnings under `Release` pack (including AOT/trimming and XML documentation checks).

---

## Scenario 4: Static Pages Assembly & Playwright E2E

```powershell
pwsh tools/verify.ps1 -Wasm
```

Also verify both `tools/assemble-pages.ps1` and `tools/assemble-pages.sh` populate `_site/images/` identically, and run `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`).

**Expected outcomes**:
- `_site/images/` contains all 4 curated `forms` PNGs alongside `_site/index.html` and `_site/css/site.css`.
- `GitHubPagesStaticSiteE2eTests` verifies HTTP 200 and `naturalWidth > 0` for every `img[src]` element on `site/index.html`, zero external HTTP requests, zero CSP violations, and all existing body-token and `href` assertions (exact strict meta CSP string is verified in Tier 0 by `ArchitectureInvariantTests.StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`).

---

## Scenario 5: Final Full Gate (Before Completing Implementation)

```powershell
pwsh tools/verify.ps1 -E2E -Visual -Wasm
```

**Expected outcomes**:
- Exit code `0`, zero warnings, zero errors across format, Release build, Tier 0/1, Tier 2 Visual, Tier 2 Blazor E2E, and Tier 3 WASM / Pages E2E.
- `git diff -- specification/ catalogs/basic/v1/ conformance/ LICENSE` produces empty output.

---

## Labeled Assumptions & Verifying Checks

- **Assumption**: Local workstation has Chromium/Playwright and Skia native libraries to run screenshot capture once and commit the 4 PNGs. *Verified by*: `A2Ui.Avalonia.VisualTests`, `A2Ui.Blazor.E2E.Tests`, and `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`).
- **Assumption**: CI runs `tier3-wasm-e2e` automatically when `site/images/` changes without modifying `.github/workflows/ci.yml`. *Verified by*: existing `^(src|samples|tests|catalogs|site|tools)/` path filter in `.github/workflows/ci.yml`.
- **Assumption**: Offline documentation invariants run without internet access or external CLI tools. *Verified by*: `ArchitectureInvariantTests` in Tier 0 (`tools/verify.ps1` / `tools/verify.sh`).
