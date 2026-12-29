# Bug Fix: CI Tier 3 WASM E2E executes PagesStaticSite smoke test without required build artifacts

- **Slug**: ci-tier3-pages-e2e
- **Fixed**: 2026-12-29
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

Excluded `Layer=PagesStaticSite` from Tier 3 WASM E2E runs in CI, local verification scripts, and repository docs so Tier 3 runs only the Composer host tests matching its published inputs, and updated `pages.yml` to run its build and `Layer=PagesStaticSite` smoke test on pull requests without configuring Pages, uploading artifacts, or deploying. Also added prerequisite `Assert.Skip` guards in `GitHubPagesStaticSiteE2eTests.ResolveOrAssembleSite()` when `A2UI_PAGES_SITE_DIR` is unset, enabled `--output Detailed` on the `A2Ui.Wasm.E2E.Tests` CI invocations, and added `if: failure()` steps to print `TestResults/*.log` so failing test names appear directly in GitHub Actions logs.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `.github/workflows/ci.yml` | modified | Narrowed `tier3-wasm-e2e` PR path regex to drop `site` and `pages.yml`, added `--filter-not-trait Layer=PagesStaticSite --output Detailed`, and added `Print WASM E2E test log on failure`. |
| `.github/workflows/pages.yml` | modified | Added `pull_request:` trigger, PR-isolated `concurrency`, `fetch-depth: 2` + `Detect relevant path changes` step (excluding unused `A2Ui.slnx`), step gates for PR runs, skipped `configure-pages` / `upload-pages-artifact` / `deploy` on PRs, added `--output Detailed`, and added `Print Pages static-site smoke test log on failure`. |
| `tools/verify.ps1` | modified | Added `'--filter-not-trait', 'Layer=PagesStaticSite'` to the `-Wasm` Tier 3 step. |
| `tools/verify.sh` | modified | Added `--filter-not-trait Layer=PagesStaticSite` to the `--wasm` Tier 3 step. |
| `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` | modified | Added `Assert.Skip` guards in `ResolveOrAssembleSite()` for missing Playground WASM publish output, `A2Ui.Blazor.Gallery` Release build output, and cached Composer bundle when `A2UI_PAGES_SITE_DIR` is unset. |
| `AGENTS.md` | modified | Added `--filter-not-trait Layer=PagesStaticSite` to the canonical Tier 3 command. |
| `CONTRIBUTING.md` | modified | Updated item 6 description for `-Wasm` / `--wasm` to reflect excluding `Layer=PagesStaticSite` and point to `docs/composer-dx.md`. |

## Diff Highlights

`.github/workflows/ci.yml`:
```yaml
-          if echo "$changed" | grep -qE '^(src|samples|tests|catalogs|site|tools)/|^(Directory\.Build\.(props|targets)|Directory\.Packages\.props|global\.json|A2Ui\.Wasm\.slnx|\.github/workflows/(ci|pages)\.yml)$'; then
+          if echo "$changed" | grep -qE '^(src|samples|tests|catalogs|tools)/|^(Directory\.Build\.(props|targets)|Directory\.Packages\.props|global\.json|A2Ui\.Wasm\.slnx|\.github/workflows/ci\.yml)$'; then
...
-        run: dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E
+        run: dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite --output Detailed
```

`.github/workflows/pages.yml`:
```yaml
concurrency:
  group: ${{ github.event_name == 'pull_request' && format('pages-pr-{0}', github.event.pull_request.number) || 'pages' }}
  cancel-in-progress: ${{ github.event_name == 'pull_request' }}
```
Gated `actions/configure-pages@v5`, `actions/upload-pages-artifact@v3`, and the `deploy` job with `if: github.event_name != 'pull_request'`, and gated build/test steps on `github.event_name != 'pull_request' || steps.changes.outputs.run_pages == 'true'` (preserving `&& steps.composer_cache.outputs.cache-hit != 'true'` on the Composer build step).

## Tests Added or Updated

- `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs::ResolveOrAssembleSite()` — added prerequisite `Assert.Skip` checks for `playgroundWwwroot`, `galleryAssembly`, and `composerIndex` when `A2UI_PAGES_SITE_DIR` is not set (strict `DirectoryNotFoundException` remains when `A2UI_PAGES_SITE_DIR` is explicitly set).

## Local Verification

