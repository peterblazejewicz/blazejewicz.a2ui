# Feature Specification: Composer Gallery Coverage, Component Highlighting, Theme Presets, and Node.js LTS Governance

**Feature Branch**: `feat/milestone-003`

**Created**: 2026-12-27

**Status**: Draft

**Protocol Versions**: v1.0 (with v0.9 / v0.9.1 bridge compatibility preserved)

**Affected Scope**: Composer / Avalonia / Blazor / Samples / Tooling / Documentation

**Upstream References**: `catalogs/basic/v1/catalog.json`, `specification/v1_0/` (read-only; Basic Catalog v1 18 components and A2UI v1.0 envelopes), and pinned `a2ui-project/composer` commit `00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee` (`tests/composer-pin.json`)

**Input**: User description: "/speckit-specify using docs/ideas/post-0.4-roadmap-vision.md document start Milestone 3 implemenation. Keep our way of working (up to 3 subagents working on the tasks), use reviews, skills and tools available. The branch: feat/milestone-003"

Seed input from `docs/ideas/post-0.4-roadmap-vision.md` (Milestone 3): "Upgrade `Blazejewicz.A2Ui.Composer*` to `0.2.0-preview.1` (outside `lock-step:a2ui`) to simplify local Composer DX: extract a shared Basic Catalog Composer data helper covering all 18 Basic Catalog v1 `ComponentUsages` and multi-component `Demos` with custom-catalog merge support; wire `HIGHLIGHT_COMPONENT` (`SupportsHighlight = true`) in both Blazor and Avalonia `A2UiComposerHost` controls; add `?preset=fluent2|composer` style switching and clear docs on swapping in consumer-specific themes when previewing in Composer; and lock Node.js/npm LTS requirements via root `.nvmrc`, package-level `engines` (where applicable), and GitHub Actions workflow pinning aligned with `tests/composer-pin.json` while keeping core `.NET` builds Node-free."

## Clarifications

### Session 2026-12-27

- Q: When a Blazor or Avalonia Composer preview host is opened without a `?preset=` query parameter, which visual theme preset should it apply by default? → A: Default to `fluent2` when `?preset=` is omitted or unrecognized; require `?preset=composer` to enable the Composer parity overlay.
- Q: Should Milestone 3 add a lightweight `tools/package.json` with `"engines"` locked to Node 24/npm for `verify-real-composer.mjs` and local Composer scripts, or keep only root `.nvmrc` and CI workflow pinning without introducing a `package.json`? → A: Keep root `.nvmrc` for local `nvm` auto-switching DX (aligned with `tests/composer-pin.json` and `node-version-file: .nvmrc` in CI workflows) and do not introduce a `package.json` in Milestone 3; `"engines"` locking applies only if a repo-managed `package.json` is added in the future.
- Q: How should the specification handle the two external claims flagged by `spec-fact-check`—citing `Chrome 142+` Local Network Access behavior and asserting Node `24` as "the active Node.js LTS major version"? → A: Reference the Node.js major version pinned in `tests/composer-pin.json` (`24`), and add explicit `## Assumptions` entries with verification checks for both Node 24 LTS status and Chrome 142+ Local Network Access prompts.
- Q: Should `SupportsHighlight` default to enabled automatically for Blazor and Avalonia UI Composer hosts (`AddA2UiComposerBlazor` / `AddA2UiComposerAvalonia`), or require every host to opt in explicitly? → A: Keep bare `A2UiComposerOptions.SupportsHighlight` at `false` for headless sessions, and default it to `true` inside `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` (overridable to `false` by callers).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Complete 18-Component Basic Catalog Gallery Usages, Curated Multi-Component Demos, and Custom-Catalog Merge Helper (Priority: P1)

A `.NET` developer evaluating `Blazejewicz.A2Ui` inside A2UI Composer can browse ready-to-inspect usage examples for every single Basic Catalog `v1` component (all 18, instead of only `Text` and `Button`) alongside curated multi-component demos showcasing real interactions—two-way bindings, validation checks, modals, tabs, lists, and media. Both Composer sample hosts (`samples/A2Ui.Blazor.Composer.Host` and `samples/A2Ui.Avalonia.Composer.Host`) share a single reusable `BasicCatalogComposerData` helper in `Blazejewicz.A2Ui.Composer` rather than duplicating setup logic, and consumers building domain-specific catalogs can additively merge their custom `@catalogId` schemas, demos, and component usages alongside the Basic Catalog defaults without mutating shared defaults.

