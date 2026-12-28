# Phase 0 Research: GitHub Pages Static WASM Showcase and Zero-Install Composer Evaluation

**Feature**: `004-github-pages-wasm-showcase` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

All technical choices for Milestone 4 are resolved below with zero open `NEEDS CLARIFICATION` items.

---

## R1 — Zero-JS, Strict-CSP Static Landing Page Under `site/`

- **Decision**: Author a static, zero-JavaScript landing page at `site/index.html` with a single external stylesheet at `site/css/site.css` using pure semantic HTML and responsive Fluent 2-aligned light/dark styling via `@media (prefers-color-scheme: dark)`. Protect it with `<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:" />`. Parameterize the absolute site base URL with `{{SITE_BASE_URL}}` and `{{SITE_BASE_URL_ENCODED}}` placeholders replaced once during `_site/` assembly (default: `https://peterblazejewicz.github.io/blazejewicz.a2ui`, no trailing slash).
- **Rationale**:
  - Eliminates any inline `<script>`, inline `style="..."`, external font, CDN, tracker, or embedded API key.
  - Produces clean, accessible, instant-loading HTML that works identically on GitHub Pages project subpaths (`/blazejewicz.a2ui/`) and root domains (`/`).
  - Single-source placeholder substitution generates all 4 RFC 3986-encoded deep links to `https://a2ui-project.github.io/composer/?renderer=...` without duplicating URLs across markup.
  - Intra-site links stay relative (`./blazor-composer/`, `./avalonia-composer/`, `./catalogs/basic/v1/catalog.json`).
  - Documentation links point to canonical GitHub `blob/main/docs/theming.md` and `blob/main/docs/composer-dx.md` URLs (keeping `_site/` minimal per clarified `FR-002`/`FR-005`).
  - Quick-start `dotnet add package` snippets show `0.5.0` / `0.2.0-preview.1` paired with the exact clarified note: until public NuGet.org publishing starts, local `tools/pack.sh` packs the 5 `lock-step:a2ui` packages with `0.5.0-dev.*` / `0.5.0-local.*` suffixes (plain `0.5.0` is reserved for tagged releases) and `dotnet pack` packs the 3 preview Composer packages.
  - Includes an explicit note contrasting Avalonia WASM `<canvas>` partial ARIA accessibility with Blazor's semantic HTML DOM (WCAG 2.2 AA).
- **Alternatives considered**:
  - *Client-side JS link builder*: rejected because it adds unnecessary JavaScript and risks failing if scripts are blocked or CSP changes.
  - *Static site generator (DocFX, Astro, Jekyll, Hugo)*: rejected as heavy tooling overkill for a single-page showcase and incompatible with `.nojekyll` / pure `.NET` simplicity.
  - *Copying/converting `docs/*.md` into `_site/docs/`*: rejected in clarification Q2 (Option A).

