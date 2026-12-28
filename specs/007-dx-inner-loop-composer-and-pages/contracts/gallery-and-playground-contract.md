# Contract: Symmetric Galleries & Static `/playground/`

**Feature**: `specs/007-dx-inner-loop-composer-and-pages`  
**Date**: 2026-12-28

## 1. Corpus Endpoint & Static Asset (`GET /api/examples` and `playground/examples.json`)

Both the server-hosted Blazor Gallery endpoint and the static `/playground/examples.json` artifact emit the identical JSON array produced by `GalleryCorpusLoader` and `GalleryJsonContext` (`samples/A2Ui.Gallery.Shared/`):

```json
[
  {
    "id": "example-surface",
    "name": "v1_0/basic/example.json",
    "title": "Example",
    "filename": "example.json",
    "description": "Source: example.json",
    "protocolVersion": "v1.0",
    "isBasic": true,
    "rawJsonMessages": ["{...}"]
  }
]
```

- **Export CLI**: Running `samples/A2Ui.Blazor.Gallery` with `--export-examples <outputPath>` writes the JSON array atomically and exits `0` without starting Kestrel.
- **Client resolution (`HttpGalleryExampleSource`)**:
  - When `IWebAssemblyHostEnvironment.Environment == "StandalonePlayground"`, fetches relative `"examples.json"` (subpath-safe under `/blazejewicz.a2ui/playground/`).
  - Otherwise (server-hosted `/wasm` and `/auto`), fetches `"/api/examples"`.

## 2. Shareable `#payload=<base64url>` Contract

- **Encoding**: UTF-8 bytes of the JSON payload encoded as unpadded RFC 4648 base64url (`+` → `-`, `/` → `_`, trim `=`).
- **Decoding limit**: Reject decoded payloads strictly larger than `65,536` bytes (`64 KiB`).
- **Accepted inputs**:
  - Web (`A2Ui.Blazor.Gallery`, `/playground/`): reads `window.location.hash` on initial load and hash changes; provides a copy-link action producing `<origin><path>#payload=<token>`.
  - Desktop (`A2Ui.Avalonia.Gallery`): accepts a pasted `#payload=<token>` fragment, full `/playground/#payload=<token>` URL, or bare base64url token; provides a copy-link action producing `https://peterblazejewicz.github.io/blazejewicz.a2ui/playground/#payload=<token>`.
- **Error handling**: Invalid base64url, empty payload, `> 64 KiB` decoded, or invalid JSON displays a clear inline error state without crashing or throwing unhandled exceptions.

## 3. Symmetric Gallery Feature Matrix

Both `A2Ui.Blazor.Gallery` and `A2Ui.Avalonia.Gallery` MUST expose:

1. **Live JSON Playground**: Paste or edit any valid `v0.9`, `v0.9.1`, or `v1.0` payload (single message or array) and render immediately.
2. **Message Stepper**: `Reset`, `+1`, and `All` controls.
3. **Live Event & Action Dispatch Log**: Shows `UserActionEventArgs` (action name, component ID, catalog ID, resolved context JSON), `DataModelChangedEventArgs`, and diagnostics.
4. **Live `DataModel` JSON Inspector**: Updates immediately on two-way control edits and message steps.
5. **In-App Telemetry Panel**: Subscribes in-process via `ActivityListener` (`A2Ui.Core`, `A2Ui.Avalonia.Renderer`, `A2Ui.Blazor.Renderer`, `A2Ui.AgUi`, `AgUi.Protocol`) and `MeterListener` (`A2Ui.Core`: `a2ui.errors`, `a2ui.surface.operations`, `a2ui.surfaces.active`). Zero network export; capped at 100 recent spans.
6. **Example Search & Version Filter**: Filter the 79-example corpus by text and protocol version.
7. **Kitchen Sink ("All Basic Catalog Components")**: Single-click payload covering every component declared in `catalogs/basic/v1/catalog.json` (18 at baseline, generated dynamically rather than hardcoded).
8. **Theme / Preset / Custom Catalog Toggles**: Light/Dark, Fluent 2 ↔ Composer preset, Avalonia `Fluent2Theme` ↔ `FluentTheme` (desktop only), and `A2Ui.CustomCatalog.Sample` (`MetricCard`, `RatingBar`) without editing code or restarting.
9. **Host Integration Code Tab**: Copy-ready Blazor (C#/Razor) and Avalonia (C#/AXAML) snippets matching `README.md` / `docs/getting-started.md`.

## 4. Standalone `/playground/` HTML & CSP Contract

- Source file: `samples/A2Ui.Blazor.Gallery.Client/wwwroot/playground.html` (copied to `_site/playground/index.html`).
- Registered in `ArchitectureInvariantTests.StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles` with exact `<meta http-equiv="Content-Security-Policy">`:
  ```text
  default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' https: data:; media-src 'self' https: data:; connect-src 'self' https:
  ```
- Uses `<base href="./" />`, external `<script src="_framework/blazor.webassembly.js" autostart="false"></script>`, and external `<script type="module" src="js/playground-boot.js"></script>`.
- Zero inline `<script>`, zero `<style>`, zero inline `style="..."`, zero `MarkupString`.
- `playground-boot.js` calls `Blazor.start({ environment: "StandalonePlayground" })`.
- `samples/A2Ui.Blazor.Gallery.Client/Program.cs` calls `builder.RootComponents.Add<PlaygroundApp>("#a2ui-playground-app")` **only** when `builder.HostEnvironment.Environment == "StandalonePlayground"`.
