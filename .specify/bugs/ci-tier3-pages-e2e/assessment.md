# Bug Assessment: CI Tier 3 WASM E2E executes PagesStaticSite smoke test without required build artifacts

- **Slug**: ci-tier3-pages-e2e
- **Created**: 2026-12-29
- **Source**: pasted text
- **Verdict**: valid
- **Severity**: high

## Report (verbatim or summarized)

From pasted workflow failure summary:

> GitHub Pages is enabled correctly, with GitHub Actions as the source, but the site is still a 404 because nothing has been deployed yet. Both workflows from your push failed, for unrelated reasons.
>
> | Workflow | Result | Cause | Fix |
> |---|---|---|---|
> | Deploy GitHub Pages Showcase | Failed at "Configure GitHub Pages" | It ran before you enabled Pages | Re-run it |
> | CI | 5 of 6 jobs passed; Tier 3 (trimmed WASM hosts E2E) failed 1 of 3 tests | A gap in ci.yml | Needs a code change; a re-run will fail again |
>
> Pages: the steps after "Configure GitHub Pages" have never run on GitHub, so the re-run could still turn up something new.
>
> CI: Tier 3 runs every `Category=E2E` test, including the static-site test, which assembles the whole showcase site. That needs the Playground's published output, but the job only publishes the two Composer hosts. With the same inputs in a scratch clone, I got:
>
> `assemble-pages: missing Playground WASM publish output`
>
> The CI log doesn't name the failed test, so matching it to this error is my inference, though a strong one. Publishing the Playground wouldn't be enough either, because the test also needs the Composer bundle, which Tier 3 never builds.
>
> Suggested CI fix: add `--filter-not-trait Layer=PagesStaticSite` to the Tier 3 test command in `ci.yml`. The Pages workflow already builds everything that test needs and runs it before deploying. The catch is that Pages only runs on `main`, so pull requests wouldn't get the static-site check. If you want it there too, the Pages build job could also run on pull requests, without deploying.

## Symptom

Two separate failures occurred on the push to `main`:

1. **Codebase bug (`ci.yml`, `tools/verify.{ps1,sh}`, and `GitHubPagesStaticSiteE2eTests`)**: The Tier 3 WASM E2E job publishes only the two WASM Composer hosts (`A2Ui.Blazor.Composer.Host` and `A2Ui.Avalonia.Composer.Host`) and then runs `tests/A2Ui.Wasm.E2E.Tests` with `--filter-trait Category=E2E`. That filter selects all 3 tests in the project — the 2 `Layer=WasmHost` tests plus `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`), which requires an assembled Pages site including `A2Ui.Blazor.Gallery.Client` publish output, `A2Ui.Blazor.Gallery` Release build output, and a built `a2ui-project/composer` bundle. Running `GitHubPagesStaticSiteE2eTests` without those prerequisites fails deterministically in `tools/assemble-pages.sh`.
2. **Operational / repository-configuration failure (`pages.yml`)**: `Deploy GitHub Pages Showcase` failed at `actions/configure-pages@v5` because the workflow ran before GitHub Pages was enabled with GitHub Actions as the source. Because Pages has not yet succeeded end-to-end on GitHub, the live site currently returns 404; re-running `pages.yml` is required to confirm downstream steps on GitHub Actions runners.

Severity rationale (`high`): `tier3-wasm-e2e` fails deterministically on every `main` push, scheduled run, and matching PR, and local `tools/verify.{ps1,sh} -Wasm`/`--wasm` hits the same failure in clean checkouts. The Pages deployment remains unverified until re-run after Pages enablement.

## Reproduction

1. Start from a clean checkout without pre-published `samples/A2Ui.Blazor.Gallery.Client/bin/Release/net10.0/publish/wwwroot`, without `A2UI_PAGES_SITE_DIR`, and without `.composer-src/shell/dist/a2ui-composer-pages/browser/index.html`.
2. Publish only the two Composer hosts and build `tests/A2Ui.Wasm.E2E.Tests`, matching `.github/workflows/ci.yml:125-144` (or run `tools/verify.ps1 -Wasm` / `tools/verify.sh --wasm`):
   - `dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release --tl:off`
   - `dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release --tl:off`
   - `dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --tl:off`
