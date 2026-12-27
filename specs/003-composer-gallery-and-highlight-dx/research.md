# Phase 0 Research: Composer Gallery Coverage, Component Highlighting, Theme Presets, and Node.js LTS Governance

**Feature**: `003-composer-gallery-and-highlight-dx` | **Date**: 2026-12-27 | **Spec**: [spec.md](spec.md)

All unknowns from the Technical Context are resolved below. Newly proposed types, members, and files are marked `[NEW]` to distinguish them from existing repository code.

---

## R1 — Shared `BasicCatalogComposerData` & Offline/CSP-Safe Media

- **Decision**: Add `[NEW]` static helper `BasicCatalogComposerData` in `src/A2Ui.Composer/BasicCatalogComposerData.cs` exposing:
  - `CreateDefaultComponentUsages()` returning fresh cloned usage entries for all 18 Basic Catalog `v1` components (`AudioPlayer`, `Button`, `Card`, `CheckBox`, `ChoicePicker`, `Column`, `DateTimeInput`, `Divider`, `Icon`, `Image`, `List`, `Modal`, `Row`, `Slider`, `Tabs`, `Text`, `TextField`, `Video`).
  - `CreateDefaultDemos()` returning fresh cloned curated `v1.0` demos: retaining `"Interactive Button"` (`interactive-button`) and `"Profile Form"` (`profile-form`), plus `"Validated Signup Form"` (`validated-signup`), `"Tabs, List & Modal"` (`workspace-tabs-and-modal`), and `"Media & Icons Showcase"` (`media-showcase`).
  - `PopulateBasicCatalogDefaults(this A2UiComposerOptions options, JsonElement? basicCatalogSchema = null)` to eliminate duplicated setup between `samples/A2Ui.Blazor.Composer.Host/ComposerHostCatalogData.cs` and `samples/A2Ui.Avalonia.Composer.Host/Program.cs`.
  - `MergeCustomCatalog(this A2UiComposerOptions options, JsonElement? catalogSchema = null, IEnumerable<ComposerDemo>? demos = null, IReadOnlyDictionary<string, ComposerComponentUsage>? componentUsages = null)` for additive, non-mutating custom `@catalogId` merging (appending catalog schemas, upserting/appending demos by `Id`, and upserting/overriding component usages by component type key).
  - For media entries, use an inline 1×1 PNG `data:image/png;base64,...` URI for `Image` and `Video.posterUrl`, an inline minimal silent PCM WAV `data:audio/wav;base64,...` URI for `AudioPlayer`, and `https://example.com/sample-video.mp4` for `Video.url`. All internal JSON templates are stored as raw strings or cloned on every call so callers never mutate shared default instances.
- **Rationale**: `MediaUrlPolicy` (`src/A2Ui.Core/Rendering/MediaUrlPolicy.cs`) allows `http`, `https`, `image/png`, and `audio/wav` `data:` URLs while explicitly blocking `image/svg+xml` and `text/html`. Inline raster PNG and minimal silent WAV keep Gallery previews offline-safe and deterministic with negligible WASM payload overhead, matching strict CSP (`img-src 'self' https: data:; media-src 'self' https: data:`) and `tests/A2Ui.Wasm.E2E.Tests/Fixtures/ComposerE2ePayloads.cs`.
- **Alternatives considered**:
  - Keeping separate setup helpers in Blazor and Avalonia hosts — rejected (causes drift and duplicates Basic Catalog JSON).
  - Bundling binary MP4/PNG asset files in `wwwroot` — rejected (threatens trimmed compressed WASM budgets `< 2,240,049` bytes Blazor and `< 5,423,711` bytes Avalonia).
  - Using `data:image/svg+xml` for `Image` — rejected (blocked by `MediaUrlPolicy`).

---

## R2 — `SupportsHighlight` DI Defaults

