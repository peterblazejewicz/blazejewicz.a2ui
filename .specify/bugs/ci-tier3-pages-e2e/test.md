# Bug Verification: CI Tier 3 WASM E2E executes PagesStaticSite smoke test without required build artifacts

- **Slug**: ci-tier3-pages-e2e
- **Tested**: 2026-12-29
- **Assessment**: ./assessment.md
- **Fix**: ./fix.md
- **Result**: partial

## Summary

All local validation checks passed with zero regressions: Tier 3 WASM E2E now excludes `Layer=PagesStaticSite` and runs exactly the two `Layer=WasmHost` tests (with both names recorded in MTP's detailed log file), while `Layer=PagesStaticSite` still passes when executed against a freshly assembled bundle via `A2UI_PAGES_SITE_DIR`. The result is marked `partial` because remote GitHub Actions execution (including `pages.yml` steps past `Configure GitHub Pages` through `deploy-pages` -> HTTP 200 and PR-triggered `pages.yml` / `ci.yml` runs) and clean-checkout missing-artifact `Assert.Skip` execution have not yet been run.

## Checks Performed

| Check | Command / Action | Result | Notes |
|-------|------------------|--------|-------|
| Reproduction (post-fix) | `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite --output Detailed` + inspect `TestResults/A2Ui.Wasm.E2E.Tests_net10.0_x64.log` | pass | Exit 0; Passed: 2, Failed: 0, Skipped: 0 (18s 262ms). Log confirmed `blazor=True`, `avalonia=True`, `pages=False`. |
| New / updated tests (missing-artifact `Assert.Skip` guards) | `GitHubPagesStaticSiteE2eTests.ResolveOrAssembleSite()` without Playground / Gallery / Composer artifacts | skipped | Avoided deleting existing local publish outputs and `.composer-src`. |
| `pages.yml` static-site smoke test | `tools/assemble-pages.ps1 -Output <tmp> -SkipPublish` + `A2UI_PAGES_SITE_DIR=<tmp>` + `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite --output Detailed` | pass | Exit 0; Passed: 1, Failed: 0, Skipped: 0 (16s 944ms). Log confirmed `GitHubPagesStaticSite_PassesPlainStaticSmokeAndSecurityChecksAsync`. Temp dir removed; stale local `_site/` untouched. |
| Regression suite + format / build | `pwsh -NoProfile -File tools/verify.ps1 -Wasm` | pass | Exit 0 on rerun after one unrelated timing flake in `A2Ui.Avalonia.Tests` (`VideoCatalogEntry_SafePosterUrl_LoadsThumbnailCardAndPreservesBase64SummaryAsync`); 0 warnings, 0 errors. |
| Lint / syntax / regex checks | `python` `yaml.safe_load` + structural assertions on `.github/workflows/{ci,pages}.yml`, PR path-filter regex matrix, and `bash -n tools/verify.sh` | pass | Exit 0 (`WORKFLOW_YAML_AND_REGEX_OK`, `BASH_SYNTAX_OK`). |
| Remote GitHub Actions execution | Push to GitHub; run `ci.yml` `tier3-wasm-e2e`, PR `pages.yml` build-only run, and `main` `pages.yml` deploy past `Configure GitHub Pages` -> HTTP 200 | not-run | Requires pushing changes to GitHub and executing workflows on GitHub Actions runners. |

## Output Excerpts

Workflow YAML, structural assertions, regex matrix, and `tools/verify.sh` syntax:
```text
WORKFLOW_YAML_AND_REGEX_OK
BASH_SYNTAX_OK
```

`pwsh -NoProfile -File tools/verify.ps1 -Wasm` (final rerun; exit 0):
```text
verify: format (A2Ui.slnx): ok
verify: build (A2Ui.slnx Release): ok
Passed! - Failed: 0, Passed: 86, Skipped: 0, Total: 86, Duration: 254ms - AgUi.Protocol.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 18, Skipped: 0, Total: 18, Duration: 333ms - A2Ui.AgUi.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 75, Skipped: 0, Total: 75, Duration: 1s 071ms - A2Ui.Composer.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 1892, Skipped: 387, Total: 2279, Duration: 1s 695ms - A2Ui.Core.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 208, Skipped: 0, Total: 208, Duration: 1s 871ms - A2Ui.Blazor.Tests.dll (net10.0|x64)
Passed! - Failed: 0, Passed: 856, Skipped: 1, Total: 857, Duration: 10s 543ms - A2Ui.Avalonia.Tests.dll (net10.0|x64)
verify: format (A2Ui.Wasm.slnx): ok
verify: publish Blazor WASM Composer host: ok
verify: publish Avalonia WASM Composer host: ok
verify: build WASM E2E tests: ok
Passed! - Failed: 0, Passed: 2, Skipped: 0, Total: 2, Duration: 15s 905ms - A2Ui.Wasm.E2E.Tests.dll (net10.0|x64)
verify: all steps passed
```

Note on initial run flake (unrelated to this diff; passed on rerun):
```text
failed Blazejewicz.A2Ui.Avalonia.Tests.Catalog.MarkdownAndMediaParityTests.VideoCatalogEntry_SafePosterUrl_LoadsThumbnailCardAndPreservesBase64SummaryAsync (24ms)
  Assert.Same() Failure: Values are not the same instance
```

Exact CI Tier 3 command + MTP log check:
```text
Passed! - Failed: 0, Passed: 2, Skipped: 0, Total: 2, Duration: 18s 262ms - A2Ui.Wasm.E2E.Tests.dll (net10.0|x64)
TIER3_LOG_CHECK: blazor=True avalonia=True pages=False
```

Exact `pages.yml` `Layer=PagesStaticSite` command + MTP log check:
```text
assemble-pages: assembled C:\Users\peter\AppData\Local\Temp\a2ui-pages-test-25cda7c763044fb7b50b91fb21b08e6d (base URL: https://peterblazejewicz.github.io/blazejewicz.a2ui, version: 0.8.0, composer: included)
Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1, Duration: 16s 944ms - A2Ui.Wasm.E2E.Tests.dll (net10.0|x64)
PAGES_LOG_CHECK: pages=True
ALL_LOCAL_VALIDATION_CHECKS_PASSED
```

## Residual Risks

- `Deploy GitHub Pages Showcase` (`.github/workflows/pages.yml`) steps after `Configure GitHub Pages` (`corepack enable`, `a2ui-project/composer` checkout/Yarn build, `assemble-pages.sh`, Playwright Chromium smoke test, `upload-pages-artifact`, `deploy-pages`) have never executed on GitHub Actions runners and remain unverified until pushed and run remotely.
- Fork pull request token permissions with workflow-level `permissions: pages: write` / `id-token: write` in `pages.yml` rely on `if: github.event_name != 'pull_request'` gates on `configure-pages`, `upload-pages-artifact`, and `deploy`; this has not yet been tested on a real PR.
- `composer_cache` reuse between `main` and `pull_request` runs depends on matching fallback `base_path` (`/blazejewicz.a2ui`) and remains to be confirmed in GitHub Actions logs.
- The three new `Assert.Skip` prerequisite guards in `GitHubPagesStaticSiteE2eTests.ResolveOrAssembleSite()` were not exercised against a scratch checkout missing Playground, Gallery, or Composer artifacts.
- `tools/verify.sh` was syntax-checked (`bash -n`) rather than executed end-to-end on Linux/macOS (local environment is Windows).
- An unrelated timing flake occurred once in `A2Ui.Avalonia.Tests` (`VideoCatalogEntry_SafePosterUrl_LoadsThumbnailCardAndPreservesBase64SummaryAsync`); it passed on immediate rerun (`856/856` non-skipped tests).

## Recommendation

Hold closure — local verification passed cleanly with `Layer=PagesStaticSite` excluded from Tier 3 and still passing independently, and the MTP `TestResults/*.log` output matches the new `if: failure()` log-printing steps. Push the changes to GitHub, confirm `CI` (`tier3-wasm-e2e`) passes 2/2, run `Deploy GitHub Pages Showcase` (`pages.yml`) end-to-end on `main` (verifying HTTP 200 on the published GitHub Pages URL), and observe a pull request verifying `pages.yml` runs `build` without deploying and reuses `composer_cache`.
