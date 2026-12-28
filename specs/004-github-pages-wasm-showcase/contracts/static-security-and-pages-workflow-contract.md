# Contract: Static Security Boundary, GitHub Pages Workflow, and Verification Gates

**Feature**: `004-github-pages-wasm-showcase` | **Date**: 2026-12-27 | **Spec**: [spec.md](../spec.md)

---

## 1. Document-Level `<meta http-equiv="Content-Security-Policy">` Contract

| File | Exact `content` Attribute | Notes |
|---|---|---|
| `site/index.html` (`[NEW]`) | `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:` | Zero JS, zero external origins, omits `frame-ancestors` |
| `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html` (`[MODIFIED]`) | `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:` | Matches `WasmStaticHostServer.cs` minus `frame-ancestors` |
| `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html` (`[MODIFIED]`) | `default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:` | Matches `WasmStaticHostServer.cs` minus `frame-ancestors` |

**Rules**:
- `frame-ancestors` MUST NOT appear inside any `<meta http-equiv="Content-Security-Policy">` tag (invalid in `<meta>`, emits browser warnings/errors).
- Local development `samples/A2Ui.{Blazor,Avalonia}.Composer.Host/wwwroot/composer-config.json` files remain unchanged (retaining `https://a2ui-project.github.io`, `http://localhost:4200`, `http://127.0.0.1:4200`).
- Assembled `_site/{blazor,avalonia}-composer/composer-config.json` files restrict `allowedOrigins` strictly to `["https://a2ui-project.github.io"]`.
- `src/A2Ui.Composer/Js/a2ui-composer-bridge.js` remains unchanged and enforces parent-origin allowlisting without HTTP framing headers.

---

## 2. GitHub Pages Workflow Contract (`.github/workflows/pages.yml` `[NEW]`)

```yaml
on:
  push:
    branches:
      - main
  workflow_dispatch:

permissions:
  contents: read
  pages: write
  id-token: write

concurrency:
  group: pages
  cancel-in-progress: false
```

### Job `build` (`ubuntu-latest`)
1. `actions/checkout@v4`
2. `actions/setup-dotnet@v4` with `global-json-file: global.json`
3. `dotnet workload install wasm-tools-net10`
4. `actions/configure-pages@v5` (`id: pages`)
5. Run `bash tools/assemble-pages.sh --output _site --base-url "${BASE_URL}"` using `steps.pages.outputs.base_url` (trailing slash stripped; fallback `https://peterblazejewicz.github.io/blazejewicz.a2ui`)
6. Cache `~/.cache/ms-playwright` (`actions/cache@v4`, keyed by `Directory.Packages.props`), build `tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj` (`Release`), install Chromium with deps, run `dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite` with env `A2UI_PAGES_SITE_DIR="${{ github.workspace }}/_site"`
7. `actions/upload-pages-artifact@v3` with `path: _site` (only runs if smoke test passes)

### Job `deploy` (`ubuntu-latest`, `needs: build`)
- `environment`: `name: github-pages`, `url: ${{ steps.deployment.outputs.page_url }}`
- Step: `actions/deploy-pages@v4` (`id: deployment`)

### Node.js Policy
- Zero `actions/setup-node` steps required (100% pure `.NET` + bash).
- If any future change adds `actions/setup-node`, `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` requires `node-version-file: .nvmrc`.

---

## 3. Existing CI Filter Update (`.github/workflows/ci.yml` `[MODIFIED]`)

In job `tier3-wasm-e2e`, extend the PR diff regex to include `site`, `tools`, and `.github/workflows/pages.yml` so pull requests touching the landing page, assembly scripts, or Pages workflow run Tier 3 + `Layer=PagesStaticSite` checks before merge.

---

## 4. Tier 0 Invariant Contract (`tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` `[MODIFIED]`)

Add a static HTML/CSP invariant test checking:
- `site/index.html`
- `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`
- `samples/A2Ui.Avalonia.Composer.Host/wwwroot/index.html`

Each file MUST:
1. Contain `<meta http-equiv="Content-Security-Policy"` with a non-empty `content` attribute.
2. NOT contain `frame-ancestors` inside that `<meta>` tag.
3. Contain zero inline `<script>` elements (every `<script>` tag MUST have a `src` attribute and empty body).
4. Contain zero inline `style=` attributes.

---

## 5. Tier 3 Plain-Static Smoke Test Contract (`tests/A2Ui.Wasm.E2E.Tests/`)

- `[NEW]` `Fixtures/PlainStaticSiteServer.cs`: plain `UseFileServer` mounted at `/blazejewicz.a2ui/` over an assembled `_site/` directory, zero custom HTTP headers (`Content-Security-Policy`, `frame-ancestors`, `COOP`/`COEP`), zero `.br` `Content-Encoding: br` header rewriting, plus separate loopback harness and attacker origins.
- `[NEW]` `Suites/GitHubPagesStaticSiteE2eTests.cs` (`[Trait("Category", "E2E")]`, `[Trait("Layer", "PagesStaticSite")]`):
  1. Verifies unmodified `_site/` (`.nojekyll`, verbatim `catalogs/basic/v1/catalog.json`, published `composer-config.json` strictly `["https://a2ui-project.github.io"]`).
  2. Verifies landing page (`/blazejewicz.a2ui/`): 0 CSP/page/console errors, 0 inline scripts/styles, 0 external requests, all 4 encoded deep links, relative intra-site links (HTTP 200), canonical GitHub `blob/main/docs/...` links, quick-start snippets + clarified feed/suffix note, and accessibility contrast note.
  3. Verifies untrusted-origin rejection against unmodified `_site/` (0 responses to attacker iframe on both hosts).
  4. In a trusted harness context (using Playwright `context.RouteAsync` ONLY for `**/composer-config.json`), verifies `brotliResponses == 0`, logs real uncompressed cold-start bytes for both hosts, and runs the full `FR-006` / `FR-009` flow on both hosts (`RENDERER_READY` with `supportsHighlight: true`, `A2UI_CATALOG`, `GET_DEMOS` 5 demos, `GET_COMPONENT_USAGES` 18 components, `RENDER_A2UI` all 18 components + `RENDER_SUCCESS` + `SURFACE_RESIZE`, `SET_THEME`, `HIGHLIGHT_COMPONENT` lifecycle, `?preset=fluent2|composer` + unknown fallback), asserting 0 CSP violations, 0 page errors, and 0 console errors.
