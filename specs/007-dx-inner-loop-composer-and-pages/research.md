# Phase 0 Research: DX Inner Loop, Symmetric Galleries, Local Composer, and GitHub Pages

**Feature**: `specs/007-dx-inner-loop-composer-and-pages`  
**Date**: 2026-12-28  
**Branch**: `feat/milestone-007`

## Decisions

### 1. MSBuild `Debug` vs. `Release`/`CI` Strictness and `GenerateDocumentationFile` Placement

- **Decision**:
  - In `Directory.Build.props`, move `<ContinuousIntegrationBuild Condition="'$(GITHUB_ACTIONS)' == 'true' or '$(CI)' == 'true'">true</ContinuousIntegrationBuild>` above `<TreatWarningsAsErrors>` and `<EnforceCodeStyleInBuild>`, and condition both on `'$(Configuration)' == 'Release' or '$(ContinuousIntegrationBuild)' == 'true'`.
  - Move `<GenerateDocumentationFile Condition="'$(GenerateDocumentationFile)' == '' and '$(IsPackable)' != 'false'">true</GenerateDocumentationFile>` into `Directory.Build.targets` (evaluating after individual `.csproj` files set `<IsPackable>false</IsPackable>`).
  - Remove the 17 redundant `<NoWarn>$(NoWarn);CS1591</NoWarn>` suppressions from all 7 `samples/` and 10 `tests/` `.csproj` files (retaining `MTP0001` in the 8 test projects that declare `CS1591;MTP0001`).
  - Align descriptive build-strictness wording in `AGENTS.md` §4 and §5 with constitution `v1.1.0` (`cd84e90`).
  - Add `Properties/launchSettings.json` with deterministic loopback ports for `samples/A2Ui.Blazor.Composer.Host` (`http://127.0.0.1:5121`, removing `<NoDefaultLaunchSettingsFile>true</NoDefaultLaunchSettingsFile>`) and `samples/A2Ui.Avalonia.Composer.Host` (`http://127.0.0.1:5122`).
- **Rationale**: `Directory.Build.props` executes *before* a project file's own `<PropertyGroup>`, so gating `GenerateDocumentationFile` on `IsPackable` inside `.props` would miss all 18 `<IsPackable>false</IsPackable>` projects. Putting the conditional default in `Directory.Build.targets` ensures all 8 shipped `src/` libraries retain XML docs while all 18 non-packable projects cleanly omit them. Moving `<ContinuousIntegrationBuild>` above the warning/style conditions ensures CI `Debug` builds stay strict.
- **Alternatives considered**:
  - *Keep `TreatWarningsAsErrors=true` unconditionally and pass `-p:InnerLoop=true`*: Rejected — fights standard `dotnet watch` / `dotnet run` muscle memory.
  - *Gate `GenerateDocumentationFile` in `Directory.Build.props`*: Rejected — MSBuild evaluation order makes `$(IsPackable)` empty in `.props`, so non-packable projects would still generate XML docs and re-trigger `CS1591`.

### 2. Cross-Platform Local Packing (`tools/pack.ps1` + `tools/pack.sh`)

- **Decision**:
  - Add `tools/pack.ps1` (Windows PowerShell 5.1+ compatible, using `System.IO.Compression.ZipFile`, `Get-FileHash -Algorithm SHA256`, `dotnet msbuild -getProperty:...`, and `dotnet pack -c Release`) mirroring `tools/pack.sh`'s committed (`<VersionPrefix>-dev.<count>.g<sha7>`, clean git tree required) and local (`-Local` / `--local`, `<VersionPrefix>-local.<count>.g<sha7>.<unix_ms>`) modes, verifying `.nuspec` `<version>`, `lock-step:a2ui` tag, exact `[stamp]` intra-repo dependency pins, and non-train Composer exclusions (`LockStepTrain` absent on `A2Ui.Composer*`).
  - Remove the dead `tools/use-local-packages.sh` reference from `tools/pack.sh`.
  - In local mode, print copy-paste `dotnet add package` commands (referencing the `--source <local-feed>` path) to stderr so stdout remains clean `<id> <version>` lines for scripting, and ensure commands succeed (`exit 0`, zero `NU1101`) in a clean temporary `.NET 10` consumer app.