**Why this priority**: Complete 18/18 Gallery coverage and curated demos are the highest-value onboarding improvement for developers learning A2UI in Composer, and the shared helper eliminates host duplication while setting up clean custom-catalog extensibility.

**Independent Test**: Invoke `GET_COMPONENT_USAGES` and `GET_DEMOS` against both Composer hosts (via unit/integration tests, Tier 3 WASM E2E, and Layer 4 real Composer verification), confirm all 18 Basic Catalog `v1` components and all curated demos (including `"Interactive Button"` and `"Profile Form"`) render cleanly with zero errors, and verify additive custom `@catalogId` merging preserves immutable Basic Catalog defaults.

**Acceptance Scenarios**:

1. **Given** either Composer host initialized with the shared `BasicCatalogComposerData` helper, **When** Composer sends `GET_COMPONENT_USAGES`, **Then** the response includes valid usage examples for all 18 Basic Catalog `v1` components (`AudioPlayer`, `Button`, `Card`, `CheckBox`, `ChoicePicker`, `Column`, `DateTimeInput`, `Divider`, `Icon`, `Image`, `List`, `Modal`, `Row`, `Slider`, `Tabs`, `Text`, `TextField`, `Video`), and every entry renders cleanly on both hosts with media entries conforming to `MediaUrlPolicy` and offline/strict-CSP constraints.
2. **Given** either Composer host initialized with the shared `BasicCatalogComposerData` helper, **When** Composer sends `GET_DEMOS`, **Then** the response includes `"Interactive Button"`, `"Profile Form"`, and curated multi-component demos covering two-way bindings, validation checks, modals, tabs, lists, and media, and every demo renders cleanly on both hosts with zero errors.
3. **Given** a consumer application supplying custom `@catalogId` schemas, demos, and component usages to the shared helper's additive merge API, **When** merged with Basic Catalog defaults, **Then** both Basic Catalog and custom entries are returned, consumer-provided entries can override matching keys if desired, and the shared Basic Catalog default instances remain unmutated for subsequent callers.

---

### User Story 2 - End-to-End Component Highlighting (`HIGHLIGHT_COMPONENT`) Across Both Renderers (Priority: P2)

A developer inspecting surfaces inside A2UI Composer can hover or select a component in the Composer inspector and immediately see the matching node highlighted inside both the Blazor and Avalonia renderer previews, complete with an optional plain-text label indicator and zero layout shift. `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` default `SupportsHighlight` to `true` (overridable to `false` by callers) so Blazor and Avalonia UI hosts advertise `supportsHighlight: true` on `RENDERER_READY` automatically, while bare/headless `A2UiComposerOptions` instances keep `SupportsHighlight = false` by default.

**Why this priority**: Visual node pinpointing bridges Composer's component tree and the rendered `.NET` surface, making debugging and protocol learning substantially faster across both renderers.

**Independent Test**: Run unit/bUnit/headless tests for both `A2UiComposerHost` controls and Tier 3 WASM E2E checks sending `HIGHLIGHT_COMPONENT` envelopes covering valid targets (with and without `label`), moving highlights, clearing highlights, surface deletion/replacement, and unknown targets, verifying zero layout shift and zero CSP violations in Blazor.

**Acceptance Scenarios**:

1. **Given** a UI Composer host registered via `AddA2UiComposerBlazor` or `AddA2UiComposerAvalonia` (defaulting `SupportsHighlight` to `true`, with caller opt-out to `false`) versus a bare headless session using the default `A2UiComposerOptions.SupportsHighlight = false`, **When** `RENDERER_READY` is emitted, **Then** the UI host advertises `supportsHighlight: true` by default while a headless session or a UI host that explicitly sets `SupportsHighlight = false` does not advertise `supportsHighlight: true`.
2. **Given** an active rendered surface in either `A2Ui.Composer.Blazor` or `A2Ui.Composer.Avalonia` `A2UiComposerHost`, **When** Composer sends `HIGHLIGHT_COMPONENT` targeting a valid `(surfaceId, componentId)` (with or without an optional `label`), **Then** the matching rendered component displays a visible highlight indicator (and safely escaped plain-text label when supplied) with zero layout shift and zero Blazor CSP violations (zero `MarkupString`, zero inline `style="..."`, zero inline `<script>`).
3. **Given** a component that is currently highlighted, **When** Composer sends `HIGHLIGHT_COMPONENT` for a different `(surfaceId, componentId)`, sends a clear payload (`null`, empty object, or missing `surfaceId`/`componentId`), or deletes/replaces the highlighted surface, **Then** the previous highlight is removed cleanly and only the new target (or no target) remains highlighted.
4. **Given** an active surface and an optional existing highlight, **When** Composer sends `HIGHLIGHT_COMPONENT` targeting an unknown `surfaceId` or `componentId`, **Then** any stale highlight is cleared and the host degrades silently with zero runtime or console errors.

---

### User Story 3 - Runtime Theme Preset Switching (`?preset=fluent2|composer`) and Custom Composer Theme-Swapping Documentation (Priority: P3)

An evaluator or developer opening either WASM Composer host can preview both the Fluent 2 default theme and the A2UI Composer parity overlay on demand using a `?preset=fluent2|composer` query parameter, orthogonal to Composer's `SET_THEME` (`light`/`dark`) toggle. Clear documentation shows how to select presets and how to swap in a consumer's own custom Blazor CSS or Avalonia `ResourceDictionary` when previewing inside A2UI Composer.

**Why this priority**: Developers need to verify both the default `.NET` Fluent 2 experience and Composer visual parity effortlessly, and need a documented path to preview their own brand theme without altering library code.

**Independent Test**: Load both WASM Composer hosts with no `?preset`, `?preset=fluent2`, `?preset=composer`, mixed-case values, and an unrecognized value combined with `SET_THEME` (`light` and `dark`); verify the active styling layer (`@layer a2ui.base` vs. `@layer a2ui.composer` in Blazor; `A2UiDefaultStyles` vs. `A2UiComposerStyles` in Avalonia), strict CSP compliance, and accuracy of theme-swapping docs.

**Acceptance Scenarios**:

1. **Given** either WASM Composer host loaded with no `?preset` parameter or `?preset=fluent2` (case-insensitive), **When** `SET_THEME` switches between `light` and `dark`, **Then** Fluent 2 default tokens are active in both brightness modes; **When** loaded with `?preset=composer` (case-insensitive), **Then** the Composer parity overlay (`@layer a2ui.composer` in Blazor; `A2UiComposerStyles` in Avalonia) is active in both brightness modes, orthogonal to `SET_THEME` and with zero CSP violations.
2. **Given** either WASM Composer host loaded with an unrecognized or malformed `?preset` value (optionally combined with `?origin=...`), **When** the host initializes, **Then** it safely falls back to `fluent2` with zero errors and preserves `?origin=...` bridge origin resolution.
3. **Given** a developer reading `docs/theming.md` and the local Composer DX guide (`docs/composer-dx.md`), **When** they follow instructions for `?preset=fluent2|composer` or swapping in a custom Blazor CSS stylesheet or Avalonia `ResourceDictionary` inside Composer previews, **Then** every referenced option, query parameter, stylesheet layer, and file path matches the repository accurately.

---

### User Story 4 - Locked Node.js LTS Governance for Composer Tooling and Local Composer DX Guide (Priority: P4)

A contributor running optional local Composer verification scripts gets automatic local `nvm` version switching via root `.nvmrc` pinned to the Node.js major version in `tests/composer-pin.json` (`24`), aligned across `tests/composer-pin.json` and `.github/workflows/composer-nightly.yml` (via `node-version-file: .nvmrc`)—without introducing a `package.json` in Milestone 3 (`"engines"` locking applies only if a repo-managed `package.json` is added later)—while core `.NET` builds, token generation, and Tier 0/1 verification remain 100% Node-free. A concise local Composer DX guide explains `.nvmrc` usage, Chrome 142+ Local Network Access behavior, theme preset/custom theme swapping, and local `a2ui-project/composer` testing.

