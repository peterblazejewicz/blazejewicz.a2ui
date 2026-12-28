# Contract: Static Pages Assembly & Cross-Platform Local Packing

**Feature**: `specs/007-dx-inner-loop-composer-and-pages`  
**Date**: 2026-12-28

## 1. `tools/assemble-pages.sh` & `tools/assemble-pages.ps1`

| Bash Flag (`.sh`) | PowerShell Flag (`.ps1`) | Default | Behavior |
|---|---|---|---|
| `--output <dir>` | `-Output <dir>` | `_site` | Destination bundle directory (rejects root, repo root, ancestors) |
| `--base-url <url>` | `-BaseUrl <url>` | `https://peterblazejewicz.github.io/blazejewicz.a2ui` | Base URL with optional subpath (no query/fragment) |
| `--skip-publish` | `-SkipPublish` | `false` | Reuse existing Release publish outputs |
| `--composer-dist <dir>` | `-ComposerDist <dir>` | *(auto-detect `.composer-src/shell/dist/a2ui-composer-pages/browser`)* | Explicit pre-built `a2ui-project/composer` browser dist directory |
| `--build-composer` | `-BuildComposer` | `false` | Opt-in local build of pinned Composer (`tests/composer-pin.json`) using Node `24` + Corepack |

### Required Assembly Steps

1. **Publish (unless skip-publish)**:
   - `dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj -c Release --tl:off`
   - `dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj -c Release --tl:off`
   - `dotnet publish samples/A2Ui.Blazor.Gallery.Client/A2Ui.Blazor.Gallery.Client.csproj -c Release --tl:off`
2. **Version & URL stamping**:
   - Read `<VersionPrefix>` from `Directory.Build.props`.
   - Replace `{{SITE_BASE_URL}}`, `{{SITE_BASE_URL_ENCODED}}`, and `{{VERSION}}` in `site/index.html` → `_site/index.html`.
   - Self-check fails if any `{{SITE_BASE_URL` or `{{VERSION` placeholder remains.
3. **Static `/playground/`**:
   - Copy `A2Ui.Blazor.Gallery.Client` publish `wwwroot/` → `_site/playground/`.
   - Copy `playground.html` → `_site/playground/index.html` (removing stale `playground.html` if not needed or leaving consistent).
   - Export `_site/playground/examples.json` via `dotnet run --no-build -c Release --project samples/A2Ui.Blazor.Gallery -- --export-examples <output>`.
4. **Same-origin `/composer/` (mandatory in `pages.yml` and full `Layer=PagesStaticSite` E2E; optional locally when uncached and `--build-composer` not set)**:
   - Copy built Composer dist → `_site/composer/`.
   - Strip GA4 `<script>` tags referencing `googletagmanager.com/gtag/js` and inline `gtag`/`dataLayer` `<script>` blocks from `_site/composer/index.html`.
   - Copy `_site/composer/index.html` → `_site/composer/404.html` for GitHub Pages SPA fallback.
   - Self-check fails if `googletagmanager.com` or `gtag(` remains in `_site/composer/index.html`.
5. **Host cleanup & origin allowlist**:
   - Copy Blazor/Avalonia Composer Host publish `wwwroot/` → `_site/blazor-composer/` and `_site/avalonia-composer/`.
   - Delete all `*.br` sidecars inside `_site/{blazor,avalonia}-composer/` (retain `*.gz` sidecars for the native gzip loader).
   - Keep only the newest fingerprinted `dotnet.native.*.wasm` (and its matching `.gz`) if multiple exist; self-check asserts **exactly 1** `dotnet.native.*.wasm` file in each host's `_framework/` directory.
   - Write `composer-config.json` with `allowedOrigins` containing **both** the origin parsed from `--base-url` (e.g., `https://peterblazejewicz.github.io`) **and** `https://a2ui-project.github.io`; delete `composer-config.json.{br,gz}`.
6. **Upstream catalog verbatim copy**:
   - Copy `catalogs/basic/v1/catalog.json` → `_site/catalogs/basic/v1/catalog.json` and assert byte-for-byte equality.
7. **GitHub Pages marker**:
   - Write empty `_site/.nojekyll`.

## 2. `.github/workflows/pages.yml` Contract

- Uses `actions/setup-node@v4` with **`node-version-file: .nvmrc`** (enforced by `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows`).
- Checks out `a2ui-project/composer` at the exact `commit` from `tests/composer-pin.json` into `.composer-src`.
- Caches `.composer-src/shell/dist/a2ui-composer-pages/browser` and `.composer-src/.yarn/cache` keyed by OS + Composer SHA + base-href.
- Builds with `--base-href "${base_path}/composer/"` and `--output-path=dist/a2ui-composer-pages` (keeping `.composer-src/shell/dist/a2ui-composer/browser` untouched for local dev) where `base_path` is the path portion of `base_url`, e.g., `/blazejewicz.a2ui`.
- Passes `--composer-dist .composer-src/shell/dist/a2ui-composer-pages/browser` to `tools/assemble-pages.sh`.
- Runs `Layer=PagesStaticSite` smoke tests with `A2UI_PAGES_SITE_DIR` and `A2UI_PAGES_BASE_URL` before uploading `_site`.

## 3. `tools/pack.ps1` & `tools/pack.sh` Contract

| Bash Flag (`.sh`) | PowerShell Flag (`.ps1`) | Default | Behavior |
|---|---|---|---|
| `--local` | `-Local` | `false` | Allows dirty working tree; writes `artifacts/local-feed`; version `<VersionPrefix>-local.<count>.g<sha7>.<unix_ms>` |
| `--out <dir>` | `-Out <dir>` | `artifacts/packages` (committed) / `artifacts/local-feed` (local) | Output directory override |

- **Exit codes** (identical across `.sh` and `.ps1`):
  - `0`: All 5 `lock-step:a2ui` packages packed and verified (exact `<version>`, `lock-step:a2ui` tag, exact `[stamp]` intra-repo pins, 3 preview Composer packages free of `<LockStepTrain>`).
  - `1`: Dirty tree in committed mode, local collision, missing `.nupkg`, version/tag/dependency mismatch, or prefix disagreement.
  - `2`: Invalid arguments, missing prerequisite tool, non-git checkout, unlisted packable project in `src/`, or invalid `VersionPrefix`.
- **Stdout vs. stderr in local mode**:
  - Stdout emits strictly one `<packageId> <version>` line per train package (script-friendly).
  - Stderr emits diagnostics **and** copy-paste consumer install commands referencing the exact output feed directory and stamped version (no references to the removed/non-existent `tools/use-local-packages.sh`).