- **Rationale**: Contributors on Windows lack Bash utilities (`unzip`, `sha256sum`) assumed by `tools/pack.sh`, and existing docs reference `tools/pack.sh` without a working Windows counterpart or printed consumer command snippet.
- **Alternatives considered**:
  - *Recreate `tools/use-local-packages.sh`*: Rejected — unnecessary indirection when printing exact `dotnet add package ... --version <stamp> --source <feed>` works on every OS.
  - *Require PowerShell 7 (`pwsh`)*: Rejected — Windows PowerShell 5.1 ships with Windows and already matches `tools/assemble-pages.ps1`.

### 3. Single Shared Gallery Support Library (`samples/A2Ui.Gallery.Shared/`)

- **Decision**:
  - Create one non-packable library `samples/A2Ui.Gallery.Shared/A2Ui.Gallery.Shared.csproj` (`net10.0`, `<IsPackable>false</IsPackable>`, referencing only `src/A2Ui.Core`), registered in `A2Ui.slnx` (and `A2Ui.Wasm.slnx` only if referenced by WASM host/E2E projects; note `/playground/` lives in `A2Ui.slnx`).
  - Consolidate:
    1. All 3 duplicated 79-example corpus loaders (`samples/A2Ui.Avalonia.Gallery/Services/GalleryDataLoader.cs`, `samples/A2Ui.Blazor.Gallery/Services/FileGalleryExampleSource.cs`, `tests/A2Ui.Renderer.ContractTests/Suites/GalleryCorpusLoader.cs`) into a single `GalleryCorpusLoader` + `GalleryExampleItem` + AOT `GalleryJsonContext`. Keep `tests/A2Ui.Avalonia.Tests`'s extra 14 smoke fixtures (`00_*.json`, `scaffold-*.json`) isolated from the 79-item corpus.
    2. `GalleryPayloadCodec` for `#payload=<base64url>` encoding, decoding, fragment/URL extraction, and shared `64 KiB` decoded byte cap.
    3. `GalleryTelemetryCollector` subscribing via `ActivityListener` to `A2UiTelemetry.ActivitySourceName` (`"A2Ui.Core"`), `A2UiAvaloniaTelemetry.RendererActivitySourceName` (`"A2Ui.Avalonia.Renderer"`), `A2UiBlazorTelemetry.ActivitySourceName` (`"A2Ui.Blazor.Renderer"`), `A2UiAgUiTelemetry.ActivitySourceName` (`"A2Ui.AgUi"`), and `AgUiTelemetry.ActivitySourceName` (`"AgUi.Protocol"`), and via `MeterListener` to `A2UiTelemetry.MeterName` (`"A2Ui.Core"`) instruments `A2UiTelemetry.ErrorsInstrumentName` (`"a2ui.errors"`), `A2UiTelemetry.SurfaceOperationsInstrumentName` (`"a2ui.surface.operations"`), and `A2UiTelemetry.ActiveSurfacesInstrumentName` (`"a2ui.surfaces.active"`).
    4. Dynamic Basic Catalog `v1` Kitchen Sink payload builder (reading component names from `catalogs/basic/v1/catalog.json` or generated resource, 18 components at baseline) and shared Host Integration Code snippets for Blazor and Avalonia.
