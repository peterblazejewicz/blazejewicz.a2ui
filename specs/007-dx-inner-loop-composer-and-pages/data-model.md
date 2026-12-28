# Data Model: DX Inner Loop, Symmetric Galleries, Local Composer, and GitHub Pages

**Feature**: `specs/007-dx-inner-loop-composer-and-pages`  
**Date**: 2026-12-28

## Entities

### 1. `GalleryExampleItem` (Gallery Corpus Example)

Single normalized example record produced by `samples/A2Ui.Gallery.Shared` (`GalleryCorpusLoader`) and serialized via AOT-safe `GalleryJsonContext` for `/api/examples` and static `examples.json`.

| Field | Type | Validation / Rules |
|---|---|---|
| `Id` | `string` | Non-empty; first `createSurface.surfaceId` if present, otherwise filename stem |
| `Name` | `string` | `"{prefix}/{filename}"` (`minimal/...`, `basic/...`, `v1_0/basic/...`) for deterministic ordering and contract test diagnostics |
| `Title` | `string` | Derived from filename (strip leading numeric token, split `_`/`-`, title-case) |
| `Filename` | `string` | Original JSON filename |
| `Description` | `string` | Envelope `description` if present, else `"Source: {Filename}"` |
| `ProtocolVersion` | `string` | `"v0.9.1"` (legacy `minimal`/`basic`) or `"v1.0"` (`v1_0/basic`) |
| `IsBasic` | `bool` | `false` for `minimal`, `true` for `basic` and `v1_0/basic` |
| `RawJsonMessages` | `IReadOnlyList<string>` | Ordered JSON message strings; auto-prepends synthesized `createSurface` for non-`v1.0` examples lacking one |

- **Corpus invariant**: 79 golden examples at baseline (`7` `minimal` + `36` `basic` excluding `00_*.json` + `36` `v1_0/basic` excluding `scaffold-*.json`).
- **Consumer compatibility**: `A2Ui.Avalonia.Gallery`, `A2Ui.Blazor.Gallery`, `A2Ui.Blazor.Gallery.Client` (`/playground/`), and `tests/A2Ui.Renderer.ContractTests` all consume this single type and loader.

### 2. `ShareablePayloadLink` (`GalleryPayloadCodec`)

URL hash fragment encoding a standalone A2UI JSON payload (single message object or JSON array of messages) for zero-paste link opening on web and paste/copy sharing on desktop.

| Attribute | Rule |
|---|---|
| Fragment format | `#payload=<base64url>` (RFC 4648 §5, no padding `=`) |
| Accepted desktop paste inputs | Full URL containing `#payload=...`, bare `#payload=...` fragment, or raw base64url token |
| Decoded size limit | **Maximum `65,536` bytes (`64 KiB`) UTF-8 decoded**; larger payloads MUST be rejected before JSON parsing |
| Error state | Returns structured failure (`InvalidBase64Url`, `ExceedsMaxSize`, `EmptyPayload`, `InvalidJson`) surfaced in the UI without throwing or executing markup |

### 3. `GalleryTelemetryEntry` & `GalleryTelemetrySnapshot`

In-process observability snapshot captured by `GalleryTelemetryCollector` in `samples/A2Ui.Gallery.Shared` (no external network export, works identically on desktop and browser WASM).

| Field | Type | Source |
|---|---|---|
| `TimestampUtc` | `DateTimeOffset` | Span end / measurement time |
| `SourceName` | `string` | `A2Ui.Core`, `A2Ui.Avalonia.Renderer`, `A2Ui.Blazor.Renderer`, `A2Ui.AgUi`, `AgUi.Protocol` |
| `Name` | `string` | Span name (`Surface.*`, `Renderer.Render`, etc.) |
| `DurationMs` | `double` | `Activity.Duration.TotalMilliseconds` |
| `SurfaceId` | `string?` | Tag `a2ui.surface_id` (spans only; never on metric tags) |
| `CatalogId` | `string?` | Tag `a2ui.catalog_id` (when present) |
| `Status` | `string` | `Ok` / `Error` / `Unset` |
| `ErrorCount` | `long` | Cumulative `MeterListener` sum for `a2ui.errors` |
| `SurfaceOperationCount` | `long` | Cumulative `MeterListener` sum for `a2ui.surface.operations` |
| `ActiveSurfaces` | `long` | Current `MeterListener` net total for `a2ui.surfaces.active` |