- **Decision**: Keep `A2UiComposerOptions.SupportsHighlight` defaulting to `false` (preserving bare `AddA2UiComposer` and headless bridge sessions). Update `AddA2UiComposerBlazor` (`src/A2Ui.Composer.Blazor/DependencyInjection/A2UiComposerBlazorServiceCollectionExtensions.cs`) and `AddA2UiComposerAvalonia` (`src/A2Ui.Composer.Avalonia/DependencyInjection/A2UiComposerAvaloniaServiceCollectionExtensions.cs`) to configure `options.SupportsHighlight = true` *before* invoking the caller's optional `configure` delegate so UI hosts advertise `supportsHighlight: true` on `RENDERER_READY` automatically while still letting callers override it to `false`. Update `tests/A2Ui.Composer.Tests/ComposerBridgeSessionTests.cs` (`AddA2UiComposerBlazor_DefaultsSupportsHighlightToFalse`) to verify the clarified contract across `AddA2UiComposer` (`false`), `AddA2UiComposerBlazor` (`true`, overridable to `false`), and `AddA2UiComposerAvalonia` (`true`, overridable to `false`).
- **Rationale**: Satisfies Clarification Q4 with zero extra configuration for Blazor and Avalonia UI hosts while preventing false highlight advertising on headless sessions.
- **Alternatives considered**:
  - Changing `A2UiComposerOptions.SupportsHighlight` default to `true` globally — rejected (misrepresents headless bridge sessions).
  - Keeping `false` everywhere and setting `true` only in sample hosts — rejected (forces boilerplate on every UI host consumer).

---

## R3 — Blazor Strict-CSP Zero-Layout-Shift Highlighting

- **Decision**:
  - Subscribe `Blazejewicz.A2Ui.Composer.Blazor.A2UiComposerHost` (`src/A2Ui.Composer.Blazor/Components/A2UiComposerHost.razor.cs`) to `ComposerBridgeSession.HighlightRequested` and clear active highlight state when `SurfacesChanged` removes the targeted surface (or on `DisposeAsync`).
  - Render `data-a2ui-highlight-surface`, `data-a2ui-highlight-component`, and `data-a2ui-highlight-label` attributes on the root `.a2ui-composer-host` element in `A2UiComposerHost.razor` (and capture `@ref="_hostElement"`) so bUnit tests can assert highlight lifecycle directly without requiring a full browser DOM.
  - Extend `src/A2Ui.Composer.Blazor/wwwroot/js/a2ui-composer-blazor.js` with `[NEW] setHighlight(hostElement, surfaceId, componentId, label)`. Invoke it lazily inside `OnAfterRenderAsync` *only* when highlight state changed so existing non-highlight bUnit tests that do not stub `a2ui-composer-blazor.js` stay unaffected.
  - In `setHighlight`, clear any previous `[data-a2ui-highlighted]` attribute inside `hostElement`, then match the target element using exact JavaScript `getAttribute("data-a2ui-surface-id") === surfaceId` and `getAttribute("data-a2ui-id") === componentId` comparisons (zero CSS selector interpolation/injection). When matched, set `data-a2ui-highlighted="true"` and (if `label` is non-empty) `data-a2ui-highlight-label`. When unmatched or cleared, leave no element highlighted.
  - Add `[NEW] src/A2Ui.Composer.Blazor/wwwroot/css/a2ui-composer-host.css` styling `[data-a2ui-highlighted="true"]` via `position: relative; outline: var(--a2ui-stroke-width-focus) solid var(--a2ui-color-stroke-focus); outline-offset: var(--a2ui-focus-offset);` and rendering the optional label via `::after { content: attr(data-a2ui-highlight-label); position: absolute; ... }` (`pointer-events: none`, `max-width`, `overflow: hidden`, `text-overflow: ellipsis`, `white-space: nowrap`). Link `_content/Blazejewicz.A2Ui.Composer.Blazor/css/a2ui-composer-host.css` in `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`.
- **Rationale**: Pure CSS `outline` + `::after` `attr(...)` causes zero layout shift, obeys strict CSP (`style-src 'self'` without `'unsafe-inline'`), renders labels strictly as escaped plain text (zero `MarkupString`, zero XSS), never mutates child nodes inside Blazor's `RenderTree`, and requires zero changes to `Blazejewicz.A2Ui.Blazor`.
- **Alternatives considered**:
  - Adding Composer highlight parameters to `A2UiSurface` / `A2UiNode` in `A2Ui.Blazor` — rejected (couples the core renderer package to preview Composer concepts).
  - Appending floating overlay `<div>` nodes via JS — rejected (conflicts with Blazor DOM diffing and requires manual resize tracking).

---

## R4 — Avalonia Zero-Layout-Shift Highlighting via `AdornerLayer`

