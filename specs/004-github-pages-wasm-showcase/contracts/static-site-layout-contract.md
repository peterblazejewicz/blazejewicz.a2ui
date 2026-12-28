# Contract: Static Showcase Bundle Layout, Landing Page, and Assembly CLI

**Feature**: `004-github-pages-wasm-showcase` | **Date**: 2026-12-27 | **Spec**: [spec.md](../spec.md)

---

## 1. Assembled `_site/` Directory Layout

```text
_site/
├── .nojekyll                              # Empty file (disables Jekyll so _framework/ & _content/ are served)
├── index.html                             # Rendered from site/index.html with base URL substituted
├── css/
│   └── site.css                           # Copied from site/css/site.css (zero inline styles)
├── blazor-composer/                       # Copied from samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot/
│   ├── composer-config.json               # Overwritten: {"allowedOrigins":["https://a2ui-project.github.io"]}
│   ├── index.html                         # Contains <base href="./" /> and <meta> CSP (no frame-ancestors)
│   └── _framework/ ... _content/ ...
├── avalonia-composer/                     # Copied from samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot/
│   ├── composer-config.json               # Overwritten: {"allowedOrigins":["https://a2ui-project.github.io"]}
│   ├── index.html                         # Contains <base href="./" /> and <meta> CSP (no frame-ancestors)
│   └── _framework/ ...
└── catalogs/
    └── basic/
        └── v1/
            └── catalog.json               # Verbatim copy of read-only catalogs/basic/v1/catalog.json
```

---

## 2. Landing Page Content & Placeholder Contract (`site/index.html`)

### Placeholders
- `{{SITE_BASE_URL}}` — normalized HTTPS/HTTP base URL without trailing slash (default: `https://peterblazejewicz.github.io/blazejewicz.a2ui`).
- `{{SITE_BASE_URL_ENCODED}}` — RFC 3986 percent-encoded form of `{{SITE_BASE_URL}}` (e.g., `https%3A%2F%2Fpeterblazejewicz.github.io%2Fblazejewicz.a2ui`).

### Required 4 Deep Links (1-click into Hosted A2UI Composer)
| Label | Exact Target Template |
|---|---|
| Blazor WASM — Fluent 2 (default) | `https://a2ui-project.github.io/composer/?renderer={{SITE_BASE_URL_ENCODED}}%2Fblazor-composer%2F` |
| Blazor WASM — Composer parity | `https://a2ui-project.github.io/composer/?renderer={{SITE_BASE_URL_ENCODED}}%2Fblazor-composer%2F%3Fpreset%3Dcomposer` |
| Avalonia WASM — Fluent 2 (default) | `https://a2ui-project.github.io/composer/?renderer={{SITE_BASE_URL_ENCODED}}%2Favalonia-composer%2F` |
| Avalonia WASM — Composer parity | `https://a2ui-project.github.io/composer/?renderer={{SITE_BASE_URL_ENCODED}}%2Favalonia-composer%2F%3Fpreset%3Dcomposer` |

### Required Relative Intra-Site Links
- `./blazor-composer/`
- `./avalonia-composer/`
- `./catalogs/basic/v1/catalog.json`

### Required Canonical GitHub Documentation Links (keeping `_site/` minimal)
- `https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/theming.md`
- `https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/composer-dx.md`

### Required Quick-Start Package Snippets & Clarified Availability Note
- `lock-step:a2ui` packages at `0.5.0` (e.g., `Blazejewicz.A2Ui.Core`, `Blazejewicz.A2Ui.Blazor`, `Blazejewicz.A2Ui.Avalonia`).
- Preview Composer packages at `0.2.0-preview.1` (e.g., `Blazejewicz.A2Ui.Composer.Blazor`, `Blazejewicz.A2Ui.Composer.Avalonia`).
- Explicit note immediately beside the snippets: until public NuGet.org publishing starts, packages are consumed from local feeds or tagged releases — `tools/pack.sh` packs the 5 `lock-step:a2ui` packages (emitting `0.5.0-dev.*` / `0.5.0-local.*` locally; plain `0.5.0` is reserved for tagged releases) and `dotnet pack` packs the 3 preview `Blazejewicz.A2Ui.Composer*` packages (`0.2.0-preview.1`).

### Required Accessibility Transparency Note
- Explicitly contrasts **Avalonia WebAssembly** (HTML `<canvas>`, currently **partial** ARIA accessibility; desktop Avalonia on Windows UIA / macOS NSAccessibility / Linux AT-SPI2 is unaffected) with **Blazor** (semantic HTML DOM with WCAG 2.2 AA verification).

### Prohibitions
- Zero JavaScript (`<script>` tags prohibited on `site/index.html`).
- Zero inline `style="..."` attributes or `<style>` blocks.
- Zero external fonts, CDNs, analytics, trackers, or embedded API keys.

---

## 3. Assembly Script CLI Contract

Both scripts implement identical behavior with zero Node.js/Python dependency:

- **POSIX**: `bash tools/assemble-pages.sh [--output <dir>] [--base-url <url>] [--skip-publish]`
- **PowerShell**: `pwsh tools/assemble-pages.ps1 [-Output <dir>] [-BaseUrl <url>] [-SkipPublish]`

| Flag | Default | Validation / Behavior |
|---|---|---|
| `--output` / `-Output` | `_site` | Recreates directory cleanly (ignored by git via `/_site/` in `.gitignore`) |
| `--base-url` / `-BaseUrl` | `https://peterblazejewicz.github.io/blazejewicz.a2ui` | Must start with `http://` or `https://`; no query string (`?`) or fragment (`#`); trailing `/` stripped |
| `--skip-publish` / `-SkipPublish` | `false` | Skips `dotnet publish` for both hosts and fails fast if either `publish/wwwroot` directory is missing |

### Post-Assembly Self-Checks (Fail Non-Zero on Violation)
1. `_site/.nojekyll` exists.
2. `_site/index.html` and `_site/css/site.css` exist; `_site/index.html` contains zero `{{SITE_BASE_URL` tokens.
3. `_site/blazor-composer/_framework/` and `_site/avalonia-composer/_framework/` exist.
4. `_site/catalogs/basic/v1/catalog.json` is byte-for-byte identical to `catalogs/basic/v1/catalog.json`.
5. `_site/blazor-composer/composer-config.json` and `_site/avalonia-composer/composer-config.json` contain strictly `{"allowedOrigins":["https://a2ui-project.github.io"]}`.