- YAML syntax check (`python` `yaml.safe_load` on `.github/workflows/ci.yml` and `.github/workflows/pages.yml`) -> `YAML_OK` (exit 0).
- `pwsh -NoProfile -File tools/verify.ps1 -Wasm` -> exit 0, `verify: all steps passed`:
  - `format (A2Ui.slnx)`: ok
  - `build (A2Ui.slnx Release)`: 0 warnings, 0 errors
  - `AgUi.Protocol.Tests.dll`: Passed: 86, Failed: 0, Skipped: 0
  - `A2Ui.AgUi.Tests.dll`: Passed: 18, Failed: 0, Skipped: 0
  - `A2Ui.Composer.Tests.dll`: Passed: 75, Failed: 0, Skipped: 0
  - `A2Ui.Blazor.Tests.dll`: Passed: 208, Failed: 0, Skipped: 0
  - `A2Ui.Core.Tests.dll`: Passed: 1892, Failed: 0, Skipped: 387
  - `A2Ui.Avalonia.Tests.dll`: Passed: 856, Failed: 0, Skipped: 1
  - `A2Ui.Avalonia.VisualTests.dll` / `A2Ui.Blazor.E2E.Tests.dll`: 0 executed (excluded by Tier 0/1 filter)
  - `format (A2Ui.Wasm.slnx)`: ok
  - `publish Blazor WASM Composer host`: ok
  - `publish Avalonia WASM Composer host`: ok
  - `build WASM E2E tests`: 0 warnings, 0 errors
  - `test Tier 3 WASM E2E` (`--filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite`): Passed: 2, Failed: 0, Skipped: 0 (15s 298ms)
- `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite --output Detailed` -> exit 0, Passed: 2, Failed: 0, Skipped: 0 (15s 122ms).
- `.\tests\A2Ui.Wasm.E2E.Tests\bin\Release\net10.0\A2Ui.Wasm.E2E.Tests.exe --filter-trait Layer=PagesStaticSite --output Detailed` against a freshly assembled temp site (`tools/assemble-pages.ps1 -Output <tmp> -SkipPublish`) -> exit 0, Passed: 1, Failed: 0, Skipped: 0 (16s 159ms; `blazor-composer` `_framework`: 2,884,542 B gzip / 55.5% reduction, `avalonia-composer` `_framework`: 7,265,940 B gzip / 60.0% reduction, 0 Brotli).
- Direct exe check `.\tests\A2Ui.Wasm.E2E.Tests\bin\Release\net10.0\A2Ui.Wasm.E2E.Tests.exe --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite --output Detailed` -> confirmed exact 2 test names: `BlazorWasmComposerHost_MeetsAcceptanceSecurityAndSizeBudgetAsync` (6s 626ms) and `AvaloniaWasmComposerHost_MeetsAcceptanceSecurityAndSizeBudgetAsync` (8s 111ms); Passed: 2, Failed: 0, Skipped: 0.
- Post-review re-verification after applying all 3 `cupid-reviewer` findings:
  - YAML syntax check (`python` `yaml.safe_load` on `.github/workflows/ci.yml` and `.github/workflows/pages.yml`) -> `YAML_OK` (exit 0).
  - `dotnet format A2Ui.Wasm.slnx --verify-no-changes` -> `FORMAT_WASM_OK` (exit 0).
  - `dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --tl:off` -> 0 warnings, 0 errors (3.22s).
  - `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite --output Detailed` -> exit 0, Passed: 2, Failed: 0, Skipped: 0 (17s 345ms).
- Note on stale local `_site/`: running `Layer=PagesStaticSite` against the pre-existing local `_site` directory (dated 2026-12-28, missing `images/`) failed with `Expected at least 4 showcase img[src] elements on landing page, found 0`; assembling into a fresh temp directory passed cleanly. The pre-existing `_site` directory was left untouched.

## Deviations from Assessment

- **Tier 3 failure reporting**: Chose option `(a)` from the `spec-fact-check` decision item — added `--output Detailed` to `.github/workflows/ci.yml` and `.github/workflows/pages.yml` instead of mirroring `tier2-browser-e2e`'s `upload-artifact` block (which points to `TestResults/` without `--report-xunit-trx`), and paired it with `if: failure()` steps that print `TestResults/*.log` to console stdout.
- **Narrowed `ci.yml` PR path filter**: Removed `site` and `pages.yml` from `.github/workflows/ci.yml:109` because `.github/workflows/pages.yml` now handles PR checks for those paths directly.
- **No `Assert.Skip` behavior test added**: The new prerequisite guards in `ResolveOrAssembleSite()` were not exercised against a deleted-artifacts scratch checkout in this run to avoid deleting existing local build outputs (`samples/*/publish/wwwroot` and `.composer-src`).

## Follow-ups

- After pushing this fix to `main`, run/verify `Deploy GitHub Pages Showcase` (`pages.yml`) end-to-end on GitHub Actions (confirming all steps after `Configure GitHub Pages` succeed and the published site returns HTTP 200).
- Confirm on the first pull request that `pages.yml` runs `build` without calling `configure-pages`, `upload-pages-artifact`, or `deploy`, and reuses the `composer_cache` key from `main`.
