# Contract: Local Composer Dev Proxy & WASM Composer Hosts

**Feature**: `specs/007-dx-inner-loop-composer-and-pages`  
**Date**: 2026-12-28

## 1. `tools/composer-dev.mjs` CLI Contract

| Flag | Default | Behavior |
|---|---|---|
| `--renderer blazor\|avalonia\|both` | `both` | Which Composer host(s) to start/proxy |
| `--port <n>` | `4200` | Single loopback port on `127.0.0.1` |
| `--published` | `false` | Serve trimmed Release `publish/wwwroot/` outputs instead of `dotnet watch` child processes |
| `--custom-catalog` | `false` | Append `?catalog=sample` to renderer launch URL |
| `--route /demos\|/gallery` | `/demos` | Initial Composer route opened |
| `--no-open` | `false` | Do not launch the system browser |

- **Prerequisite check**: Verify Node major version matches `.nvmrc` / `tests/composer-pin.json` (`24`) and Corepack is available; fail fast with exit code `2` and actionable guidance if missing.
- **Caching**: Clone/build pinned `a2ui-project/composer` (`tests/composer-pin.json`) into gitignored `.composer-src/`; write `.composer-src/.a2ui-built-sha` with the built SHA so repeat runs skip clone/install/build and start in `<= 10 s`.
- **Routing table (single loopback origin `http://127.0.0.1:<port>`)**:
  - `/` (and SPA fallback) → `.composer-src/shell/dist/a2ui-composer/browser/`
  - `/a2ui/blazor/` → proxied to `http://127.0.0.1:5121/` (`dotnet watch`) or `samples/A2Ui.Blazor.Composer.Host/bin/Release/net10.0/publish/wwwroot/` (`--published`)
  - `/a2ui/avalonia/` → proxied to `http://127.0.0.1:5122/` (`dotnet watch`) or `samples/A2Ui.Avalonia.Composer.Host/bin/Release/net10.0-browser/publish/wwwroot/` (`--published`)
- **Dynamic headers & config**:
  - Intercepts `**/composer-config.json` to return `{"allowedOrigins":["http://127.0.0.1:<port>"]}`.
  - Emits `Content-Security-Policy` with `frame-ancestors 'self' http://127.0.0.1:<port>` on renderer responses.
- **Shutdown**: Terminates any spawned `dotnet watch` child processes cleanly on `SIGINT`, `SIGTERM`, and `exit`.

## 2. Deterministic `Properties/launchSettings.json` Ports

| Project | Profile | `applicationUrl` |
|---|---|---|
| `samples/A2Ui.Blazor.Composer.Host` | `http` | `http://127.0.0.1:5121` |
| `samples/A2Ui.Avalonia.Composer.Host` | `http` | `http://127.0.0.1:5122` |

`samples/A2Ui.Blazor.Composer.Host/A2Ui.Blazor.Composer.Host.csproj` removes `<NoDefaultLaunchSettingsFile>true</NoDefaultLaunchSettingsFile>` so `dotnet run` / `dotnet watch` honor `Properties/launchSettings.json`.

## 3. Opt-In `?catalog=sample` Query Parameter Contract

- **Supported values**: `catalog=sample` (case-insensitive trimmed check).
- **Behavior when `catalog=sample`**:
  - Blazor host: calls `options.MergeSampleCustomCatalog()` and `blazorOptions.AddSampleCustomCatalog()`, and injects `_content/A2Ui.CustomCatalog.Sample.Blazor/css/sample-custom-catalog.css` via `preset-init.js` / `host-boot.js` (zero inline `style=`).
  - Avalonia host: calls `options.MergeSampleCustomCatalog()` and `avaloniaOptions.AddSampleCustomCatalog()`.
- **Behavior when omitted or unknown value**: Ignored safely; registers strictly Basic Catalog `v1` without throwing or broadening the catalog.
- **Layer 3 Brotli budget invariant (default `/` without `?catalog=sample`)**:
  - `A2Ui.Blazor.Composer.Host`: `< 2,240,049` B (`2.14 MiB`)
  - `A2Ui.Avalonia.Composer.Host`: `< 5,423,711` B (`5.17 MiB`)

## 4. Direct Top-Level Navigation Notice (`window.parent === window`)

- Both hosts include a lightweight static `#a2ui-standalone-notice` container inside `wwwroot/index.html`, hidden by default via external CSS (`host.css`).
- When `window.parent === window`, the external boot module (`js/host-boot.js` for Blazor, `main.js` for Avalonia) reveals the notice (linking to `../composer/` and `../playground/`) and **returns immediately** without starting the .NET WASM runtime or downloading framework binaries.
- When embedded in an iframe (`window.parent !== window`), the notice stays hidden and boot proceeds unchanged.

## 5. Native `DecompressionStream("gzip")` Boot Loader Contract

Applies identically to `samples/A2Ui.Blazor.Composer.Host/wwwroot/js/host-boot.js` (`Blazor.start({ loadBootResource })` with `autostart="false"`) and `samples/A2Ui.Avalonia.Composer.Host/wwwroot/main.js` (`dotnet.withResourceLoader(...)`):

1. Probe `HEAD _framework/dotnet.js` once per boot:
   - If `Content-Encoding` contains `br` or `gzip`, return `defaultUri` strings untouched for every resource (server already negotiates transparent compression).
2. Otherwise (plain static HTTP) when `typeof DecompressionStream === "function"`:
   - For `type === "dotnetjs"` or `type === "configuration"` (or any `.js` / `.mjs` / `blazor.boot.json` script/config resource): **always return `defaultUri` string** (never a `Response`).
   - For binary framework resources (`dotnetwasm`, `assembly`, `pdb`, `icu`, `globalization`, etc.): fetch `${defaultUri}.gz`.
     - If `200 OK` and `response.body` is readable, return `new Response(response.body.pipeThrough(new DecompressionStream("gzip")), { headers: { "Content-Type": inferMimeType(defaultUri) } })` using `"application/wasm"` for `.wasm` so `WebAssembly.instantiateStreaming()` stays intact.
     - Otherwise fall back to `fetch(defaultUri)`.
3. Zero third-party JS decoders; strict `<meta>` CSP unchanged.
