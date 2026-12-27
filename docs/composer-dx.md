# Local A2UI Composer Developer Experience Guide

This guide covers optional local setup for previewing the standalone Blazor and Avalonia WebAssembly hosts (`samples/A2Ui.Blazor.Composer.Host` and `samples/A2Ui.Avalonia.Composer.Host`) inside [A2UI Composer](https://github.com/a2ui-project/composer).

> **Pure-.NET core builds:** Building `A2Ui.slnx`, running `tools/A2Ui.TokenGen`, and running Tier 0/1 verification (`tools/verify.ps1` / `tools/verify.sh`) require **zero Node.js dependency**. Node.js is needed only for optional Layer 4 verification against upstream `a2ui-project/composer`.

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

Publish trimmed hosts (or run `./tools/verify.ps1 -Wasm` / `bash tools/verify.sh --wasm`):

```bash
dotnet publish samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj --configuration Release
dotnet publish samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj --configuration Release
```

Both hosts register all 18 Basic Catalog `v1` `ComponentUsages`, 5 curated `Demos` (retaining `"Interactive Button"` and `"Profile Form"`), and `SupportsHighlight = true` by default via `BasicCatalogComposerData.PopulateBasicCatalogDefaults` and `AddA2UiComposerBlazor` / `AddA2UiComposerAvalonia`.

Serve with `application/wasm` MIME type, Brotli `.br` sidecars, and strict CSP (`script-src 'self' 'wasm-unsafe-eval'`, `style-src 'self'`, `frame-ancestors 'self' https://a2ui-project.github.io` or your local Composer origin).

---

## 3. Theme Presets (`?preset=`) and Custom Theme Swapping

Append `?preset=` alongside `?origin=` (query key is exact-case `preset`; value is case-insensitive):

| URL Query | Active Preset | Behavior |
|-----------|---------------|----------|
| *(omitted)*, `?preset=fluent2`, or unrecognized | `fluent2` *(default)* | Fluent 2 default tokens only (`a2ui-composer.css` is not downloaded on Blazor) |
| `?preset=composer` | `composer` | Applies A2UI Composer parity overlay (`@layer a2ui.composer` on Blazor; `A2UiComposerStyles` on Avalonia) |

`?preset=` is orthogonal to Composer's runtime `SET_THEME` (`light`/`dark`) toggle and preserves `?origin=...`.

For swapping in a consumer-specific Blazor CSS stylesheet or Avalonia `ResourceDictionary` (`UseDefaultStyles = false`) when previewing inside Composer, see [`docs/theming.md`](theming.md).

---

## 4. Chrome 142+ Local Network Access Prompts

Chrome 142+ enforces Local Network Access (`loopback-network`) permission checks when a public HTTPS origin (`https://a2ui-project.github.io/composer/`) connects to or embeds a local loopback renderer host (`http://localhost` / `http://127.0.0.1`):

- **Option A — Allow the prompt:** When embedding a local host inside the hosted Composer app, grant the browser's Local Network Access prompt. If debugging blocked requests or iframe permissions, check `chrome://flags/#local-network-access-check` and ensure the iframe does not drop `loopback-network` permissions or run in an opaque sandbox.
- **Option B — Run Composer locally on loopback:** Serving `a2ui-project/composer` on `http://127.0.0.1` alongside your local hosts keeps both origins in the loopback address space and avoids cross-space prompts.

---

## 5. Layer 4 Verification Against Pinned `a2ui-project/composer`

Clone and build the pinned commit (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`, Yarn `4.5.0`) recorded in `tests/composer-pin.json`, then run:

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