- **Decision**:
  - Subscribe `Blazejewicz.A2Ui.Composer.Avalonia.A2UiComposerHost` (`src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs`) to `ComposerBridgeSession.HighlightRequested` and expose a read-only `[NEW] ActiveHighlight` (`ComposerHighlightEventArgs?`) property for deterministic testing.
  - Keep `this.Content = this._surfacePanel` unchanged (preserving `ComposerHostIntegrationTests`'s `Assert.IsType<StackPanel>(host.Content)` contract and avoiding layout restructuring).
  - Locate the target `Control` inside the active `A2UiSurface` (`this._surfaces[surfaceId]`) by matching `AutomationProperties.GetAutomationId(control)` (written by `A2UiRenderer.ApplyAutomationId`) across visual descendants (falling back to logical descendants if needed before layout attach).
  - Render the highlight using Avalonia `12.2.2`'s `AdornerLayer.SetAdorner(target, adorner)` and `AdornerLayer.SetIsClipEnabled(adorner, false)` (confirmed present in `Avalonia.Controls.dll` `12.2.2`). The adorner is a non-hit-testable (`IsHitTestVisible = false`) container holding a `2px` `Border` using `{DynamicResource A2UiColorStrokeFocusBrush}` (fallback `#0F6CBD`) and, when `label` is non-empty, a plain-text `TextBlock` badge (`TextTrimming = TextTrimming.CharacterEllipsis`, `MaxWidth = 240`, `IsHitTestVisible = false`).
  - Clear the previous adorner (`AdornerLayer.SetAdorner(previous, null)`) on target change, explicit clear payload (`null`/empty/missing IDs), unknown target, surface removal or instance replacement in `SyncSurfaces`, and `Dispose()`.
- **Rationale**: `AdornerLayer` tracks control bounds automatically with zero layout shift, keeps hit-testing transparent, preserves `A2UiComposerHost.Content`, and requires zero changes to `Blazejewicz.A2Ui.Avalonia`.
- **Alternatives considered**:
  - Wrapping `this._surfacePanel` in a `Grid` + `Canvas` overlay — rejected (breaks `host.Content` type contract and requires manual coordinate transforms).
  - Modifying target control `BorderBrush`/`BorderThickness` — rejected (not all controls are `Border`/`TemplatedControl`, and changing thickness shifts layout).

---

## R5 — `?preset=fluent2|composer` Query Parameter Switching

- **Decision**:
  - Add `[NEW] ComposerThemePreset` (`Fluent2`, `Composer`) and `[NEW] ComposerThemePresetParser` (`ParseFromUri(string?)`, `ParsePresetValue(string?)`) in `src/A2Ui.Composer/ComposerThemePreset.cs` using pure BCL URI query parsing (zero ASP.NET Core dependency). Missing, empty, or unrecognized values default to `Fluent2`; `"composer"` (case-insensitive) resolves to `Composer`; duplicate `preset` parameters evaluate the first occurrence (matching `URLSearchParams.get("preset")`, defaulting to `Fluent2` if empty or unrecognized); `?origin=...` and all other query parameters remain untouched.
  - **Blazor WASM host**: Remove the static `<link rel="stylesheet" href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css" />` from `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html`. Add `[NEW] samples/A2Ui.Blazor.Composer.Host/wwwroot/js/preset-init.js` referenced via `<script type="module" src="js/preset-init.js"></script>` (strict CSP compliant, zero inline script) that reads `new URLSearchParams(window.location.search).get("preset")`, sets `<html data-a2ui-preset="fluent2|composer">`, and inserts `<link rel="stylesheet" href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css" />` immediately before `css/host.css` only when `preset === "composer"`.
  - **Avalonia WASM host**: Parse `args[0]` (`globalThis.location.href` passed by `wwwroot/main.js`) with `ComposerThemePresetParser.ParseFromUri` in `samples/A2Ui.Avalonia.Composer.Host/Program.cs` and assign `avaloniaOptions.UseComposerTheme = preset == ComposerThemePreset.Composer;` (replacing hardcoded `true`). Update `samples/A2Ui.Avalonia.Composer.Host/wwwroot/main.js` to set `document.documentElement.setAttribute("data-a2ui-preset", preset)` using the same query rule so browser E2E checks can inspect the active preset uniformly across both hosts.
- **Rationale**: Satisfies Clarification Q1 cleanly, stays orthogonal to `SET_THEME` (`light`/`dark`), respects strict CSP (`script-src 'self' 'wasm-unsafe-eval'`), avoids transferring `a2ui-composer.css` on default `fluent2` loads, and preserves `?origin=...` bridge origin resolution.
- **Alternatives considered**:
  - Inline `<script>` inside `index.html` — rejected (violates strict CSP).
  - Loading both stylesheets and disabling one via JS after Blazor boot — rejected (extra transfer bytes and flash of wrong preset).

---

## R6 — Node.js LTS Tooling Pinning (`.nvmrc` Only, No `package.json`)

- **Decision**:
  - Add root `.nvmrc` containing `24` (LF-terminated) for local `nvm` auto-switching DX.
  - Update `.github/workflows/composer-nightly.yml` so `actions/setup-node@v4` uses `node-version-file: .nvmrc` (removing `node_ver` output extraction from the `jq` step).
  - Do **not** add a `package.json` in Milestone 3 (Clarification Q2 / Constitution Principle V).
  - Add `[NEW] NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` verifying:
    - root `.nvmrc` exists and parses as a positive integer major version matching `tests/composer-pin.json`'s `nodeVersion` (`24`);
    - every `actions/setup-node` step in `.github/workflows/*.yml` specifies `node-version-file: .nvmrc` (or matches the pinned major version, with no drift);
    - if any repo-managed `package.json` exists outside `node_modules`/`bin`/`obj`, its `engines.node` and `engines.npm` lock to the pinned Node major line.
  - Lifecycle check (Clarification Q3): Node.js 24 (*Krypton*) entered Active LTS on 2025-10-28 and transitioned to Maintenance LTS on 2026-10-20 (critical bug fixes and security updates through EOL 2028-04-30), aligned with `tests/composer-pin.json` (`"nodeVersion": "24"`) for pinned `a2ui-project/composer` (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`). Note: Node.js 26 became Active LTS in October 2026; upgrading Composer's pinned Node version is deferred until upstream `a2ui-project/composer` pin bumps.
- **Rationale**: Zero Node.js dependency in `.NET` builds (`A2Ui.slnx`, `tools/A2Ui.TokenGen`, `tools/verify.ps1` / `tools/verify.sh`), effortless local `nvm use` switching, and CI parity guaranteed by an automated test.
- **Alternatives considered**:
  - Adding `tools/package.json` — rejected (Clarification Q2; `verify-real-composer.mjs` has no committed lockfile or `node_modules`).
  - Moving `.nvmrc` to Node 26 — rejected (would drift from `tests/composer-pin.json`'s `"nodeVersion": "24"`).

---

## R7 — Chrome 142+ Local Network Access Behavior (`docs/composer-dx.md`)

- **Decision**: Document verified Chrome 142+ Local Network Access (`loopback-network`) behavior in `[NEW] docs/composer-dx.md` (linked from `README.md`):
  - Requests from a public HTTPS origin (`https://a2ui-project.github.io/composer/`) to local loopback (`http://localhost` / `http://127.0.0.1`) require a secure context and trigger a browser permission prompt (`loopback-network`).
  - Running `a2ui-project/composer` locally on loopback keeps both origins in the loopback address space and avoids prompts.
  - Developers testing local renderers against public Composer can grant the prompt, check `chrome://flags/#local-network-access-check` when debugging, and verify `allow="loopback-network"` / non-opaque iframe sandbox constraints when embedding cross-origin hosts.
  - Verify against a manual Chromium browser session before finalizing `docs/composer-dx.md` (per `spec.md` Assumptions).
- **Alternatives considered**: Omitting Chrome 142+ guidance — rejected (frequent friction point for local Composer evaluation).

---

## R8 — Preview Composer Package Release (`0.2.0-preview.1`) & Constitution Baseline Note

- **Decision**:
  - Bump `<VersionPrefix>` from `0.1.0` to `0.2.0` (retaining `<VersionSuffix>preview.1</VersionSuffix>` and omitting `<LockStepTrain>`) in:
    - `src/A2Ui.Composer/A2Ui.Composer.csproj`
    - `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`
    - `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`
  - Keep `Directory.Build.props` at `<VersionPrefix>0.5.0</VersionPrefix>` (5 `lock-step:a2ui` packages unchanged).
  - Update `CHANGELOG.md` (new `0.2.0-preview.1` preview Composer entry under `[Unreleased]` or dedicated preview section), `AGENTS.md` (line 40 `0.1.0-preview.1` → `0.2.0-preview.1`), `README.md` (Composer preview version refs + link to `docs/composer-dx.md`), and `docs/theming.md` (`?preset=fluent2|composer` & custom Composer theme-swapping section).
  - `.specify/memory/constitution.md` was amended via PATCH (`1.0.0` → `1.0.1`) to use version-agnostic wording (`0.x.y-preview.*`) for the 3 preview Composer packages.
  - Keep `tools/verify-real-composer.mjs` compatible with existing `"Interactive Button"` and `"Profile Form"` titles while optionally asserting expanded demos/usages and `supportsHighlight`.
- **Rationale**: Preserves strict package-train isolation (Constitution Principle V) and avoids editing governance documents unprompted.