**Why this priority**: Preventing Node.js version drift between local developer machines and CI eliminates flaky Composer verification failures while keeping the `.NET` core toolchain lightweight and self-contained.

**Independent Test**: Run the automated Node.js LTS parity test against `.nvmrc`, `tests/composer-pin.json`, `.github/workflows/composer-nightly.yml`, and any repo-managed `package.json`; confirm core `.NET` format, build, token check, and Tier 0/1 test execution without Node.js dependency; review `docs/composer-dx.md` and its link from `README.md`.

**Acceptance Scenarios**:

1. **Given** root `.nvmrc` pinned to the Node.js major version in `tests/composer-pin.json` (`24`) for local `nvm` auto-switching, `tests/composer-pin.json` (`"nodeVersion": "24"`), and `.github/workflows/composer-nightly.yml` consuming `node-version-file: .nvmrc` (with no `package.json` added in Milestone 3; `"engines"` checked only if a repo-managed `package.json` is added later), **When** the automated parity test runs, **Then** it passes when all sources agree and fails if any source drifts to a mismatched Node.js major version.
2. **Given** an environment running only the `.NET` SDK (without Node.js installed or on `PATH`), **When** `A2Ui.slnx` format verification, Release build, token drift check (`dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check`), and Tier 0/1 tests (`tools/verify.ps1` / `tools/verify.sh`) run, **Then** all checks succeed with zero Node.js dependency.
3. **Given** a developer setting up local Composer testing, **When** they read `docs/composer-dx.md` (linked from `README.md`), **Then** it concisely documents `.nvmrc` usage, Chrome 142+ Local Network Access prompts/behavior, `?preset=fluent2|composer` and custom theme swapping inside Composer, and running `tools/verify-real-composer.mjs` against pinned `a2ui-project/composer`.

---

### User Story 5 - Preview Composer Package Release Preparation (`0.2.0-preview.1`) Without Lock-Step Train Coupling (Priority: P5)

A maintainer preparing the Milestone 3 preview release sees all three preview Composer packages (`Blazejewicz.A2Ui.Composer`, `Blazejewicz.A2Ui.Composer.Blazor`, `Blazejewicz.A2Ui.Composer.Avalonia`) bumped from `0.1.0-preview.1` to `0.2.0-preview.1` outside `lock-step:a2ui`, while all five `lock-step:a2ui` packages remain unchanged at `0.5.0`. `CHANGELOG.md` and active repository documentation (`AGENTS.md`, `README.md`) accurately reflect `0.2.0-preview.1`, and all architecture, security, AOT, and WASM transfer-budget invariants stay green.

**Why this priority**: Preserving clean package-train separation ensures preview Composer iterations never force unnecessary bumps on the core `lock-step:a2ui` SDK train.

**Independent Test**: Inspect all three preview Composer `.csproj` files, `Directory.Build.props`, `CHANGELOG.md`, `AGENTS.md`, and `README.md`; run `ArchitectureInvariantTests`, `tools/verify.ps1 -Wasm` (verifying compressed transfer budgets and trimming), and Layer 4 `tools/verify-real-composer.mjs`.

**Acceptance Scenarios**:

1. **Given** `src/A2Ui.Composer/A2Ui.Composer.csproj`, `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`, and `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj` updated to `<VersionPrefix>0.2.0</VersionPrefix>` and `<VersionSuffix>preview.1</VersionSuffix>` without `<LockStepTrain>`, **When** package metadata and `Directory.Build.props` are checked, **Then** all 3 preview Composer packages are `0.2.0-preview.1` outside `lock-step:a2ui` and all 5 `lock-step:a2ui` packages remain at `0.5.0`.
2. **Given** the complete Milestone 3 implementation, **When** `ArchitectureInvariantTests`, `tools/verify.ps1 -Wasm` (and Tier 2 Blazor E2E if shared UI paths change), and Layer 4 `tools/verify-real-composer.mjs` run, **Then** zero warnings, zero AOT/trimming issues, zero Blazor CSP violations, zero `#if BROWSER` divergence in shared rendering, zero `Avalonia.Themes.*` references on shipped Avalonia libraries, zero upstream reference edits, and zero npm `a2ui-bridge` bundling occur, and both WASM hosts stay within existing compressed first-load budgets (`< 2,240,049` bytes Blazor; `< 5,423,711` bytes Avalonia).
3. **Given** `CHANGELOG.md`, `AGENTS.md`, and `README.md`, **When** a developer reads the active release notes and package table, **Then** the preview Composer packages are accurately documented at `0.2.0-preview.1` with a summary of Milestone 3 DX improvements.