- **Rationale**: `ArchitectureInvariantTests.ProjectFiles_EnforceAotBrowserCpmAndLockStepBoundaries` requires every project under `src/` to be classified as a packable NuGet library with `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />`. Placing `A2Ui.Gallery.Shared` under `samples/` avoids shipping sample fixtures/UI helpers in NuGet packages while eliminating 3-way loader drift and duplicating `#payload=` / telemetry / Kitchen Sink logic across both Galleries.
- **Alternatives considered**:
  - *Put shared corpus loader under `src/A2Ui.Core/`*: Rejected — violates `src/` package purity and ships sample fixtures/helpers to consumers.
  - *Share via MSBuild `<Compile Include=...>` links*: Rejected — fragile IDE navigation and duplicates `<Content Link="Specs/..." />` globs across 3 `.csproj` files.

### 4. Decoupling `samples/A2Ui.CustomCatalog.Sample` by Renderer Boundary

- **Decision**:
  - Split the single monolithic `samples/A2Ui.CustomCatalog.Sample/A2Ui.CustomCatalog.Sample.csproj` (which currently references `Avalonia`, `A2Ui.Avalonia`, `A2Ui.Blazor`, `A2Ui.Core`, and `A2Ui.Composer`) into 3 non-packable (`<IsPackable>false</IsPackable>`) projects while preserving existing public namespaces (`Blazejewicz.A2Ui.CustomCatalog.Sample*`) and zero `InternalsVisibleTo`:
    1. `samples/A2Ui.CustomCatalog.Sample/`: renderer-agnostic `SampleCustomCatalog`, embedded `Catalog/catalog.json`, and `Composer/SampleCustomCatalogComposerData.cs` (references `src/A2Ui.Core` and `src/A2Ui.Composer` only).
    2. `samples/A2Ui.CustomCatalog.Sample.Avalonia/`: `MetricCardCatalogEntry`, `RatingBarCatalogEntry`, `SampleCustomCatalogAvaloniaExtensions.AddSampleCustomCatalog` (references `A2Ui.CustomCatalog.Sample`, `Avalonia`, `src/A2Ui.Avalonia`).
    3. `samples/A2Ui.CustomCatalog.Sample.Blazor/` (`Microsoft.NET.Sdk.Razor`): `MetricCard.razor/.cs`, `RatingBar.razor/.cs`, `SampleCustomCatalogBlazorExtensions.AddSampleCustomCatalog`, `wwwroot/css/sample-custom-catalog.css` (references `A2Ui.CustomCatalog.Sample`, `src/A2Ui.Blazor`).
  - Register all 3 in `A2Ui.slnx` and `A2Ui.Wasm.slnx`; update project references in `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Composer.Tests`, `A2Ui.Avalonia.Gallery`, `A2Ui.Blazor.Gallery.Client`, `A2Ui.Avalonia.Composer.Host`, and `A2Ui.Blazor.Composer.Host`, plus update `docs/custom-catalogs.md`.
- **Rationale**: Referencing the monolithic sample project directly would pull `Avalonia` into pure Blazor WASM hosts (`A2Ui.Blazor.Composer.Host`, `A2Ui.Blazor.Gallery.Client`) and pull `Microsoft.AspNetCore.Components.Web` + `A2Ui.Blazor` + Razor static web assets into Avalonia-only `net10.0-browser` WASM (`A2Ui.Avalonia.Composer.Host`), bloating trimming analysis and risking IL/trim warnings and Layer 3 Brotli budget overruns.
- **Alternatives considered**:
  - *Keep monolithic project and rely on IL trimmer*: Rejected — still adds unused packages to the restore/build graph and Razor static web assets (`_content/...`) are NOT trimmed by the IL linker.

### 5. Static `/playground/` Deployment of `A2Ui.Blazor.Gallery.Client`