*Unverified assumption*: It is assumed that `https://a2ui-project.github.io/composer/?renderer=<encoded-url>` accepts HTTPS URLs containing `?preset=composer` and embeds them cleanly. *Verification*: verified against pinned `a2ui-project/composer` (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`) / Layer 4 `tools/verify-real-composer.mjs` and a manual click-through after first live Pages deployment.

---

## R2 — Cross-Platform Deterministic `_site/` Assembly (`tools/assemble-pages.sh` + `tools/assemble-pages.ps1`)

- **Decision**: Add mirrored pure-shell assembly scripts `tools/assemble-pages.sh` (Linux/macOS/CI) and `tools/assemble-pages.ps1` (Windows), following the exact pattern of `tools/verify.sh` and `tools/verify.ps1`, with zero new `.csproj` projects and zero Node.js or Python dependencies. Add `/_site/` to `.gitignore`.
- **CLI contract**:
  - `--output <path>` / `-Output <path>` (default: `_site`)
  - `--base-url <url>` / `-BaseUrl <url>` (default: `https://peterblazejewicz.github.io/blazejewicz.a2ui`; trailing slash trimmed and validated as `http://` or `https://` origin+optional-subpath with no query or fragment)
  - `--skip-publish` / `-SkipPublish` (reuse existing Release `publish/wwwroot` outputs when CI or tests have already published both hosts)
- **Assembly actions**:
  1. Unless `--skip-publish` is passed, publish `samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj` (`net10.0`) and `samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj` (`net10.0-browser`) in `Release` configuration.
  2. Clean and recreate the output directory (`_site/`).
  3. Copy `site/css/site.css` → `_site/css/site.css` and render `site/index.html` → `_site/index.html` by substituting `{{SITE_BASE_URL}}` and `{{SITE_BASE_URL_ENCODED}}` (RFC 3986 percent-encoding of the normalized base URL only, matching `contracts/static-site-layout-contract.md` §2).
  4. Create empty `_site/.nojekyll`.
  5. Copy `samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot/` → `_site/blazor-composer/` and `samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot/` → `_site/avalonia-composer/`.
  6. Copy `catalogs/basic/v1/catalog.json` verbatim → `_site/catalogs/basic/v1/catalog.json` (read-only upstream file is never modified).
  7. Overwrite `_site/blazor-composer/composer-config.json` and `_site/avalonia-composer/composer-config.json` with `{"allowedOrigins":["https://a2ui-project.github.io"]}` while leaving repository source `wwwroot/composer-config.json` files untouched (preserving local loopback origins for local dev and Layer 4).
  8. Run deterministic post-assembly assertions: zero leftover `{{SITE_BASE_URL` tokens in `_site/index.html`, `.nojekyll` exists, `_framework/` exists in both hosts, `catalogs/basic/v1/catalog.json` matches upstream byte-for-byte, and both published `composer-config.json` files allow only `https://a2ui-project.github.io`.
- **Rationale**: Reuses the repo's exact dual-script convention (`tools/verify.*`), works identically on Windows developer machines and Ubuntu GitHub Actions runners, requires zero Node.js runtime, and produces a byte-deterministic `_site/` layout.
- **Alternatives considered**:
  - *Inline YAML shell commands in `.github/workflows/pages.yml`*: rejected because local developers and automated smoke tests need the exact same assembly command.
  - *Dedicated `.NET` console app under `tools/`*: rejected as unnecessary project overhead for straightforward file copying and string substitution (YAGNI).
  - *Checking in a generated `_site/` directory*: rejected because build artifacts belong in CI/ignored `_site/` output.

*Unverified assumption*: Assembling `_site/` runs with zero Node.js dependency. *Verification*: execute `tools/assemble-pages.sh` / `tools/assemble-pages.ps1` without Node.js and inspect `.github/workflows/pages.yml`.

---

## R3 — Document-Level `<meta http-equiv="Content-Security-Policy">` on Both WASM Composer Hosts

- **Decision**: Add `<meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:" />` inside `<head>` (immediately after `<base href="./" />` or `<meta name="viewport">`, before stylesheets/scripts) in both `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html` and `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html`. Intentionally **omit** `frame-ancestors`.
- **Rationale**:
  - Matches the exact CSP policy already verified in `WasmStaticHostServer.cs` and `samples/A2Ui.Blazor.Composer.Host/wwwroot/staticwebapp.config.json`, minus `frame-ancestors`.
  - Per W3C CSP Level 3, `frame-ancestors` is ignored inside `<meta>` tags and emits a Chromium console error/warning.
  - Without HTTP framing headers on GitHub Pages, parent-origin isolation relies on `src/A2Ui.Composer/Js/a2ui-composer-bridge.js` + published `composer-config.json` (`allowedOrigins: ["https://a2ui-project.github.io"]`), which verifies `event.source === window.parent`, normalizes and allowlists `event.origin`, locks `lockedParentOrigin` on first valid message, and rejects untrusted origins with zero outbound responses.
  - Remains strictly compatible with Layer 3 `WasmStaticHostServer` HTTP CSP headers (browsers enforce the intersection of HTTP and `<meta>` policies) and Layer 4 `tools/verify-real-composer.mjs`.
- **Alternatives considered**:
  - *Including `frame-ancestors` in `<meta>`*: rejected because browsers ignore it and emit console errors (violating zero-console-error criteria).
  - *Omitting `<meta>` CSP on GitHub Pages*: rejected because it leaves both hosts unprotected against script/style injection when HTTP CSP headers are absent.

*Unverified assumption*: Chromium enforces the `<meta>` CSP policy cleanly on both single-threaded WASM hosts with zero console errors and zero `frame-ancestors` warnings, and `a2ui-composer-bridge.js` blocks untrusted parent origins without HTTP framing headers. *Verification*: plain-static-server Playwright smoke test (`GitHubPagesStaticSiteE2eTests`) asserting zero CSP/console errors and zero outbound messages to an untrusted cross-origin parent frame.

---

## R4 — Plain-Static-Server Playwright Smoke Verification in `tests/A2Ui.Wasm.E2E.Tests/`

- **Decision**: Add `[NEW]` `Fixtures/PlainStaticSiteServer.cs` and `[NEW]` `Suites/GitHubPagesStaticSiteE2eTests.cs` (`[Trait("Category", "E2E")]`, `[Trait("Layer", "PagesStaticSite")]`) inside the existing `tests/A2Ui.Wasm.E2E.Tests` project (zero new test projects).
- **Server semantics (`PlainStaticSiteServer`)**:
  - Serves an assembled `_site/` directory under subpath `/blazejewicz.a2ui/` using plain `UseFileServer` ONLY on an ephemeral loopback port (`http://127.0.0.1:0`).
  - Sends **zero** custom HTTP response headers (no `Content-Security-Policy`, no `frame-ancestors`, no `COOP`/`COEP`, no `X-Content-Type-Options`) and performs **zero** `.br` sidecar `Content-Encoding: br` rewriting.
  - Provides a separate untrusted attacker origin (`http://127.0.0.1:0`) and a trusted Composer harness origin (`http://127.0.0.1:0`).
  - Uses explicit MIME mappings for `.wasm` (`application/wasm`), `.js`/`.mjs` (`text/javascript`), `.json` (`application/json`), `.css` (`text/css`), `.html` (`text/html`), `.webcil` (`application/octet-stream`), `.dat`/`.blat`/`.pdb` (`application/octet-stream`).
- **Test flow (`GitHubPagesStaticSiteE2eTests`)**:
  1. Resolve `_site/` from `A2UI_PAGES_SITE_DIR` if set; otherwise assemble into a temporary directory via `tools/assemble-pages.ps1` / `tools/assemble-pages.sh` (`--skip-publish` when `publish/wwwroot` exists) or skip cleanly if Avalonia WASM publish output is absent (matching `AvaloniaWasmComposerHostE2eTests`).
  2. Assert unmodified `_site/` artifacts on disk and over plain HTTP: `.nojekyll` exists, `/blazejewicz.a2ui/catalogs/basic/v1/catalog.json` matches upstream `catalogs/basic/v1/catalog.json` byte-for-byte and parses as JSON, and both published `composer-config.json` files equal `{"allowedOrigins":["https://a2ui-project.github.io"]}`.
  3. Open `/blazejewicz.a2ui/` landing page: assert 0 CSP violations, 0 page errors, 0 console errors, 0 inline `<script>`, 0 inline `style=` attributes, 0 external network requests, all 4 encoded `https://a2ui-project.github.io/composer/?renderer=...` deep links present and valid, relative intra-site links (`./blazor-composer/`, `./avalonia-composer/`, `./catalogs/basic/v1/catalog.json`) returning HTTP 200, canonical GitHub `blob/main/docs/theming.md` and `blob/main/docs/composer-dx.md` links present, `0.5.0` / `0.2.0-preview.1` snippets + clarified `tools/pack.sh` / `dotnet pack` feed note present, and Avalonia `<canvas>` vs. Blazor DOM accessibility note present.
  4. Verify untrusted-origin rejection **against unmodified `_site/`**: load both `/blazejewicz.a2ui/blazor-composer/` and `/blazejewicz.a2ui/avalonia-composer/` inside the attacker origin iframe, send `GET_CATALOG`, and assert 0 responses received.
  5. Inside a **trusted harness browser context**, intercept ONLY `**/composer-config.json` via `context.RouteAsync` to return `{"allowedOrigins":["<harnessOrigin>"]}` while every HTML/CSS/JS/WASM/webcil/catalog asset streams unmodified from `PlainStaticSiteServer` (asserting `brotliResponses == 0` and logging exact uncompressed cold-start byte totals for both hosts). Execute the full clarified `FR-006`/`FR-009` Composer protocol flow on **both** hosts:
     - `RENDERER_READY` (`supportsHighlight: true`),
     - `GET_CATALOG` → `A2UI_CATALOG` (`catalogId` present),
     - `GET_DEMOS` → `DEMOS` (5 demos, including `"Interactive Button"` and `"Profile Form"`),
     - `GET_COMPONENT_USAGES` → `COMPONENT_USAGES` (18 Basic Catalog `v1` components),
     - `RENDER_A2UI` (all 18 components via `ComposerE2ePayloads.BuildAll18ComponentsRenderJson`) → `RENDER_SUCCESS` + `SURFACE_RESIZE` (`contentReady: true`, `height > 32`),
     - `SET_THEME` (`dark` then `light`),
     - `HIGHLIGHT_COMPONENT` (valid target with HTML-metacharacter label, move, unknown target, clear `null`),
     - `?preset=fluent2` (default) and `?preset=composer` orthogonality to `SET_THEME`, plus unrecognized preset fallback to `fluent2`,
     - Zero CSP violations, zero page errors, zero console errors.
- **Rationale**: Exercises the real unmodified `_site/` security boundary AND every `FR-006` protocol step under authentic plain-static no-header, no-`.br` semantics, without mutating `_site/` on disk or duplicating test projects.
- **Alternatives considered**:
  - *Mutating `_site/*/composer-config.json` during the test*: rejected because the artifact deployed to Pages must remain untouched and identical to what was smoke-tested.
  - *Using Python `http.server` or Node `serve`*: rejected because it introduces extra runtime dependencies and lacks the in-process multi-origin Playwright test harness already present in `A2Ui.Wasm.E2E.Tests`.

*Unverified assumption*: GitHub Pages serves `.wasm` as `application/wasm`, preserves `_framework/`/`_content/` with `.nojekyll`, omits custom headers, and does not rewrite `.br` sidecars with `Content-Encoding: br`. *Verification*: simulated locally/CI by `PlainStaticSiteServer` + `GitHubPagesStaticSiteE2eTests`, and verified live via HTTP header inspection + browser click-through after first deployment to `https://peterblazejewicz.github.io/blazejewicz.a2ui/`.

---

## R5 — GitHub Pages Workflow (`.github/workflows/pages.yml`) & `ci.yml` PR Filter

- **Decision**: Add `.github/workflows/pages.yml` with two jobs (`build` and `deploy`):
  - Triggers: `push` to `main` and `workflow_dispatch` (no `pull_request` trigger).
  - Permissions: `contents: read`, `pages: write`, `id-token: write`.
  - Concurrency: `group: pages`, `cancel-in-progress: false`.
  - `build` job (`ubuntu-latest`):
    1. `actions/checkout@v4`
    2. `actions/setup-dotnet@v4` with `global-json-file: global.json`
    3. `dotnet workload install wasm-tools-net10`
    4. `actions/configure-pages@v5` (`id: pages`)
    5. Assemble `_site/` via `bash tools/assemble-pages.sh --output _site --base-url "${base_url}"` where `base_url` is `steps.pages.outputs.base_url` (trimmed of trailing `/`, falling back to `https://peterblazejewicz.github.io/blazejewicz.a2ui` if empty)
    6. Cache Playwright browsers (`~/.cache/ms-playwright`, keyed by `Directory.Packages.props`), build `tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj` (`Release`), install Chromium with deps, and run `dotnet test ... -- --filter-trait Layer=PagesStaticSite` with `A2UI_PAGES_SITE_DIR="$PWD/_site"` **before** uploading the artifact
    7. `actions/upload-pages-artifact@v3` with `path: _site`
  - `deploy` job (`ubuntu-latest`, `needs: build`, `environment: { name: github-pages, url: '${{ steps.deployment.outputs.page_url }}' }`):
    1. `actions/deploy-pages@v4` (`id: deployment`)
  - Zero Node.js dependency in `.github/workflows/pages.yml`; `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` automatically enforces `node-version-file: .nvmrc` if any Node step is ever added later.
  - Extend `.github/workflows/ci.yml` `tier3-wasm-e2e` PR path-detection regex to include `site` and `tools` (and `.github/workflows/pages.yml`) so pull requests modifying the landing page, assembly scripts, or workflow run Tier 3 + `PagesStaticSite` checks before merge.
- **Rationale**: Matches standard GitHub Pages OIDC deployment with minimal privileges, blocks broken sites before upload, prevents cancelling in-flight publishes, keeps CI 100% Node-free, and tests `site/` + `tools/` changes on PRs.
- **Alternatives considered**:
  - *Deploying from a `gh-pages` branch*: rejected in favor of official `actions/upload-pages-artifact` + `actions/deploy-pages` (cleaner history, zero bot commits).
  - *Deploying on pull requests*: rejected to prevent PRs from overwriting the live showcase.

*Note*: Repository Settings → Pages → Source must be set to **GitHub Actions** once by a maintainer (outside code).

---

## R6 — Plain Uncompressed Static Delivery & Measured Payload Profile (Brotli Loader Deferred)

- **Decision**: Per clarification Q4 (Option A), ship plain uncompressed static files in Milestone 4 (relying on GitHub Pages CDN transport compression where provided), measure and log exact uncompressed cold-start download bytes for both `/blazor-composer/` and `/avalonia-composer/` during `GitHubPagesStaticSiteE2eTests`, record those measured figures in `docs/composer-dx.md`, and defer any custom client-side ES module Brotli loader to a future follow-up if real hosted load times prove unacceptable. Retain existing Layer 3 compressed transfer budgets (`BlazorWasmComposerHostE2eTests.CompressedBudgetBytes` = `2_240_049`; `AvaloniaWasmComposerHostE2eTests.CompressedBudgetBytes` = `5_423_711`).
- **Rationale**: Keeps Milestone 4 minimal (YAGNI), avoids custom service-worker/ES-module loader complexity and caching edge cases, and grounds any future loader decision in real measured numbers.
- **Alternatives considered**:
  - *Building a custom ES module Brotli loader up front*: rejected in clarification Q4 (Option A).

*Unverified assumption*: Plain uncompressed delivery of both trimmed single-threaded WASM hosts boots reliably with acceptable evaluator load times. *Verification*: uncompressed byte totals logged by `GitHubPagesStaticSiteE2eTests`, documented in `docs/composer-dx.md`, and spot-checked on the live Pages deployment.

---

## R7 — Tier 0 Static HTML/CSP Invariants & Documentation Updates

- **Decision**:
  - Add a Tier 0 test method in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` validating `site/index.html`, `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`, and `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html`: each must declare `<meta http-equiv="Content-Security-Policy" ...>`, must **not** contain `frame-ancestors` in `<meta>`, and must contain zero inline `<script>` blocks (only `<script ... src="...">` allowed) and zero inline `style=` attributes.
  - Update root `README.md` with live showcase links (landing page, all 4 1-click Composer deep links, and published `catalogs/basic/v1/catalog.json`).
  - Update `docs/composer-dx.md` with hosted showcase links, GitHub Pages static-hosting constraints (no custom headers, no `frame-ancestors`, no `COOP`/`COEP`, no server-side `.br` rewriting, `.nojekyll`), and the measured uncompressed cold-start download sizes for both hosts.
  - Make **zero** NuGet version bumps (`Directory.Build.props` stays `0.5.0`; `src/A2Ui.Composer*/*.csproj` stay `0.2.0-preview.1`) and **zero** edits to read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`.
- **Rationale**: Catches CSP regressions in Tier 0 (without launching a browser), keeps onboarding docs accurate, and enforces Milestone 4 scope discipline.
- **Alternatives considered**:
  - *Relying solely on Tier 3 Playwright for HTML/CSP checks*: rejected because Tier 0 runs in milliseconds on every `tools/verify.*` invocation without Playwright or `wasm-tools-net10`.