---

### Edge Cases

- **Media component usages under `MediaUrlPolicy`, strict CSP, and offline execution**: Usage examples and demos for `AudioPlayer`, `Image`, and `Video` must use scheme-allowed, deterministic, CSP-safe media references (compliant with `img-src 'self' https: data:; media-src 'self' https: data:`) that do not cause offline test failures, broken network errors, or CSP violations.
- **Highlight lifecycle across complex and multi-surface layouts**: Highlighting a component inside nested `Card`, `Tabs`, or `Modal` containers, or across multiple active surfaces (`surfaceId` + `componentId` disambiguation), must target only the matching component instance and clear cleanly when the surface is deleted, replaced by a non-streaming `RENDER_A2UI` batch, or re-rendered without that component.
- **Long or special-character highlight labels**: A `HIGHLIGHT_COMPONENT` `label` containing HTML metacharacters or long text must be rendered strictly as escaped plain text (never `MarkupString` or raw HTML) and contained/truncated without breaking layout or triggering CSP violations.
- **`?preset` query parameter parsing and coexistence with `?origin`**: Missing, uppercase/mixed-case (`?preset=Composer`, `?preset=FLUENT2`), duplicate, empty, or unknown (`?preset=unknown`) query parameters must resolve predictably (defaulting to `fluent2` for missing/unknown values) without interfering with `?origin=...` query-parameter parsing used by `a2ui-composer-bridge.js`.
- **Dynamic `SET_THEME` changes under either preset**: Toggling `SET_THEME` between `light` and `dark` while `?preset=fluent2` or `?preset=composer` is active must preserve the chosen preset and keep all CSS custom properties or Avalonia `ThemeDictionaries` synchronized with zero CSP violations.
- **Trimmed WASM size budgets and AOT safety**: Adding 18 component usages, curated multi-component demos, and highlight support must remain fully AOT/trim-safe (`PublishTrimmed=true`, `TrimMode=full`) on `net10.0-browser` and stay under the existing compressed first-load transfer budgets (`< 2,240,049` bytes for Blazor WASM; `< 5,423,711` bytes for Avalonia WASM).
- **Real Composer verification compatibility**: `tools/verify-real-composer.mjs` expects demo titles `"Interactive Button"` and `"Profile Form"` and interacts with Composer's Demos, Gallery, and theme toggle UI; keeping those titles intact preserves backward compatibility while expanding coverage.
- **Scope exclusions**: Replacing our custom origin-locked `a2ui-composer-bridge.js` with upstream npm `a2ui-bridge`, graduating `Blazejewicz.A2Ui.Composer*` into `lock-step:a2ui`, and adding GitHub Pages static deployment (Milestone 4) are explicitly out of scope.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `Blazejewicz.A2Ui.Composer` MUST provide a shared, reusable `BasicCatalogComposerData` helper eliminating duplicated catalog/demo/usage setup between `samples/A2Ui.Blazor.Composer.Host` and `samples/A2Ui.Avalonia.Composer.Host`, including an additive merge API for consumers to combine custom `@catalogId` schemas, demos, and component usages with Basic Catalog defaults without mutating shared defaults.
- **FR-002**: `BasicCatalogComposerData` MUST populate `ComponentUsages` for all 18 Basic Catalog `v1` components (`AudioPlayer`, `Button`, `Card`, `CheckBox`, `ChoicePicker`, `Column`, `DateTimeInput`, `Divider`, `Icon`, `Image`, `List`, `Modal`, `Row`, `Slider`, `Tabs`, `Text`, `TextField`, `Video`) with valid `v1.0` component definitions compliant with `MediaUrlPolicy` and strict CSP (`img-src 'self' https: data:; media-src 'self' https: data:`).
- **FR-003**: `BasicCatalogComposerData` MUST populate curated multi-component `Demos` retaining `"Interactive Button"` and `"Profile Form"` (preserving `tools/verify-real-composer.mjs` compatibility) while adding demos covering two-way bindings, validation checks, modals, tabs, lists, and media.
- **FR-004**: Both `A2Ui.Composer.Blazor` and `A2Ui.Composer.Avalonia` `A2UiComposerHost` controls MUST wire `HIGHLIGHT_COMPONENT` end-to-end (highlighting the targeted `(surfaceId, componentId)` with an optional escaped plain-text `label`, zero layout shift, strict CSP in Blazor, moving highlights on new targets, clearing on clear payloads / surface deletion / replacement / unknown targets), and `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` MUST default `SupportsHighlight` to `true` (overridable to `false` by callers) so UI hosts advertise `supportsHighlight: true` on `RENDERER_READY` automatically while bare `A2UiComposerOptions` keeps `SupportsHighlight = false` by default.
- **FR-005**: Both `samples/A2Ui.Blazor.Composer.Host` and `samples/A2Ui.Avalonia.Composer.Host` MUST support the URL query parameter `?preset=fluent2|composer` (case-insensitive; missing or unrecognized values default to `fluent2`), orthogonal to Composer's `SET_THEME` (`light`/`dark`), preserving `?origin=...` bridge origin resolution and strict CSP (`style-src 'self'` without `'unsafe-inline'` or inline `<script>`).
- **FR-006**: `docs/theming.md` and `docs/composer-dx.md` MUST document `?preset=fluent2|composer` usage and provide clear, accurate instructions for swapping in a consumer-specific Blazor CSS stylesheet or Avalonia `ResourceDictionary` when previewing inside A2UI Composer.
- **FR-007**: The repository MUST add a root `.nvmrc` pinned to the Node.js major version in `tests/composer-pin.json` (`24`) for local `nvm` auto-switching DX, update `.github/workflows/composer-nightly.yml` (and any new Node-using workflow) to use `node-version-file: .nvmrc`, NOT add a `package.json` in Milestone 3 (locking `"engines"` only if a repo-managed `package.json` is added in the future), and add an automated parity test verifying `.nvmrc`, `tests/composer-pin.json`, Node-using workflows (and any future repo-managed `package.json` `"engines"`) agree on the pinned Node.js major version.
- **FR-008**: Core `.NET` builds (`A2Ui.slnx`), token generation (`tools/A2Ui.TokenGen`), and Tier 0/1 verification (`tools/verify.ps1` / `tools/verify.sh`) MUST remain 100% pure `.NET` with zero Node.js dependency.
- **FR-009**: The repository MUST add a concise local Composer DX guide (`docs/composer-dx.md`, linked from `README.md`) covering `.nvmrc` usage, Chrome 142+ Local Network Access prompts/behavior, `?preset=fluent2|composer`, custom theme swapping in Composer, and local `a2ui-project/composer` testing with `tools/verify-real-composer.mjs`.
- **FR-010**: The 3 preview Composer packages (`src/A2Ui.Composer/A2Ui.Composer.csproj`, `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`, `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`) MUST be bumped from `0.1.0-preview.1` to `0.2.0-preview.1` (omitting `<LockStepTrain>`), leaving the 5 `lock-step:a2ui` packages at `0.5.0` in `Directory.Build.props`, and `CHANGELOG.md`, `AGENTS.md`, and `README.md` MUST be updated to reflect `0.2.0-preview.1`.
- **FR-011**: Milestone 3 MUST preserve all repository invariants (AOT compatibility, `<SupportedPlatform Include="browser" />`, `net10.0` / `net10.0-browser` TFMs, custom origin-locked `a2ui-composer-bridge.js` with no npm `a2ui-bridge` bundling, zero `Avalonia.Themes.*` references on shipped Avalonia libraries, zero Blazor CSP violations, zero `#if BROWSER` divergence in shared rendering, zero edits to read-only upstream files, no GitHub Pages deployment workflow) and pass `tools/verify.ps1 -Wasm` (staying within `< 2,240,049` bytes Blazor WASM and `< 5,423,711` bytes Avalonia WASM compressed first-load budgets; plus Tier 2 Blazor E2E if shared UI paths change) and Layer 4 `tools/verify-real-composer.mjs` against pinned `a2ui-project/composer`.