3. Run `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E`.
4. Observe `BlazorWasmComposerHostE2eTests` and `AvaloniaWasmComposerHostE2eTests` pass, while `GitHubPagesStaticSiteE2eTests.GitHubPagesStaticSite_PassesPlainStaticSmokeAndSecurityChecksAsync` enters `ResolveOrAssembleSite()`, sees both Composer host `wwwroot` directories exist, invokes `tools/assemble-pages.{sh,ps1}` with `--skip-publish` / `-SkipPublish`, and fails with `assemble-pages: missing Playground WASM publish output`.
5. For `Deploy GitHub Pages Showcase`, steps after `Configure GitHub Pages` (`.github/workflows/pages.yml:50-52`) have not yet executed on GitHub Actions. `[UNVERIFIED — requires re-running Deploy GitHub Pages Showcase via workflow_dispatch or next push to main]`

## Suspected Code Paths

- `.github/workflows/ci.yml:90-152` — `tier3-wasm-e2e` job publishes only `A2Ui.Blazor.Composer.Host` (`:125-127`) and `A2Ui.Avalonia.Composer.Host` (`:129-131`), then runs `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E` (`:150-152`) without excluding `Layer=PagesStaticSite` (or scoping to `Layer=WasmHost`). Note `:109` also triggers `tier3-wasm-e2e` on `site/` and `.github/workflows/pages.yml` PR changes.
- `tests/A2Ui.Wasm.E2E.Tests/Suites/BlazorWasmComposerHostE2eTests.cs:13-14` and `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs:12-13` — the two Tier 3 Composer host tests carry both `[Trait("Category", "E2E")]` and `[Trait("Layer", "WasmHost")]`.
- `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs:15-16` — decorated with `[Trait("Category", "E2E")]` and `[Trait("Layer", "PagesStaticSite")]`, causing `--filter-trait Category=E2E` to include it.
- `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs:680-758` — `ResolveOrAssembleSite()` checks only `avaloniaWwwroot` (`:695-699`) and `blazorWwwroot` (`:701-705`) before calling `Assert.Skip(...)`, then executes `tools/assemble-pages.{ps1,sh}` with `-SkipPublish` / `--skip-publish` (`:711-738`). It does not check Playground WASM publish output, `A2Ui.Blazor.Gallery` Release build output, or a pre-built Composer bundle (`VerifyUnmodifiedSiteArtifactsAsync`, `:83`, requires `composer/index.html`).
- `tools/assemble-pages.sh:165,201-203,240` and `tools/assemble-pages.ps1:237-240,256-259,302` — fail immediately when `samples/A2Ui.Blazor.Gallery.Client/bin/Release/net10.0/publish/wwwroot` is missing (`sh:165`, `ps1:238`), run `dotnet run --no-build` on `samples/A2Ui.Blazor.Gallery` (`sh:240`, `ps1:302`), and skip `composer/` unless `--composer-dist`/`-ComposerDist`, `--build-composer`/`-BuildComposer`, or cached `.composer-src/shell/dist/a2ui-composer-pages/browser/index.html` exists (`sh:201-203`, `ps1:256-259`).
- `tools/verify.ps1:62-81` and `tools/verify.sh:78-88` — the `-Wasm` / `--wasm` verification blocks mirror `ci.yml`, publishing only the two Composer hosts and then running `--filter-trait Category=E2E` (`ps1:79`, `sh:87`), triggering the same failure on clean checkouts.
- `AGENTS.md:109-114` and `CONTRIBUTING.md:53` — document `--filter-trait Category=E2E` after publishing only the two Composer hosts (`AGENTS.md:114`), and `CONTRIBUTING.md:53` states `-Wasm` / `--wasm` includes `Layer=PagesStaticSite`.
- `.github/workflows/pages.yml:3-16,50-78,109-117,133-154` — currently triggers only on `push` to `main` and `workflow_dispatch` (`:3-7`), shares a single `concurrency.group: pages` with `cancel-in-progress: false` (`:14-16`), runs `actions/configure-pages@v5` unconditionally (`:50-52`), assembles the full site (`:109-117`), runs `--filter-trait Layer=PagesStaticSite` with `A2UI_PAGES_SITE_DIR` (`:133-137`), uploads the Pages artifact (`:139-142`), and deploys (`:144-154`).

## Root Cause Hypothesis