- **Decision**:
  - Move `css/gallery.css` and `js/gallery-theme.js` from `samples/A2Ui.Blazor.Gallery/wwwroot/` to `samples/A2Ui.Blazor.Gallery.Client/wwwroot/` so server-hosted and standalone static builds share one asset set (served under `_content/A2Ui.Blazor.Gallery.Client/...` or `wwwroot/` root with relative paths verified for both).
  - Add `samples/A2Ui.Blazor.Gallery.Client/wwwroot/playground.html` with strict `<meta http-equiv="Content-Security-Policy">` (registered in `ArchitectureInvariantTests.StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`), `<base href="./" />`, `<div id="a2ui-playground-app"></div>`, external `<script src="_framework/blazor.webassembly.js" autostart="false"></script>`, and `<script type="module" src="js/playground-boot.js"></script>`.
  - `playground-boot.js` boots via `Blazor.start({ environment: "StandalonePlayground" })`. `samples/A2Ui.Blazor.Gallery.Client/Program.cs` mounts `PlaygroundApp` onto `#a2ui-playground-app` **only** when `builder.HostEnvironment.Environment == "StandalonePlayground"`, keeping server-hosted `/wasm` and `/auto` routes unchanged.
  - `HttpGalleryExampleSource` loads relative `"examples.json"` when in `StandalonePlayground` (subpath-safe under `/blazejewicz.a2ui/playground/`), and `"/api/examples"` in server-hosted modes.
  - Add a CLI export flag `--export-examples <outputPath>` to `samples/A2Ui.Blazor.Gallery/Program.cs` reusing `GalleryCorpusLoader` + `GalleryJsonContext` so `tools/assemble-pages.{sh,ps1}` emits `_site/playground/examples.json` and copies `playground.html` → `_site/playground/index.html` with zero duplicate serialization code.
- **Rationale**: Zero duplicated playground apps, zero server backend needed on GitHub Pages, strict `<meta>` CSP compliance, and zero impact on existing `/wasm`, `/auto`, `/server`, and `/wasm-stream` routes.
- **Alternatives considered**:
  - *Create a separate `A2Ui.Blazor.Playground` project*: Rejected — duplicates `GalleryWorkspace` and `Gallery.Client` setup.
  - *Embed `examples.json` as an assembly resource*: Rejected — inflates WASM download size even when server-hosted `/wasm` fetches `/api/examples`.

### 6. Zero Public API Changes in `src/A2Ui.Composer*` (`0.2.0-preview.1` Unchanged)

- **Decision**: Leave all 3 preview Composer packages (`src/A2Ui.Composer`, `src/A2Ui.Composer.Blazor`, `src/A2Ui.Composer.Avalonia`) untouched at `0.2.0-preview.1`. All host-level additions (direct top-level notice, `?catalog=sample` parsing, `DecompressionStream("gzip")` boot loader) live inside `samples/A2Ui.{Blazor,Avalonia}.Composer.Host/`.
- **Rationale**: Pillar 3 verified `BasicCatalogComposerData.MergeCustomCatalog`, `ComposerBridgeSession.BuildCatalogPayload`, `A2UiBlazorOptions.RegisterCatalog`, `A2UiAvaloniaOptions.RegisterCatalog`, and `AddA2UiComposerBlazor(configure, configureBlazor)` / `AddA2UiComposerAvalonia(configure, configureAvalonia)` already provide every hook needed.
- **Alternatives considered**:
  - *Add a standalone-notice option to `A2UiComposerOptions`*: Rejected — YAGNI; only sample hosts need a static HTML notice linking to `/composer/` and `/playground/`.

### 7. Browser-Native `DecompressionStream("gzip")` WASM Boot Loader

