# Local A2UI Composer Developer Experience Guide

This guide covers embedding and previewing the Blazor and Avalonia WebAssembly renderers inside [A2UI Composer](https://github.com/a2ui-project/composer).

Choose your path:
- **Try live (zero install):** Open the hosted [GitHub Pages showcase](https://peterblazejewicz.github.io/blazejewicz.a2ui/) and same-origin `/composer/` (see §7).
- **Run locally in this repo:** Use `node tools/composer-dev.mjs` against pinned `a2ui-project/composer` on one loopback origin (see §1 and §4).
- **Embed your own host:** Reference the preview `Blazejewicz.A2Ui.Composer*` packages (`0.2.0-preview.1`) and configure `?preset=` / `?catalog=` query options (see §2 and §3).

> **Pure-.NET core builds:** Building `A2Ui.slnx`, running `tools/A2Ui.TokenGen`, and running Tier 0/1 verification (`pwsh -NoProfile -File tools/verify.ps1` / `bash tools/verify.sh`) require **zero Node.js dependency**. Node.js `24` + Corepack is needed only for optional local real Composer (`tools/composer-dev.mjs`), Pages Composer bundling (`-BuildComposer` / `--build-composer`), and Layer 4 verification against upstream `a2ui-project/composer`.

---

## 1. Optional Node.js Pin (`.nvmrc`)

The repository pins its optional Composer verification runtime via root [`.nvmrc`](../.nvmrc) (`24`), matching `tests/composer-pin.json` (`"nodeVersion": "24"`, Maintenance LTS through 2028-04-30) and `.github/workflows/composer-nightly.yml` (`node-version-file: .nvmrc`):

```bash
nvm use
node --version   # v24.x
```

`ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` fails automatically if `.nvmrc`, `tests/composer-pin.json`, any `actions/setup-node` workflow step, or any future repo-managed `package.json` (`engines.node` / `engines.npm`) drifts from the pinned major version. No `package.json` is committed in this repository.

---

## 2. Publishing and Serving the Local WASM Composer Hosts

Install the .NET 10 WebAssembly workload once (needed for `A2Ui.Avalonia.Composer.Host` on `net10.0-browser`):

```bash
dotnet workload install wasm-tools-net10
```

Publish trimmed hosts (or run `pwsh -NoProfile -File tools/verify.ps1 -Wasm` / `bash tools/verify.sh --wasm`):

```powershell
# PowerShell (pwsh or Windows PowerShell 5.1+) or Bash
dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release
dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release
```

Both hosts register all 18 Basic Catalog `v1` `ComponentUsages`, 5 curated `Demos` (retaining `"Interactive Button"` and `"Profile Form"`), and `SupportsHighlight = true` by default via `BasicCatalogComposerData.PopulateBasicCatalogDefaults` and `AddA2UiComposerBlazor` / `AddA2UiComposerAvalonia`.

Serve with `application/wasm` MIME type, Brotli `.br` sidecars, and strict CSP (`script-src 'self' 'wasm-unsafe-eval'`, `style-src 'self'`, `frame-ancestors 'self' https://a2ui-project.github.io` or your local Composer origin).

---

## 3. Theme Presets (`?preset=`), Opt-In Custom Catalog (`?catalog=sample`), and Custom Theme Swapping

Append `?preset=` and/or `?catalog=` alongside `?origin=` (query keys are exact-case; values are trimmed and case-insensitive):

| URL Query | Active Setting | Behavior |
|-----------|----------------|----------|
| *(omitted)*, `?preset=fluent2`, or unrecognized | `fluent2` *(default)* | Fluent 2 default tokens only (`a2ui-composer.css` is not downloaded on Blazor) |
| `?preset=composer` | `composer` | Applies A2UI Composer parity overlay (`@layer a2ui.composer` on Blazor; `A2UiComposerStyles` on Avalonia) |
| `?catalog=sample` | Sample custom catalog | Opt-in registration of `A2Ui.CustomCatalog.Sample` (`MetricCard`, `RatingBar`, plus `"Custom Metrics Catalog"` demo; Blazor also injects `sample-custom-catalog.css`) |
| *(omitted)* or unrecognized `?catalog=` | Basic Catalog `v1` *(default)* | Strictly Basic Catalog `v1` (18 components, 5 demos) within Layer 3 Brotli budgets |

`?preset=` and `?catalog=` are orthogonal to Composer's runtime `SET_THEME` (`light`/`dark`) toggle and preserve `?origin=...`.

For swapping in a consumer-specific Blazor CSS stylesheet or Avalonia `ResourceDictionary` (`UseDefaultStyles = false`) when previewing inside Composer, see [`docs/theming.md`](theming.md).

---

## 4. One-Command Local Real A2UI Composer (`tools/composer-dev.mjs`)

For inner-loop development against the real pinned `a2ui-project/composer` on one loopback origin (`http://127.0.0.1:4200`, zero Chrome Local Network Access prompts, zero `#allow-origin-btn` dialogs, zero API keys):

```bash
# Live dotnet watch proxy for both hosts (ports 5121 Blazor / 5122 Avalonia behind 4200)
node tools/composer-dev.mjs --route /demos

# Opt-in sample custom catalog (MetricCard + RatingBar)
node tools/composer-dev.mjs --custom-catalog --route /gallery

# Trimmed Release publish verification
node tools/composer-dev.mjs --published --route /demos
```

Flags: `--renderer blazor|avalonia|both` (default `both`), `--port <n>` (default `4200`), `--published`, `--custom-catalog`, `--route /demos|/gallery` (default `/demos`), `--no-open`, and `--help`/`-h`. On first run the script clones and builds pinned `a2ui-project/composer` into gitignored `.composer-src/` using Node `24` + Corepack (`yarn 4.5.0`) and stamps `.composer-src/.a2ui-built-sha`; repeat startups skip Composer clone/build (starting in under 1 second with `--published`; watch mode additionally waits for `dotnet watch` to bind ports `5121`/`5122`).

---

## 5. Chrome 142+ Local Network Access Prompts

Chrome 142+ enforces Local Network Access (`loopback-network`) permission checks when a public HTTPS origin (`https://a2ui-project.github.io/composer/`) connects to or embeds a local loopback renderer host (`http://localhost` / `http://127.0.0.1`):

- **Option A — Allow the prompt:** When embedding a local host inside the hosted Composer app, grant the browser's Local Network Access prompt. If debugging blocked requests or iframe permissions, check `chrome://flags/#local-network-access-check` and ensure the iframe does not drop `loopback-network` permissions or run in an opaque sandbox.
- **Option B — Run Composer locally on loopback:** Serving `a2ui-project/composer` on `http://127.0.0.1` alongside your local hosts keeps both origins in the loopback address space and avoids cross-space prompts.

---

## 6. Layer 4 Verification Against Pinned `a2ui-project/composer`

Clone and build the pinned commit (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`, Yarn `4.5.0`) recorded in `tests/composer-pin.json` (or reuse `.composer-src/` created by `node tools/composer-dev.mjs` above), then run:

```bash
nvm use
npm install --no-save playwright
npx playwright install chromium
node tools/verify-real-composer.mjs \
  <composer-src>/shell/dist/a2ui-composer/browser \
  samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot \
  samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot
```

The script verifies both Blazor and Avalonia renderers in headless Chromium across Demos (`"Interactive Button"`, `"Profile Form"`, and expanded demos), Gallery, and `SET_THEME` light/dark toggling under strict CSP headers.

---

## 7. Hosted GitHub Pages Showcase

A zero-install static showcase is assembled by `tools/assemble-pages.sh` / `tools/assemble-pages.ps1` and deployed via `.github/workflows/pages.yml` on pushes to `main` and manual `workflow_dispatch` runs. Pure-.NET local assembly works without Node.js on a clean checkout (`tools/assemble-pages.ps1` stays Node-free even with a cached Composer build; `tools/assemble-pages.sh` uses `node -e` for GA4 stripping when a Composer dist is included). Pass `--build-composer` / `-BuildComposer` (or `--composer-dist <dir>` / `-ComposerDist <dir>`) to include same-origin `/composer/` (built with `--base-href=<base_path>/composer/ --output-path=dist/a2ui-composer-pages` so local `.composer-src/shell/dist/a2ui-composer/browser` stays untouched). Additional flags: `--output`/`-Output`, `--base-url`/`-BaseUrl`, and `--skip-publish`/`-SkipPublish`.

- **Landing page:** [`https://peterblazejewicz.github.io/blazejewicz.a2ui/`](https://peterblazejewicz.github.io/blazejewicz.a2ui/)
- **Same-origin A2UI Composer:** [`/composer/`](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/) (GA4-stripped, `404.html` SPA fallback)
- **Standalone Blazor Playground:** [`/playground/`](https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/) (strict `<meta>` CSP, static `examples.json`, `#payload=` repro links)
- **Blazor WASM — Fluent 2 (default):** [Open in same-origin Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Fblazor-composer%2F)
- **Blazor WASM — Composer parity:** [Open in same-origin Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Fblazor-composer%2F%3Fpreset%3Dcomposer)
- **Avalonia WASM — Fluent 2 (default):** [Open in same-origin Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Favalonia-composer%2F)
- **Avalonia WASM — Composer parity:** [Open in same-origin Composer](https://peterblazejewicz.github.io/blazejewicz.a2ui/composer/?renderer=https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui%2Favalonia-composer%2F%3Fpreset%3Dcomposer)
- **Basic Catalog v1 schema:** [`catalogs/basic/v1/catalog.json`](https://peterblazejewicz.github.io/blazejewicz.a2ui/catalogs/basic/v1/catalog.json)

### GitHub Pages static-hosting constraints

- **No custom HTTP response headers:** GitHub Pages cannot emit HTTP `Content-Security-Policy`, `frame-ancestors`, `Cross-Origin-Opener-Policy` (`COOP`), or `Cross-Origin-Embedder-Policy` (`COEP`). Both hosts stay single-threaded (no `SharedArrayBuffer`) and enforce strict CSP via a `<meta http-equiv="Content-Security-Policy">` tag that omits `frame-ancestors` (invalid in `<meta>` tags).
- **Origin isolation without `frame-ancestors`:** The assembly step writes published `_site/{blazor,avalonia}-composer/composer-config.json` with both the Pages origin and `https://a2ui-project.github.io` (and removes stale `.br`/`.gz` sidecars for that file), while source `wwwroot/composer-config.json` files keep loopback origins for local development. `a2ui-composer-bridge.js` rejects non-allowlisted parent origins with zero outbound responses.
- **Native `DecompressionStream("gzip")` boot loader:** Both hosts detect direct top-level navigation (`globalThis.parent === globalThis`) to show a page (`#a2ui-standalone-notice`) that explains the host, links to Composer and the Playground, and lists the address options, without booting WASM. The script adds its stylesheet, `site/css/host-page.css`, only then, so inside Composer neither that file nor the site's fonts are downloaded. When framed on a plain static host that does not negotiate `br`/`gzip`, external boot modules (`js/host-boot.js` on Blazor, `main.js` on Avalonia) fetch existing `.gz` framework assets through browser-native `DecompressionStream("gzip")` (zero third-party decoder JS, preserving `"application/wasm"` for `WebAssembly.instantiateStreaming()` and keeping script/config entries as URL strings). Assembly purges `.br` sidecars and stale `dotnet.native.*.wasm` files so each host ships exactly one fingerprint set.
- **Shared header, versions & `.nojekyll`:** `tools/assemble-pages.{ps1,sh}` replaces the `<!-- site-header -->` marker in `site/index.html`, the Playground page and both host pages with `site/header.html` and marks the current link. It publishes the Playground's `playground.html` as `playground/index.html`. It fills `{{VERSION}}` with `<VersionPrefix>` from `Directory.Build.props`, and `{{COMPOSER_VERSION}}` with the version in `src/A2Ui.Composer/A2Ui.Composer.csproj`. It also emits an empty `.nojekyll` file at `_site/` root. The Composer page gets the same header inside its site bar (next item). To see the header while you work on a page, assemble the site; with existing publish output, `--skip-publish` / `-SkipPublish` takes a few seconds.
- **Site bar and preview frame on the Composer page:** Composer is another project's app, so the assembled `/composer/` page says what belongs to this one. When a Composer build is included, both scripts add `site/composer-bar.html` after the opening `<body>` tag of `composer/index.html` and link `site-shared.css` and `composer.css` before `</head>`, then copy the result to `404.html`. Composer's source and the renderer hosts stay untouched.
  - The bar shows the site header and a short note about the teal frame. It follows Composer's own theme button.
  - The frame is CSS only (`site/css/composer.css`). It labels a preview in the main workspace when the renderer's address starts with this site's own `/blazor-composer/` or `/avalonia-composer/` address. Both scripts replace `{{SITE_BASE_URL}}` in that file with the base URL. The Demos page and all other renderers get no frame, including copies of these hosts on another site.
  - The frame relies on two element names in the pinned Composer: `a2ui-composer-workspace` and `a2ui-composer-guest-frame`. If a new pin renames one, `GitHubPagesStaticSiteE2eTests` fails; update `site/css/composer.css`.
  - If a new pin has no single `<body>` or `</head>`, assembly stops with `assemble-pages: cannot insert the site bar: expected one <body> and one </head> in composer/index.html`.
  - The local proxy (`tools/composer-dev.mjs`) shows neither the bar nor the frame. To see them, assemble the site with `--base-url` / `-BaseUrl` set to the address you serve it from, for example `http://127.0.0.1:8080/blazejewicz.a2ui`. The frame, the links into Composer and the origin allowlists all use that address. Its path is built into Composer, so a different path also needs `--build-composer` / `-BuildComposer`.

### Measured cold-start payload sizes

Plain-static gzip transfer totals are measured under `PlainStaticSiteServer` (`0` custom headers, `0` Brotli responses) by `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`). Layer 3 Brotli-compressed budgets remain enforced separately:

| Host | Route | `_framework/` Gzip Cold-Start (Plain Static) | Existing Layer 3 Brotli Budget |
|------|-------|----------------------------------------------|--------------------------------|
| `A2Ui.Blazor.Composer.Host` | `/blazor-composer/` | `~2.75 MiB` (`55.5%` reduction vs. `~6.18 MiB` raw, `0` `.br`) | `< 2,240,049` bytes |
| `A2Ui.Avalonia.Composer.Host` | `/avalonia-composer/` | `~6.92 MiB` (`59.9%` reduction vs. `~17.27 MiB` raw, `0` `.br`) | `< 5,423,711` bytes |

### Local assembly and smoke test

```powershell
# PowerShell 7+ (pwsh) — build tests & install Playwright Chromium once before --no-build
dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release
pwsh tests/A2Ui.Wasm.E2E.Tests/bin/Release/net10.0/playwright.ps1 install chromium
pwsh -NoProfile -File tools/assemble-pages.ps1 -Output _site -BuildComposer
$env:A2UI_PAGES_SITE_DIR = (Resolve-Path _site).Path
dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite
Remove-Item Env:A2UI_PAGES_SITE_DIR
```

```bash
# Bash (omit --build-composer to assemble pure-.NET without Node.js)
bash tools/assemble-pages.sh --output _site --build-composer
A2UI_PAGES_SITE_DIR="$PWD/_site" dotnet test tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --no-build -- --filter-trait Layer=PagesStaticSite
```
