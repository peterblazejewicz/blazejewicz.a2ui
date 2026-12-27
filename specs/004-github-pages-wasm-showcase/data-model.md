# Data Model: GitHub Pages Static WASM Showcase and Zero-Install Composer Evaluation

**Feature**: `004-github-pages-wasm-showcase` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

This feature introduces no runtime C# domain DTOs or persisted databases. Its entities describe the static deployment artifact, deep-link configuration, security boundary, delivery measurements, and deployment pipeline.

---

## 1. Static Showcase Bundle (`_site/`)

The self-contained directory tree assembled by `tools/assemble-pages.sh` / `tools/assemble-pages.ps1` and deployed to GitHub Pages.

| Field / Path | Source | Validation Rules |
|---|---|---|
| `.nojekyll` | Generated empty file | MUST exist at `_site/` root so Jekyll does not strip `_framework/` or `_content/` |
| `index.html` | `site/index.html` (template-substituted) | Strict `<meta>` CSP; zero `{{SITE_BASE_URL` leftover tokens; zero inline `<script>` or `style=`; zero external scripts/fonts/trackers; zero embedded API keys |
| `css/site.css` | `site/css/site.css` | Self-hosted only; light/dark via `@media (prefers-color-scheme: dark)` |
| `blazor-composer/` | `samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot/` | Trimmed, single-threaded; `<base href="./" />`; `<meta>` CSP omitting `frame-ancestors`; `_framework/` present |
| `blazor-composer/composer-config.json` | Overwritten during assembly | Exact content: `{"allowedOrigins":["https://a2ui-project.github.io"]}` |
| `avalonia-composer/` | `samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot/` | Trimmed, single-threaded; `<base href="./" />`; `<meta>` CSP omitting `frame-ancestors`; `_framework/` present |
| `avalonia-composer/composer-config.json` | Overwritten during assembly | Exact content: `{"allowedOrigins":["https://a2ui-project.github.io"]}` |
| `catalogs/basic/v1/catalog.json` | Verbatim copy of `catalogs/basic/v1/catalog.json` | Valid JSON; byte-for-byte identical to read-only upstream file |

**Lifecycle**: `Source trees (site/, samples/*, catalogs/basic/v1/)` → `Published host outputs (Release)` → `Assembled _site/` → `Validated (post-assembly + plain-static E2E)` → `Uploaded & deployed`.

---

## 2. Evaluator Deep Link

Absolute HTTPS URL launching hosted A2UI Composer pre-configured for one renderer + theme-preset pair.

| Field | Type / Format | Constraints |
|---|---|---|
| `composerBaseUrl` | HTTPS origin + path | Fixed: `https://a2ui-project.github.io/composer/` |
| `siteBaseUrl` | HTTPS (or HTTP in tests) origin + optional subpath | Configurable via `--base-url` / `-BaseUrl`; no trailing slash; default: `https://peterblazejewicz.github.io/blazejewicz.a2ui` |
| `rendererPath` | Relative subpath | One of `blazor-composer/`, `blazor-composer/?preset=composer`, `avalonia-composer/`, `avalonia-composer/?preset=composer` |
| `href` | Absolute URL | `${composerBaseUrl}?renderer=${encodeURIComponent(siteBaseUrl + "/" + rendererPath)}` (4 distinct links total) |

**Validation rules**: All 4 links must appear on `_site/index.html`, be RFC 3986 percent-encoded for the `renderer` query parameter, and resolve to HTTP 200 host roots when stripped of Composer wrapper.

---

## 3. Static Host Security Boundary

Defense-in-depth protections applied when HTTP response headers (`Content-Security-Policy`, `frame-ancestors`, `COOP`/`COEP`) are unavailable on GitHub Pages.

| Layer | Location | Rule / Value |
|---|---|---|
| Landing-page `<meta>` CSP | `site/index.html` | `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:` (no `frame-ancestors`) |
| Host `<meta>` CSP | `samples/A2Ui.{Blazor,Avalonia}.Composer.Host/wwwroot/index.html` | `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:` (no `frame-ancestors`) |
| Local dev origin allowlist | `samples/A2Ui.{Blazor,Avalonia}.Composer.Host/wwwroot/composer-config.json` | Retains `https://a2ui-project.github.io`, `http://localhost:4200`, `http://127.0.0.1:4200` |
| Published origin allowlist | `_site/{blazor,avalonia}-composer/composer-config.json` | Strictly `["https://a2ui-project.github.io"]` |
| Runtime bridge origin check | `src/A2Ui.Composer/Js/a2ui-composer-bridge.js` | Verifies `event.source === window.parent`, normalizes/allowlists `event.origin`, locks first valid origin, rejects all others with 0 responses |

**State transition**: `Initial (untrusted origin)` → `message event received` → if non-allowlisted → `Ignored (0 outbound responses)`; if allowlisted → `Locked to parent origin` → `Protocol messages accepted`.

---

## 4. Static Delivery & Compression Profile

Recorded transfer metrics under plain static serving (no server-side `Content-Encoding: br` header rewriting).

| Host | Delivery Mode | Compressed Layer 3 Budget (existing) | Uncompressed Cold-Start Bytes | Brotli Responses on Plain Static |
|---|---|---|---|---|
| `A2Ui.Blazor.Composer.Host` (`/blazor-composer/`) | Plain uncompressed (Milestone 4) | `< 2,240,049` bytes (`BlazorWasmComposerHostE2eTests.CompressedBudgetBytes`) | Measured by `GitHubPagesStaticSiteE2eTests` & recorded in `docs/composer-dx.md` | `0` |
| `A2Ui.Avalonia.Composer.Host` (`/avalonia-composer/`) | Plain uncompressed (Milestone 4) | `< 5,423,711` bytes (`AvaloniaWasmComposerHostE2eTests.CompressedBudgetBytes`) | Measured by `GitHubPagesStaticSiteE2eTests` & recorded in `docs/composer-dx.md` | `0` |

**Validation rules**: Any future custom client-side Brotli loader is explicitly deferred out of Milestone 4 (clarification Q4 Option A).

---

## 5. Pages Deployment Pipeline

Two-job workflow in `.github/workflows/pages.yml`.

| Attribute | Value |
|---|---|
| Triggers | `push` to `main`, `workflow_dispatch` |
| Permissions | `contents: read`, `pages: write`, `id-token: write` |
| Concurrency | `group: pages`, `cancel-in-progress: false` |
| SDK / Workload | `global.json` (`11.0.101`, `rollForward: latestMinor`), `wasm-tools-net10` |
| Node.js Dependency | None (pure `.NET` + bash; `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` guards any future `actions/setup-node`) |
| Pre-Deploy Gate | `GitHubPagesStaticSiteE2eTests` (`--filter-trait Layer=PagesStaticSite`) against assembled `_site/` BEFORE `actions/upload-pages-artifact@v3` |
| Actions | `actions/checkout@v4`, `actions/setup-dotnet@v4`, `actions/configure-pages@v5`, `actions/cache@v4`, `actions/upload-pages-artifact@v3`, `actions/deploy-pages@v4` |
| Environment | `github-pages` (URL from `steps.deployment.outputs.page_url`) |