- **Decision**:
  - Implement external ES modules `samples/A2Ui.Blazor.Composer.Host/wwwroot/js/host-boot.js` (with `<script src="_framework/blazor.webassembly.js" autostart="false"></script>`) and update `samples/A2Ui.Avalonia.Composer.Host/wwwroot/main.js` (via `dotnet.withResourceLoader(...)`).
  - **Step 1 (Direct-open short-circuit)**: Check `window.parent === window`. If top-level, unhide static `#a2ui-standalone-notice` (linking to `../composer/` and `../playground/`) and return without downloading WASM or framework files.
  - **Step 2 (Compression probe)**: Issue `HEAD _framework/dotnet.js` and inspect `Content-Encoding`. If the server already negotiates `br` or `gzip` (such as `WasmStaticHostServer` in Layer 3 or Brotli-enabled CDNs), return `defaultUri` strings untouched so native HTTP compression is used directly.
  - **Step 3 (Plain static gzip decompression)**: If no `Content-Encoding` header is present and `typeof DecompressionStream === "function"`, fetch `${defaultUri}.gz` for binary framework assets (`dotnetwasm`, `assembly`, `pdb`, `icu`, `globalization`, etc.) — **never** for `dotnetjs` or `configuration` (which always return `defaultUri` strings). Decompress via `response.body.pipeThrough(new DecompressionStream("gzip"))` and return `new Response(stream, { headers: { "Content-Type": contentType } })` with `"application/wasm"` for `.wasm` so `WebAssembly.instantiateStreaming()` stays intact. Fall back cleanly to `fetch(defaultUri)` if `.gz` is missing or returns non-OK.
- **Rationale**: Adds 0 KB third-party JS decoders (unlike vendored Brotli JS), keeps strict `<meta>` CSP intact, avoids double-decompression on Brotli-capable hosts, and captures ~87–89% of Brotli's savings over plain static HTTP (`dotnet.native.*.wasm` + all `.gz` framework assets).
- **Alternatives considered**:
  - *Vendor `decode.min.js` Brotli decoder*: Rejected — ~36–50 KB third-party JS, higher memory overhead, breaks `WebAssembly.instantiateStreaming()`.
  - *Unconditionally fetch `.gz`*: Rejected — wastes requests or breaks on servers that transparently compress `.js`/`.wasm` or strip `.gz` sidecars.

### 8. One-Command Local Real Composer (`tools/composer-dev.mjs`) & `.gitignore`

- **Decision**:
  - Add `/.composer-src/` to `.gitignore` (`ArchitectureInvariantTests.EnumerateRepoPackageJsonFiles` already skips `.composer-src`).
  - Add `tools/composer-dev.mjs` reading `tests/composer-pin.json` (`repository`, `commit`, `nodeVersion`, `yarnVersion`) and `.nvmrc` (`24`). Fail fast with an actionable error if Node major version mismatches or Corepack is unavailable.
  - Auto-clone & build pinned `a2ui-project/composer` once into `.composer-src/` with a stamp file `.composer-src/.a2ui-built-sha` matching the pinned SHA (skipping clone/install/build on repeat runs for `<= 10 s` startup).
  - Run a single loopback HTTP server on `http://127.0.0.1:4200` (configurable `--port`), serving Composer at `/` with SPA fallback, proxying `/a2ui/blazor/` and `/a2ui/avalonia/` to live `dotnet watch` child processes (using `Properties/launchSettings.json` ports `5121`/`5122`) or serving trimmed Release `publish/wwwroot/` under `--published`, dynamically synthesizing `composer-config.json` (`allowedOrigins: ["http://127.0.0.1:<port>"]`) and strict `frame-ancestors 'self' http://127.0.0.1:<port>` CSP, and supporting `--renderer blazor|avalonia|both`, `--custom-catalog` (appending `?catalog=sample`), `--route /demos|/gallery`, and `--no-open`. Cleanly terminate child processes on `SIGINT`/`SIGTERM`/exit.
- **Rationale**: Reuses the proven static-server/routing design from `tools/verify-real-composer.mjs`, eliminates Chrome 142+ Local Network Access prompts and `#allow-origin-btn` dialogs, requires zero Gemini API keys for `/gallery` and `/demos`, and keeps pure `.NET` workflows completely decoupled from Node.js.
- **Alternatives considered**:
  - *Adopt .NET Aspire `AppHost`*: Rejected — YAGNI, adds Docker/DCP overhead, cannot replace cloning/building `a2ui-project/composer`, and degrades `dotnet watch` ergonomics.
  - *Two separate loopback ports*: Rejected — triggers `#allow-origin-btn` dialogs and LNA friction.

### 9. Same-Origin Static GitHub Pages Composer, GA4 Stripping, Cleanup & Version Stamping