### Key Entities

- **Basic Catalog Composer Data Set**: The shared collection of 18 Basic Catalog `v1` component usage snippets, curated multi-component demo cards, and additive custom `@catalogId` merge behavior reused by both preview hosts and external consumers.
- **Component Highlight Target**: An active or cleared inspection focus identified by `(surfaceId, componentId)` with an optional plain-text label, synchronized between Composer and the rendered host control without affecting layout.
- **Host Theme Preset**: The orthogonal visual styling preset (`fluent2` default or `composer` parity overlay) selected via `?preset=` query parameter, independent of the runtime brightness variant (`light` or `dark`) controlled by `SET_THEME`.
- **Node.js LTS Tooling Pin**: The single-source Node.js major version pinned in `tests/composer-pin.json` (`24`) used for local `nvm` auto-switching via root `.nvmrc` and shared across `tests/composer-pin.json` and Node-using CI workflows (plus `"engines"` if a repo-managed `package.json` is added in the future).
- **Preview Composer Package Train**: The 3 independent preview Composer packages advancing to `0.2.0-preview.1` without joining the 5-package `lock-step:a2ui` train (`0.5.0`).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of the 18 Basic Catalog `v1` components have ready-to-inspect usage examples and all curated multi-component demos (including `"Interactive Button"`, `"Profile Form"`, two-way bindings, validation checks, modals, tabs, lists, and media) render with 0 errors across both web and desktop-in-browser preview hosts, using one shared data helper that supports non-mutating additive custom-catalog merging.
- **SC-002**: 100% of component highlight scenarios (advertise capability when enabled, omit when disabled, highlight valid targets with and without escaped plain-text labels, move highlights, clear on explicit clear/deletion/replacement, ignore unknown targets silently) pass identically across both web and desktop-in-browser preview hosts with 0 layout shifts and 0 Content Security Policy violations.
- **SC-003**: Both web and desktop-in-browser preview hosts switch cleanly between the default Fluent 2 preset and the Composer parity preset in both light and dark modes (defaulting safely to Fluent 2 when the preset selector is absent or unrecognized, without disrupting embedding-origin handling), with 0 Content Security Policy violations and complete, verified custom theme-swapping documentation.
- **SC-004**: 100% of repository JavaScript tooling pin sources (root runtime version file for local version-manager auto-switching, Composer pin manifest, CI workflows invoking the JavaScript runtime, and any repository-managed package manifest added in the future) agree on the single pinned JavaScript runtime major version under an automated drift check, while 100% of core library builds, token checks, and browser-free tests succeed with 0 JavaScript runtime dependency; developers have a single concise local setup guide covering version pinning, browser local-network access prompts, theme swapping, and local Composer verification.
- **SC-005**: All 3 preview Composer packages report version `0.2.0-preview.1` outside the lock-step train with updated release notes and documentation, while all 5 lock-step packages remain unchanged at `0.5.0` with 0 package-train boundary violations.
- **SC-006**: 100% of formatting, build, trimming, architecture-invariant, browser preview E2E, and real Composer integration checks pass with 0 warnings, 0 Content Security Policy violations, 0 upstream reference edits, and both trimmed browser hosts remaining within existing compressed first-load transfer budgets (`< 2,240,049` bytes web host; `< 5,423,711` bytes desktop-in-browser host).