Confidence: **high**. `GitHubPagesStaticSiteE2eTests` shares `[Trait("Category", "E2E")]` with the two `Layer=WasmHost` tests in `tests/A2Ui.Wasm.E2E.Tests`, while `ci.yml` (`tier3-wasm-e2e`) and `tools/verify.{ps1,sh}` (`-Wasm`/`--wasm`) filter only by `Category=E2E` and publish only the two Composer hosts. Because `ResolveOrAssembleSite()` only skips when Composer host outputs are absent, it proceeds into `assemble-pages --skip-publish` and fails on missing Playground WASM output (and would subsequently fail on missing `A2Ui.Blazor.Gallery` Release build output and missing `composer/index.html`). Separately, the initial `pages.yml` failure at `Configure GitHub Pages` was caused by GitHub Pages not yet being enabled with GitHub Actions as the source; downstream steps remain unverified on GitHub Actions until re-run.

## Proposed Remediation

**Preferred**:

1. **Scope Tier 3 WASM E2E to Composer hosts**: Update `.github/workflows/ci.yml:152` to add `--filter-not-trait Layer=PagesStaticSite` (keeping all `Category=E2E` host tests, i.e., `Layer=WasmHost`, while excluding `Layer=PagesStaticSite`). Apply the same filter to `tools/verify.ps1:76-80` and `tools/verify.sh:86-87`, and update `AGENTS.md:114` and `CONTRIBUTING.md:53` so documented Tier 3 commands match reality (keeping `docs/composer-dx.md:145-156` as the documented Pages assembly and `Layer=PagesStaticSite` smoke-test flow). Optionally narrow `.github/workflows/ci.yml:109` if `site/` and `.github/workflows/pages.yml` changes belong solely to `pages.yml`.
2. **Run `pages.yml` build and `Layer=PagesStaticSite` smoke test on pull requests without deploying**:
   - Add a `pull_request:` trigger to `.github/workflows/pages.yml` (with a path-change check mirroring `tier3-wasm-e2e` for `src|samples|tests|catalogs|site|tools` and root build/workflow files so unrelated docs-only PRs skip heavy WASM and Angular builds).
   - Scope `concurrency` so PR runs use a PR-specific group with `cancel-in-progress: true` while `push`/`workflow_dispatch` keep `group: pages` with `cancel-in-progress: false`, preventing PR runs from blocking or queueing behind production deployments.
   - Gate `Configure GitHub Pages` (`.github/workflows/pages.yml:50-52`) with `if: github.event_name != 'pull_request'` so PR builds (including fork PRs with read-only `GITHUB_TOKEN`) do not call the Pages API and fall back cleanly to the default `base_url` already handled in `Resolve Pages base URL and path` (`.github/workflows/pages.yml:54-78`).
   - Gate `Upload Pages artifact` (`.github/workflows/pages.yml:139-142`) and the `deploy` job (`.github/workflows/pages.yml:144-154`) with `if: github.event_name != 'pull_request'` so PRs never upload or deploy to GitHub Pages.
3. **Harden local fallback / diagnostics (recommended secondary hardening)**:
   - In `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs:680-758` (`ResolveOrAssembleSite()`), when `A2UI_PAGES_SITE_DIR` is not set, also check for the Playground publish output, `A2Ui.Blazor.Gallery` build output, and `.composer-src/shell/dist/a2ui-composer-pages/browser/index.html` and call `Assert.Skip(...)` with an actionable message pointing to `tools/assemble-pages.{ps1,sh}` (while keeping strict failure when `A2UI_PAGES_SITE_DIR` is explicitly set, as in `pages.yml`), so running `dotnet test tests/A2Ui.Wasm.E2E.Tests` unfiltered locally does not fail cryptically.
   - Optionally add failure artifact upload (mirroring `tier2-browser-e2e` at `.github/workflows/ci.yml:210-216`) or verbose test output (`--output Detailed`) to `tier3-wasm-e2e` so future CI logs identify the exact failing test name.
4. **Operational action**: Re-run `Deploy GitHub Pages Showcase` (`workflow_dispatch` or push of the fix to `main`) now that GitHub Pages is enabled, to publish the site and verify all steps after `Configure GitHub Pages` on GitHub Actions.