- **Decision**:
  - Update `.github/workflows/pages.yml` to add `actions/setup-node@v4` with **`node-version-file: .nvmrc`** (required by `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows`), enable Corepack, checkout `a2ui-project/composer` at the pinned SHA in `tests/composer-pin.json`, SHA-cache `.composer-src/shell/dist/a2ui-composer/browser` and `.composer-src/.yarn/cache` (matching `composer-nightly.yml`), build with `--base-href "${base_path}/composer/"`, and pass `--composer-dist` to `tools/assemble-pages.sh`.
  - Update `tools/assemble-pages.sh` (`--composer-dist <dir>`, `--build-composer`) and `tools/assemble-pages.ps1` (`-ComposerDist <dir>`, `-BuildComposer`) to:
    1. Auto-include `/composer/` when the flag is supplied or `.composer-src/shell/dist/a2ui-composer/browser` exists, build pinned Composer when `--build-composer`/`-BuildComposer` is passed, or allow pure-`.NET` local assembly when omitted and uncached (while `pages.yml` and full `Layer=PagesStaticSite` E2E require `/composer/`).
    2. Strip GA4 tags (`googletagmanager.com/gtag/js` and inline `gtag`/`dataLayer` `<script>` blocks) deterministically from `_site/composer/index.html` and write `_site/composer/404.html` SPA fallback copy.
    3. Allowlist both the assembled Pages origin (e.g., `https://peterblazejewicz.github.io`) and `https://a2ui-project.github.io` in `_site/{blazor,avalonia}-composer/composer-config.json` (deleting `.br`/`.gz` sidecars for `composer-config.json`).
    4. Purge stale fingerprinted `dotnet.native.*.wasm` files (asserting exactly 1 per host) and delete all `.br` sidecars in `_site/` (keeping `.gz` sidecars for the native gzip loader).
    5. Auto-stamp `{{VERSION}}` in `site/index.html` from `Directory.Build.props` `<VersionPrefix>` alongside existing `{{SITE_BASE_URL}}` / `{{SITE_BASE_URL_ENCODED}}` placeholders.
    6. Assemble `_site/playground/` from `A2Ui.Blazor.Gallery.Client` publish output (`playground.html` → `index.html`) + generated `examples.json`.
  - Update `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` (`Layer=PagesStaticSite`) to assert same-origin `/composer/`, 0 GA4/external tracker requests, 0 `#allow-origin-btn` dialogs, 0 console/page errors, `>= 55%` cold-start transfer reduction (`<= 2.8 MiB` Blazor, `<= 7.5 MiB` Avalonia), non-blank direct-open notices, exactly 1 `dotnet.native.*.wasm` per host, `/playground/` load under strict `<meta>` CSP, and dynamic `<VersionPrefix>` parity with `Directory.Build.props`.
- **Rationale**: Eliminates cross-origin confirmation prompts, removes third-party trackers, stops stale WASM fingerprint bloat, keeps `site/index.html` version always truthful, and leaves local pure-`.NET` `assemble-pages` runs working without Node.js.
- **Alternatives considered**:
  - *Link out to `https://a2ui-project.github.io/composer/` (predecessor `O2`)*: Explicitly reversed for `0.7.0` to eliminate `#allow-origin-btn` prompts and decouple `/composer/` validation from upstream Pages availability.

### 10. Adopter Front Door & Compile-Checked Quickstart Snippets

- **Decision**:
  - Rewrite the top of `README.md` and create `docs/getting-started.md` with:
    - A 4-row *"Which package do I install?"* matrix (explicitly noting `Blazejewicz.A2Ui.Core` is transitive and library consumers only need `.NET 10` SDK while repository builds use the pinned `.NET 11` SDK).
    - Compile-checked ~15-line Hello World snippets for Blazor (`AddA2UiBlazor` + `A2UiSurface`) and Avalonia (`AddA2UiAvalonia` + `A2UiSurface` + `HostServices`).
    - A 30-second repository map and links from `site/index.html` (fixing `site/index.html` to show `{{VERSION}}` auto-stamped single-renderer install commands and honest local-feed instructions until NuGet.org publishing starts).
  - Add `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs` and `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs` executing real compiling equivalents of the Hello World snippets and asserting exact fenced-block parity against `README.md` and `docs/getting-started.md`.