## Assumptions

- **Default `?preset` value (confirmed)**: Missing or unrecognized `?preset` values default to `fluent2` (aligned with `0.5.0`'s Fluent 2 default theme), while `?preset=composer` is required to opt into the Composer parity overlay.
- **No `package.json` in Milestone 3 (confirmed, YAGNI)**: Root `.nvmrc` (`24`) handles local `nvm` auto-switching DX, and together with `.github/workflows/composer-nightly.yml` (`node-version-file: .nvmrc`) and the automated parity test satisfies Node.js LTS pinning without introducing a `package.json`. `"engines"` locking (`node` and `npm`) applies only if a repo-managed `package.json` is added in a future change.
- **`SupportsHighlight` default (confirmed)**: Bare `A2UiComposerOptions.SupportsHighlight` remains `false` by default for headless sessions, while `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` default `SupportsHighlight` to `true` (overridable to `false` by callers) so UI hosts get highlighting out of the box without false claims on non-UI sessions.
- **Scope boundaries**: Replacing our custom origin-locked `a2ui-composer-bridge.js` with upstream npm `a2ui-bridge`, graduating `Blazejewicz.A2Ui.Composer*` into `lock-step:a2ui`, and adding GitHub Pages static deployment (Milestone 4) are out of scope.
- **Browser/runtime assumption — Blazor strict-CSP highlight rendering and `?preset=` loading**: Applying component highlight visuals (outline/ring plus optional escaped plain-text label) and toggling `a2ui-composer.css` based on `?preset=` works under `style-src 'self'` without `'unsafe-inline'`, `MarkupString`, or inline `<script>`. *Verification*: `tests/A2Ui.Composer.Tests/` (bUnit), `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`, and `tests/A2Ui.Wasm.E2E.Tests/` (`BlazorWasmComposerHostE2eTests` CSP violation listener).
- **Browser/runtime assumption — Avalonia WASM highlight visual and trimmed size budget**: Rendering highlight visuals (border/adorner/overlay) and bundling all 18 component usages plus curated demos stays trim-safe under `PublishTrimmed=true` / `TrimMode=full` on `net10.0-browser` and within existing compressed first-load transfer budgets (`< 2,240,049` bytes Blazor; `< 5,423,711` bytes Avalonia). *Verification*: `tools/verify.ps1 -Wasm` (`dotnet publish` + `tests/A2Ui.Wasm.E2E.Tests/`).
- **Platform/integration assumption — Upstream `a2ui-project/composer` protocol compatibility**: Pinned `a2ui-project/composer` (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`) consumes all 18 `COMPONENT_USAGES` entries, the expanded `DEMOS` list, and `supportsHighlight: true` / `HIGHLIGHT_COMPONENT` envelopes as defined in `ComposerMessageTypes`, `ComposerBridgeMessage`, and `ComposerBridgeSession`. *Verification*: Layer 4 `node tools/verify-real-composer.mjs` run against pinned `a2ui-project/composer` (locally and via `.github/workflows/composer-nightly.yml`).
- **Platform assumption — Pure `.NET` core build independence from Node.js**: Adding `.nvmrc` and the Node.js LTS parity test introduces zero Node.js runtime requirement into `A2Ui.slnx`, `tools/A2Ui.TokenGen`, or `tools/verify.ps1` / `tools/verify.sh` Tier 0/1 execution. *Verification*: `tools/verify.ps1` / `tools/verify.sh` and `.github/workflows/ci.yml` (`tier0-tier1`, `tier0-windows-core`).
- **Runtime lifecycle assumption — Node.js 24 LTS status**: It is assumed that Node.js `24` (pinned in `tests/composer-pin.json`) remains on an active or Maintenance LTS release line (verified Maintenance LTS through 2028-04-30) compatible with pinned `a2ui-project/composer` (`00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`). *Verification*: confirmed against the official Node.js release schedule during `/speckit-plan` / implementation and verified in runtime execution by Layer 4 `.github/workflows/composer-nightly.yml` (`node-version-file: .nvmrc`).
- **Browser behavior assumption — Chrome 142+ Local Network Access prompts**: It is assumed that Chrome 142+ enforces Local Network Access permission prompts when a public HTTPS origin (`https://a2ui-project.github.io/composer/`) embeds or connects to a local loopback renderer host (`http://localhost` / `http://127.0.0.1`), which is documented in `docs/composer-dx.md`. *Verification*: verified against official Chromium Local Network Access documentation and a manual Chromium browser check against local Composer hosts before finalizing `docs/composer-dx.md`.