- **Bounding rule**: Ring buffer capped at 100 recent span entries (oldest evicted first) so long interactive sessions never grow memory unboundedly.

### 4. `ComposerDevSessionConfig`

Runtime configuration resolved by `tools/composer-dev.mjs` for one local single-origin loopback Composer session.

| Field | Type | Default / Validation |
|---|---|---|
| `Port` | `int` | `4200` (loopback `127.0.0.1` only) |
| `RendererMode` | `blazor \| avalonia \| both` | `both` |
| `Published` | `bool` | `false` (`true` serves trimmed Release `publish/wwwroot/` instead of `dotnet watch`) |
| `CustomCatalog` | `bool` | `false` (`true` appends `?catalog=sample` to default renderer query string) |
| `Route` | `/demos \| /gallery` | `/demos` |
| `OpenBrowser` | `bool` | `true` (`--no-open` disables) |
| `ComposerCommit` | `string` | Read from `tests/composer-pin.json` (`commit`) |
| `NodeMajorVersion` | `int` | Read from `.nvmrc` / `tests/composer-pin.json` (`24`); mismatch fails fast |

- **Cache stamp**: `.composer-src/.a2ui-built-sha` records the exact built commit SHA; repeat runs with matching SHA skip clone/install/build.

### 5. `StaticPagesBundleManifest`

Contractual layout and integrity metadata for the assembled `_site/` static showcase directory.

| Path in `_site/` | Required | Rules |
|---|---|---|
| `.nojekyll` | Yes | Empty file |
| `index.html` | Yes | `{{SITE_BASE_URL}}`, `{{SITE_BASE_URL_ENCODED}}`, and `{{VERSION}}` (from `Directory.Build.props` `<VersionPrefix>`) fully replaced; strict `<meta>` CSP; zero `<script>` / `<style>` / `style=` |
| `css/site.css` | Yes | Copied from `site/css/site.css` |
| `catalogs/basic/v1/catalog.json` | Yes | Byte-for-byte copy of read-only upstream `catalogs/basic/v1/catalog.json` |
| `playground/` | Yes | `A2Ui.Blazor.Gallery.Client` static publish (`playground.html` → `index.html`) + generated `examples.json` |
| `blazor-composer/` | Yes | Trimmed Release publish; exactly **1** `dotnet.native.*.wasm`; **0** `.br` sidecars; `.gz` sidecars retained; `composer-config.json` allowlists Pages origin + `https://a2ui-project.github.io` |
| `avalonia-composer/` | Yes | Trimmed Release publish; exactly **1** `dotnet.native.*.wasm`; **0** `.br` sidecars; `.gz` sidecars retained; `composer-config.json` allowlists Pages origin + `https://a2ui-project.github.io` |
| `composer/` | CI / opt-in local | Built pinned `a2ui-project/composer` (`--base-href=<base_path>/composer/`), `404.html` SPA fallback, zero GA4 `<script>` references |

### 6. `AdopterPackageMatrixRow`

Four-row decision table rendered identically in `README.md` and `docs/getting-started.md`.

| Goal | Single Package to Install | Transitive Note | Train / Version |
|---|---|---|---|
| Web UI (ASP.NET Core Blazor) | `Blazejewicz.A2Ui.Blazor` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.6.0`) |
| Desktop UI (Avalonia 12) | `Blazejewicz.A2Ui.Avalonia` | Includes `Blazejewicz.A2Ui.Core` | `lock-step:a2ui` (`0.6.0`) |
| AG-UI streaming bridge | `Blazejewicz.A2Ui.AgUi` | Includes `Blazejewicz.A2Ui.Core` & `Blazejewicz.AgUi.Protocol` | `lock-step:a2ui` (`0.6.0`) |
| A2UI Composer iframe bridge | `Blazejewicz.A2Ui.Composer.Blazor` or `Blazejewicz.A2Ui.Composer.Avalonia` | Includes `Blazejewicz.A2Ui.Composer` & renderer | Preview (`0.2.0-preview.1`) |