- **Rationale**: Guarantees quickstart docs never drift from live public APIs without creating two extra sample `.csproj` projects.
- **Alternatives considered**:
  - *Two standalone `.csproj` quickstart samples*: Rejected — adds solution maintenance overhead for ~15-line snippets.

## Unverified Runtime, Browser & Platform Assumptions

Each assumption below must be verified by its paired check during implementation:

| Assumption | Verifying Test / Check |
|---|---|
| `TreatWarningsAsErrors` / `EnforceCodeStyleInBuild` relaxation in `Debug` never leaks into `Release` or `CI` builds, and `GenerateDocumentationFile` stays enabled on all 8 `src/` libraries | Deliberate warning smoke test in `Debug` (warns, succeeds) vs. `Release` (`tools/verify.ps1`, `tools/verify.sh`, `.github/workflows/ci.yml` fail with exit code ≠ 0) + `tools/pack.ps1` / `tools/pack.sh` confirming XML docs in all 8 packs |
| In-app `ActivityListener` + `MeterListener` telemetry runs cleanly in browser WebAssembly (`A2Ui.Blazor.Gallery` `/wasm`, `/auto`, and static `/playground/`) with zero CSP violations | `A2Ui.Blazor.E2E.Tests` (`/wasm`, `/auto`) and `GitHubPagesStaticSiteE2eTests` (`/playground/`) |
| Static `/playground/` subpath deployment (`/blazejewicz.a2ui/playground/`) works with relative `examples.json` and strict `<meta>` CSP without breaking server-hosted `/wasm` and `/auto` routes | `ArchitectureInvariantTests.StaticHtmlPages_EnforceStrictMetaCspWithoutInlineScriptsOrStyles`, `A2Ui.Blazor.E2E.Tests`, and `GitHubPagesStaticSiteE2eTests` |
| `DecompressionStream("gzip")` ES-module loader achieves `>= 55%` cold-start transfer reduction (`<= 2.8 MiB` Blazor, `<= 7.5 MiB` Avalonia) on plain static HTTP while preserving `WebAssembly.instantiateStreaming()` and keeping JS boot entries as URL strings | `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) |
| Pinned `a2ui-project/composer` (`tests/composer-pin.json`) builds cleanly with `--base-href=/blazejewicz.a2ui/composer/` and GA4 stripping yields 0 external tracker requests and 0 `#allow-origin-btn` prompts same-origin | `GitHubPagesStaticSiteE2eTests` and `node tools/verify-real-composer.mjs` |
| Split `A2Ui.CustomCatalog.Sample.{Blazor,Avalonia}` referenced for opt-in `?catalog=sample` keeps default WASM Composer host transfers within existing Layer 3 Brotli budgets (`2,240,049` B Blazor; `5,423,711` B Avalonia) | `A2Ui.Wasm.E2E.Tests` Layer 3 budget assertions |
| Both `A2Ui.Blazor.Composer.Host` (`net10.0`) and `A2Ui.Avalonia.Composer.Host` (`net10.0-browser`) run cleanly under `dotnet watch` behind `tools/composer-dev.mjs` (repeat startup `<= 10 s`, with `--published` as fallback for trimmed Release verification) | Manual smoke run of `node tools/composer-dev.mjs` (and `--published`) |
| `tools/pack.ps1` and `tools/pack.sh` local-mode printed `dotnet add package` commands succeed (`exit 0`, zero `NU1101`) in a clean temporary `.NET 10` consumer app | Manual/scripted smoke test on Windows PowerShell 5.1 and Bash |