**Alternatives**:
- *Exclude `Layer=PagesStaticSite` from `ci.yml` / `verify.{ps1,sh}` only (keep `pages.yml` on `main` + `workflow_dispatch`)*: simpler and avoids Node.js/Angular plus 3x WASM publishes on PRs, at the cost of no PR-time static-site regression check.
- *Use `--filter-trait Layer=WasmHost` instead of `--filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite`*: slightly terser, but risks silently omitting any future `Category=E2E` test in `A2Ui.Wasm.E2E.Tests` that omits a `Layer` trait; `--filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite` fails open for new E2E tests.

**Files likely to change**:
- `.github/workflows/ci.yml`
- `.github/workflows/pages.yml`
- `tools/verify.ps1`
- `tools/verify.sh`
- `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` (optional prerequisite skip guard when `A2UI_PAGES_SITE_DIR` is unset)
- `AGENTS.md` and `CONTRIBUTING.md` (align documented Tier 3 `-Wasm`/`--wasm` command and scope)

**Tests to add or update**:
- Run `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Category=E2E --filter-not-trait Layer=PagesStaticSite` after publishing only the two Composer hosts (`tests/A2Ui.Wasm.E2E.Tests/`) and verify exactly the 2 `Layer=WasmHost` tests execute and pass.
- Run `tools/verify.ps1 -Wasm` (or `tools/verify.sh --wasm`) in a workspace without Playground publish output or `.composer-src` to verify Tier 3 passes cleanly.
- Run `A2UI_PAGES_SITE_DIR` + `--filter-trait Layer=PagesStaticSite` (via `tools/assemble-pages.{ps1,sh}` locally or `pages.yml` PR / `workflow_dispatch` run) against `tests/A2Ui.Wasm.E2E.Tests/` to verify `GitHubPagesStaticSiteE2eTests` still executes and passes against a full assembled bundle.
- Note: `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` does not currently assert workflow filter flags; no new invariant test is required unless workflow drift protection is explicitly desired.

## Risks & Considerations

- **Unverified GitHub Actions runtime assumptions**:
  - *Assumption 1*: Re-running `pages.yml` after enabling GitHub Pages will pass `actions/configure-pages@v5` and all subsequent steps (`corepack enable`, `a2ui-project/composer` checkout/Yarn build, `assemble-pages.sh`, Playwright Chromium smoke test, `upload-pages-artifact`, `deploy-pages`). *Verification*: Re-run `Deploy GitHub Pages Showcase` on GitHub Actions and verify HTTP 200 on the published GitHub Pages URL.
  - *Assumption 2*: On fork PRs, `pages.yml` with workflow-level `permissions: pages: write` and `id-token: write` receives read-only token permissions; gating `actions/configure-pages@v5`, `actions/upload-pages-artifact@v3`, and the `deploy` job behind `if: github.event_name != 'pull_request'` (or moving `pages: write` / `id-token: write` onto the `deploy` job and keeping `configure-pages` gated) prevents permission errors on fork PRs. *Verification*: Open a PR and confirm the `build` job succeeds without calling `configure-pages`, `upload-pages-artifact`, or `deploy`.
  - *Assumption 3*: In GitHub Actions `pages.yml` on `pull_request`, `actions/cache@v4` for `.composer-src` uses `key: composer-pages-v1-${{ runner.os }}-${{ steps.pin.outputs.commit }}-${{ steps.pages_url.outputs.base_path }}`; with `configure-pages` skipped on PRs, `steps.pages_url.outputs.base_path` falls back to `/blazejewicz.a2ui`, matching `main`'s cache key so PR builds can reuse the cached Composer bundle from `main` instead of rebuilding Angular from scratch. *Verification*: Inspect `composer_cache` hit/miss in a PR run after `main` populates the cache.
- **PR CI runtime/cost**: Running `pages.yml` `build` on PRs adds 3x WASM publishes plus Playwright smoke tests whenever matching paths change; path-filtering PR runs (mirroring `tier3-wasm-e2e`) keeps docs-only PRs fast.
- **No upstream or library/AOT/CSP impact**: Changes are confined to CI workflows, verification scripts, an optional E2E test skip guard, and repo contributor docs; zero edits under `specification/`, `catalogs/`, `conformance/`, or `src/`.

## Open Questions

- Whether `pages.yml` PR runs should use path-based skipping (mirroring `ci.yml`'s `tier3-wasm-e2e` job) or always run on every PR.
- Whether `tier3-wasm-e2e` in `ci.yml` should also enable verbose/TRX failure reporting (`--output Detailed` or `upload-artifact`) so failed test names appear explicitly in CI logs.
