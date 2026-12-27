# Feature Specification: Avalonia 12.2 Upgrade, Fluent2 Compatibility, and Gallery Theme Toggles

**Feature Branch**: `feat/milestone-002`

**Created**: 2026-12-27

**Status**: Draft

**Protocol Versions**: v0.9 / v0.9.1 / v1.0

**Affected Scope**: Avalonia / Blazor / Composer / Samples / Release Packaging

**Upstream References**: `catalogs/basic/v1/catalog.json`, `specification/v1_0/` (read-only; Basic Catalog v1 components and host-owned styling semantics remain unchanged)

**Input**: User description: "/speckit-specify using docs/ideas/post-0.4-roadmap-vision.md document start Milestone 2 implemenation. Keep our way of working (up to 3 subagents working on the tasks), use reviews, skills and tools available. The branch: feat/milestone-002"

Seed input from `docs/ideas/post-0.4-roadmap-vision.md` (Milestone 2): "Upgrade Avalonia packages in `Directory.Packages.props` from `12.1.5` to `12.2.x` while keeping `net10.0` / `net10.0-browser` TFMs exclusively; verify `Blazejewicz.A2Ui.Avalonia` renders all 18 Basic Catalog controls cleanly under both `<FluentTheme/>` and `<Fluent2Theme/>` (with fallback brushes for upstream `12.2.x` gaps without forcing `Avalonia.Themes.Fluent2` onto library consumers); adopt `<Fluent2Theme/>` in Avalonia sample hosts where clean; add runtime Light/Dark toggles to `A2Ui.Avalonia.Gallery` and `A2Ui.Blazor.Gallery`; and prepare the `0.5.0` release."

## Clarifications

### Session 2026-12-27

- Q: If an upstream Avalonia `12.2.x` control-template defect (such as `TabItem` `#22939` or `TextBox` `#23200`) causes broken rendering in one of the three Avalonia sample hosts under `<Fluent2Theme/>`, how should that sample handle it? → A: Fall back only the affected sample host to `<FluentTheme/>` with a documented upstream issue link; keep unaffected samples on `<Fluent2Theme/>` (no local copies of upstream control templates).
- Q: What initial brightness mode and toggle choices should both `A2Ui.Avalonia.Gallery` and `A2Ui.Blazor.Gallery` expose at startup? → A: Both Galleries expose a binary Light/Dark toggle and start in Light mode by default.
- Q: When an evaluator switches between Light and Dark mode in `A2Ui.Blazor.Gallery` and navigates across render-mode routes (`/server`, `/wasm`, `/auto`), should the chosen brightness mode stay in-memory per page session or persist across navigation? → A: Keep Light/Dark state in-memory per page session (resets to `Light` on route change or reload; no browser-storage or URL query-parameter persistence).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Avalonia `12.2.x` Upgrade on `.NET 10` Targets Without Theme Lock-In (Priority: P1)

A `.NET 10` application developer using `Blazejewicz.A2Ui.Avalonia` or `Blazejewicz.A2Ui.Composer.Avalonia` upgrades their host application to Avalonia `12.2.x` without being forced onto `.NET 11` runtimes or any specific Avalonia theme package. All repository Avalonia packages move in lock-step from `12.1.5` to `12.2.x` (targeting `12.2.2` or the latest verified `12.2.x` patch), while `Avalonia.Themes.Fluent2` (`12.2.x`) is added exclusively for test projects and sample hosts—never as a dependency of the shipped library packages.

**Why this priority**: The Avalonia `12.2.x` dependency upgrade is the foundational requirement of Milestone 2. Keeping `.NET 10` targets and zero library theme-package dependencies ensures consumers can adopt `12.2.x` safely with full AOT and browser WebAssembly compatibility.

**Independent Test**: Restore, format-verify, build, publish the trimmed Avalonia WebAssembly host, and run all automated test tiers (Tier 0/1/2/3) with Avalonia `12.2.x` packages while confirming `net10.0` / `net10.0-browser` target frameworks remain unchanged and neither library package references any `Avalonia.Themes.*` package.

**Acceptance Scenarios**:

1. **Given** `Directory.Packages.props` updated from `12.1.5` to the chosen `12.2.x` version for `Avalonia`, `Avalonia.Browser`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, and `Avalonia.Headless.XUnit` (plus `Avalonia.Themes.Fluent2` at the same `12.2.x` version), **When** the full main solution (`A2Ui.slnx`) and WebAssembly solution (`A2Ui.Wasm.slnx`) are built, formatted, and tested, **Then** every project compiles with zero warnings under `TreatWarningsAsErrors=true` and passes all Tier 0/1/2/3 test suites.
2. **Given** the shipped Avalonia library projects (`src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` and `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`), **When** their package dependencies and metadata are inspected, **Then** neither declares any `Avalonia.Themes.*` package reference, both preserve `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />`, and neither introduces `#if BROWSER` divergence in shared rendering or an `AgUi.Protocol` dependency.
3. **Given** all projects in `A2Ui.slnx` and `A2Ui.Wasm.slnx`, **When** target frameworks and published WebAssembly output are inspected, **Then** all projects remain on `net10.0` (and `net10.0-browser` for `A2Ui.Avalonia.Composer.Host`) with zero `net11.0` target frameworks or `.NET 11`-only runtime APIs, and the trimmed Avalonia WebAssembly host (`PublishTrimmed=true`, `TrimMode=full`) publishes cleanly with zero trimming or IL warnings.

---

### User Story 2 - Dual-Theme Compatibility Across `<FluentTheme/>`, `<Fluent2Theme/>`, and Custom Themes (Priority: P2)

An Avalonia developer adopting `Blazejewicz.A2Ui.Avalonia` renders all 18 Basic Catalog `v1` controls cleanly whether their host application uses classic `<FluentTheme/>`, Windows 11-era `<Fluent2Theme/>`, or a completely custom theme (including opting out of default A2UI styles via `UseDefaultStyles = false`). Both `Light` and `Dark` theme variants work without missing-brush crashes, unreadable controls, or broken state styling.

**Why this priority**: Avalonia `12.2.x`'s `Avalonia.Themes.Fluent2` is a first-pass port with known upstream brush and template gaps (`#22567`, `#22939`, `#23200`). Verifying dual-theme compatibility across both official themes and supplying targeted, consumer-overridable fallback brushes protects adopters from runtime crashes or visual regressions.

**Independent Test**: Run automated headless Avalonia tests covering all 18 Basic Catalog `v1` controls—explicitly exercising `Tabs`/`TabItem`, `TextField`/`TextBox`, `Card` (including nested cards 2+ levels deep), `Divider`, `Modal`, and `Button` variants (`default`, `primary`, `borderless`, plus local renderer styling extension `danger`)—under both `<FluentTheme/>` and `<Fluent2Theme/>` in both `Light` and `Dark` theme variants, plus custom/omitted-theme override checks.

**Acceptance Scenarios**:

1. **Given** an Avalonia test host configured with `<FluentTheme/>` in either `Light` or `Dark` mode, **When** all 18 Basic Catalog `v1` controls are rendered and interacted with, **Then** zero missing-resource errors occur and every control renders cleanly with intact layout, typography, colors, and interactive states.
2. **Given** an Avalonia test host configured with `<Fluent2Theme/>` in either `Light` or `Dark` mode, **When** all 18 Basic Catalog `v1` controls—explicitly including `Tabs`/`TabItem`, `TextField`/`TextBox`, `Card` (including nested cards), `Divider`, `Modal`, and `Button` variants (`default`, `primary`, `borderless`, plus local extension `danger`)—are rendered and interacted with, **Then** zero missing-resource errors or broken control visuals occur.
3. **Given** any verified upstream `12.2.x` WinUI 3 brush gap (such as missing resources tracked under `#22567`) that affects an A2UI control under `<Fluent2Theme/>`, **When** a targeted fallback brush override is added to `A2UiDefaultStyles.axaml`, **Then** consumer resource overrides continue to win over the fallback, `<FluentTheme/>` and `UseDefaultStyles = false` remain unaffected, and the Milestone 1 DTCG token drift verification tests remain green with zero ungenerated token drift.
4. **Given** a host application that overrides semantic `A2Ui*` resources or disables default styles (`A2UiAvaloniaOptions.UseDefaultStyles = false`) under either `<FluentTheme/>` or `<Fluent2Theme/>`, **When** surfaces render in `Light` or `Dark` mode, **Then** consumer overrides take precedence cleanly and all control semantics, data bindings, and validation rules remain functional.

---

### User Story 3 - Sample `<Fluent2Theme/>` Adoption and Runtime Light/Dark Gallery Toggles (Priority: P3)

An evaluator exploring the repository's sample applications sees modern `<Fluent2Theme/>` styling in Avalonia sample hosts where upstream `12.2.x` stability permits, and can switch between Light and Dark mode with a single click at runtime in both `A2Ui.Avalonia.Gallery` and `A2Ui.Blazor.Gallery` to inspect all 79 golden specification examples in both modes.

**Why this priority**: Evaluators judge the platform through the Galleries and sample hosts. Eliminating hardcoded dark-only or light-only gallery chrome lets contributors and adopters visually validate light/dark parity across all 79 examples effortlessly while gating `<Fluent2Theme/>` adoption on real verification prevents shipping broken upstream templates.

**Independent Test**: Verify each of the three Avalonia sample hosts (`A2Ui.Avalonia.Gallery`, `A2Ui.Avalonia.Shell`, `A2Ui.Avalonia.Composer.Host`) on `<Fluent2Theme/>` (confirming clean rendering or a documented per-sample fallback to `<FluentTheme/>` referencing the blocking upstream issue). Exercise the runtime Light/Dark toggle across both Galleries (including `/server`, `/wasm`, and `/auto` routes on Blazor under strict CSP and AxeCore accessibility audits).

**Acceptance Scenarios**:

1. **Given** `samples/A2Ui.Avalonia.Gallery`, `samples/A2Ui.Avalonia.Shell`, and `samples/A2Ui.Avalonia.Composer.Host` evaluated on `<Fluent2Theme/>`, **When** each host is verified visually and via automated/E2E checks (including trimmed WASM execution for `A2Ui.Avalonia.Composer.Host`), **Then** each sample either ships cleanly on `<Fluent2Theme/>` or falls back individually to `<FluentTheme/>` with a documented upstream issue link (for example `#22939` or `#23200`) explaining the blocking defect—never reverting clean samples or shipping broken Basic Catalog controls.
2. **Given** `samples/A2Ui.Avalonia.Gallery` running in its default initial `Light` mode (replacing the hardcoded `RequestedThemeVariant="Dark"` in `App.axaml`), **When** the evaluator activates the binary runtime Light/Dark theme toggle, **Then** both the gallery shell chrome and the rendered `A2UiSurface` switch cleanly between `Light` and `Dark` variants with legible contrast across all 79 golden examples.
3. **Given** `samples/A2Ui.Blazor.Gallery` loaded on `/server`, `/wasm`, or `/auto` in its default initial `Light` mode, **When** the evaluator activates the binary runtime Light/Dark theme toggle, **Then** the gallery applies explicit `data-a2ui-theme="light|dark"` hooks in-memory for the active page session (resetting to `Light` on route navigation or reload) updating both gallery chrome and rendered `A2UiSurface` across all 79 golden examples under strict CSP (`style-src 'self'` without `'unsafe-inline'`, zero `MarkupString`, zero inline styles or scripts) with zero automated WCAG 2.2 AA accessibility violations.

---

### User Story 4 - `0.5.0` Lock-Step Release Preparation (Priority: P4)

A maintainer preparing to tag the `0.5.0` release sees all five `lock-step:a2ui` packages (`AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`) unified at `<VersionPrefix>0.5.0</VersionPrefix>` in `Directory.Build.props`, while the three preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) remain outside `lock-step:a2ui` at `0.1.0-preview.1`. `CHANGELOG.md` contains a finalized `0.5.0` section combining Milestones 1 and 2, and repository docs referencing Avalonia `12.1.5` reflect the upgraded `12.2.x` baseline.

**Why this priority**: Milestone 2 completes the `0.5.0` target train defined in `docs/ideas/post-0.4-roadmap-vision.md`. Accurate versioning, package-train isolation, and release notes ensure a predictable, auditable pre-`1.0` minor release.

**Independent Test**: Inspect `Directory.Build.props`, preview Composer `.csproj` files, `CHANGELOG.md`, and repository documentation; run `ArchitectureInvariantTests` and the full verification gate confirming lock-step version alignment and zero train-boundary violations.

**Acceptance Scenarios**:

1. **Given** `Directory.Build.props` updated to `<VersionPrefix>0.5.0</VersionPrefix>`, **When** package metadata and `ArchitectureInvariantTests` are checked, **Then** all five `lock-step:a2ui` packages share version prefix `0.5.0` with `<LockStepTrain>a2ui</LockStepTrain>` while the three preview Composer packages omit `<LockStepTrain>` and retain `<VersionPrefix>0.1.0</VersionPrefix>` (`0.1.0-preview.1`).
2. **Given** `CHANGELOG.md`, **When** a consumer reads the `0.5.0` release entry, **Then** it consolidates both Milestone 1 (Fluent 2 DTCG token pivot and breaking `0.4.0` → `0.5.0` taxonomy migration) and Milestone 2 (Avalonia `12.2.x` upgrade, dual-theme compatibility, per-sample `<Fluent2Theme/>` adoption/fallback outcomes, and Gallery Light/Dark toggles).
3. **Given** repository documentation (`AGENTS.md`, `README.md`, or other active docs) referencing Avalonia `12.1.5`, **When** updated for Milestone 2, **Then** active baseline references match the chosen `12.2.x` patch version while historical notes clearly preserve context.

---

### Edge Cases

- **Upstream Avalonia `12.2.x` brush gaps and template bugs**: Missing WinUI 3 brushes (`#22567`) or control template glitches (`TabItem` `#22939`, `TextBox` clear/reveal buttons `#23200`) may appear only in `Light` or only in `Dark` variant, or only on interactive states (hover, focus, selected). Fallback overrides must only be introduced when reproduced and verified under both variants.
- **Per-sample `<Fluent2Theme/>` fallback isolation**: If one sample host (for example `A2Ui.Avalonia.Gallery` or `A2Ui.Avalonia.Composer.Host`) encounters a blocking upstream `12.2.x` template defect under `<Fluent2Theme/>`, only that sample falls back to `<FluentTheme/>` with a documented upstream issue link; unaffected samples remain on `<Fluent2Theme/>` and the `12.2.x` package upgrade is not reverted.
- **Headless test suite theme isolation**: `tests/A2Ui.Avalonia.Tests/TestApp.cs` uses `[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]`. Tests validating `<FluentTheme/>` versus `<Fluent2Theme/>` must remain deterministic and must not leak theme styles or `RequestedThemeVariant` state across test classes or runs.
- **Gallery chrome vs. surface contrast mismatch during runtime toggling**: `A2Ui.Avalonia.Gallery` currently defines dark-only shell brushes (`GalleryBackground`, `GalleryPanel`, etc. in `App.axaml`), and `A2Ui.Blazor.Gallery` currently defines hardcoded light-mode body/sidebar/frame colors with no dark-mode rules (`samples/A2Ui.Blazor.Gallery/wwwroot/css/gallery.css`; header and log panels are dark `#0f172a`). Both must adapt chrome colors alongside `A2UiSurface` so text, borders, headers, sidebars, and event logs remain legible in both `Light` and `Dark` modes.
- **Blazor Gallery interactive mode transitions and strict CSP**: Toggling Light/Dark mode in `A2Ui.Blazor.Gallery` across `/server` (`InteractiveServer`), `/wasm` (`InteractiveWebAssembly`), and `/auto` (`InteractiveAuto`) must update the explicit `data-a2ui-theme="light|dark"` attribute without inline `style="..."` attributes, inline `<script>` tags, or `MarkupString`. Switching routes (`/server`, `/wasm`, `/auto`) or reloading resets the gallery to its default `Light` mode (no browser-storage or URL query-parameter persistence).
- **Trimmed Avalonia WebAssembly publish on `net10.0-browser`**: Enabling `<Fluent2Theme/>` with `PublishTrimmed=true` and `TrimMode=full` in `samples/A2Ui.Avalonia.Composer.Host` must not trigger IL/trimming warnings or lose compiled XAML resources at runtime under `A2Ui.Wasm.E2E.Tests`.
- **Debug-mode diagnostics compatibility**: `AvaloniaUI.DiagnosticsSupport` (`2.2.3`) is referenced conditionally in Debug builds of `A2Ui.Avalonia.Gallery` and `A2Ui.Avalonia.Shell`; Debug compilation must stay clean after upgrading Avalonia to `12.2.x`.
- **Package train boundary on version bump**: Bumping `Directory.Build.props` `<VersionPrefix>` to `0.5.0` must not accidentally bump or tag the three preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`), which define their own `<VersionPrefix>0.1.0</VersionPrefix>` and omit `<LockStepTrain>`.
- **No gratuitous layout or bridge churn**: `A2UiRowPanel` must not be replaced by Avalonia `12.2` `FlexPanel` unless a concrete, unresolvable `12.2.x` defect requires it, and the Composer bridge protocol must remain unchanged.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `Directory.Packages.props` MUST upgrade `Avalonia`, `Avalonia.Browser`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, and `Avalonia.Headless.XUnit` from `12.1.5` to `12.2.x` (targeting `12.2.2` or the latest verified `12.2.x` patch) and MUST add `Avalonia.Themes.Fluent2` at the matching `12.2.x` version for test and sample projects only.
- **FR-002**: Shipped library projects (`src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` and `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`) MUST NOT declare any `Avalonia.Themes.*` package reference, preserving host-owned theme choice without forcing `<Fluent2Theme/>` or `<FluentTheme/>` onto consumers.
- **FR-003**: Milestone 2 MUST preserve all repository target, portability, isolation, and upstream authority invariants: `net10.0` across `A2Ui.slnx` and `net10.0-browser` on `A2Ui.Avalonia.Composer.Host` (no `net11.0` TFMs or `.NET 11`-only runtime APIs), `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` on all 8 `src/` libraries, zero `#if BROWSER` divergence in shared rendering, zero `AgUi.Protocol` dependency in renderers, and zero edits to read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`.
- **FR-004**: `tests/A2Ui.Avalonia.Tests/` MUST include deterministic headless tests covering all 18 Basic Catalog `v1` controls—explicitly exercising `Tabs`/`TabItem`, `TextField`/`TextBox`, `Card` (including nested cards 2+ levels deep), `Divider`, `Modal`, and `Button` variants (`default`, `primary`, `borderless`, plus local renderer styling extension `danger`)—under both `<FluentTheme/>` and `<Fluent2Theme/>` in both `Light` and `Dark` theme variants, without leaking theme state across tests under `AvaloniaTestIsolationLevel.PerAssembly`.
- **FR-005**: If upstream Avalonia `12.2.x` WinUI 3 brush gaps (such as `#22567`) affect any A2UI control under `<Fluent2Theme/>`, `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` MUST add only minimal, targeted, consumer-overridable fallback brush overrides that preserve `<FluentTheme/>`, custom host themes, `A2UiAvaloniaOptions.UseDefaultStyles = false`, and Milestone 1 DTCG token drift invariants (`tests/A2Ui.Core.Tests/DesignTokenTests.cs` and `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check`).
- **FR-006**: `samples/A2Ui.Avalonia.Gallery`, `samples/A2Ui.Avalonia.Shell`, and `samples/A2Ui.Avalonia.Composer.Host` MUST each be evaluated on `<Fluent2Theme/>` and opted into `<Fluent2Theme/>` where visual and automated/E2E verification passes cleanly. If an upstream `12.2.x` template defect (such as `#22939` or `#23200`) blocks clean Basic Catalog rendering in a sample, only that sample MUST fall back to `<FluentTheme/>` with a documented upstream issue link rather than shipping broken controls or fragile local template hacks.
- **FR-007**: `samples/A2Ui.Avalonia.Gallery` MUST replace its hardcoded `RequestedThemeVariant="Dark"` in `App.axaml` with a binary runtime Light/Dark theme toggle starting in `Light` mode by default that updates both the gallery shell chrome (replacing dark-only shell brush lock-in) and the rendered `A2UiSurface` across all 79 golden examples.
- **FR-008**: `samples/A2Ui.Blazor.Gallery` MUST provide a binary runtime Light/Dark theme toggle starting in `Light` mode by default across `/server`, `/wasm`, and `/auto` render modes using explicit `data-a2ui-theme="light|dark"` hooks held in-memory per page session (resetting to `Light` on route navigation or reload, without browser-storage or URL query-parameter persistence), updating both gallery chrome and rendered `A2UiSurface` across all 79 golden examples while preserving strict CSP (`style-src 'self'` without `'unsafe-inline'`, zero `MarkupString`, zero inline `style="..."` attributes, zero inline `<script>` tags) and WCAG 2.2 AA contrast.
- **FR-009**: Milestone 2 MUST NOT replace `A2UiRowPanel` with Avalonia `12.2` `FlexPanel` (unless an unresolvable `12.2.x` defect demands it) and MUST NOT modify the Composer bridge protocol.
- **FR-010**: Milestone 2 MUST prepare the `0.5.0` release by updating `<VersionPrefix>` in `Directory.Build.props` from `0.4.0` to `0.5.0` (keeping the 3 preview Composer packages outside `lock-step:a2ui` at `0.1.0-preview.1`), finalizing the `0.5.0` section in `CHANGELOG.md` combining Milestones 1 and 2 (including per-sample `<Fluent2Theme/>` adoption/fallback status), and updating active documentation references from Avalonia `12.1.5` to the upgraded `12.2.x` version.
- **FR-011**: All changes MUST pass the full verification gate (`tools/verify.ps1 -E2E -Wasm` / `tools/verify.sh --e2e --wasm`) covering formatting, Release build with zero warnings, Tier 0/1 browser-free tests, Tier 2 Playwright + AxeCore Blazor E2E tests (including Light/Dark gallery toggling), trimmed WASM publishing, and Tier 3 multi-origin WASM E2E tests.

### Key Entities

- **Host Theme System**: The official or custom theme stack supplied by a host application (classic Fluent theme, Fluent 2 theme, or a consumer-supplied custom theme), completely decoupled from shipped A2UI libraries.
- **Theme Variant**: The active visual brightness mode (`Light` or `Dark`) applied to a host window, surface, or gallery document at runtime.
- **Fallback Brush Override**: A minimal, consumer-overridable default brush entry added to the Avalonia default stylesheet only when a verified upstream `12.2.x` theme gap impacts an A2UI control.
- **Sample Theme Adoption Decision**: The per-sample outcome (`<Fluent2Theme/>` adopted vs. `<FluentTheme/>` retained with a documented upstream issue link) recorded after visual and automated verification of each sample host.
- **Gallery Theme Toggle State**: The binary interactive runtime setting in both the desktop and web galleries—starting in `Light` mode by default and held in-memory per page session on the web gallery (resetting to `Light` on route navigation or reload)—allowing single-click Light/Dark switching across chrome and rendered surfaces for all 79 golden examples.
- **Package Release Train**: The separation between the 5 lock-step core/renderer packages advancing to `0.5.0` and the 3 independent preview Composer packages remaining at `0.1.0-preview.1`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of desktop, web, and standalone WebAssembly formatting, build, publish, and multi-tier automated test suites pass with 0 warnings, 0 runtime-version requirement increases (staying on `.NET 10` targets), and 0 theme-package dependencies forced onto shipped library consumers.
- **SC-002**: 100% of the 18 Basic Catalog controls (including tabs, text inputs, nested cards, dividers, modals, and all button variants) render with 0 missing-resource errors and 0 regressions across both supported official desktop theme systems and custom or omitted themes in both light and dark modes.
- **SC-003**: All 3 desktop and WebAssembly sample hosts are evaluated on the Fluent 2 host theme and either ship cleanly on it (100% passing visual and automated checks) or document a specific upstream defect link justifying a per-sample fallback to the classic Fluent theme, with 0 broken Basic Catalog controls shipped.
- **SC-004**: Evaluators can switch between light and dark modes in a single click at runtime across all 79 golden examples in both the desktop gallery and the web gallery (across server, WebAssembly, and auto modes), with legible chrome and rendered surfaces in both modes, 0 Content Security Policy violations, and 0 automated accessibility violations on the web gallery.
- **SC-005**: All 5 lock-step packages share the finalized `0.5.0` version with consolidated release notes covering both Milestones 1 and 2 and accurate active documentation references, while all 3 preview Composer packages remain isolated at `0.1.0-preview.1` with 0 package-train boundary violations.

## Assumptions

- **Target Avalonia patch selection**: `12.2.2` is the baseline target cited in `docs/ideas/post-0.4-roadmap-vision.md`; if a newer `12.2.x` patch release exists during `/speckit-plan` and passes NuGet restore cleanly, the latest `12.2.x` patch may be selected as long as all Avalonia packages in `Directory.Packages.props` stay aligned on the same version.
- **Per-sample fallback policy (confirmed)**: When an upstream `12.2.x` template defect blocks clean rendering in one sample host, falling back to `<FluentTheme/>` for that single sample with a documented upstream issue link is preferred over maintaining fragile local copies of upstream control templates.
- **Out-of-scope features (scope boundary)**: Replacing `A2UiRowPanel` with Avalonia `12.2` `FlexPanel`, adopting `net11.0-browser1.0`, modifying the Composer bridge protocol, and adding 18-component Composer Gallery usages (Milestone 3) are explicitly out of scope for Milestone 2.
- **Default initial gallery mode**: Both Galleries expose a binary Light/Dark toggle, start in `Light` mode by default, and hold the active mode in-memory per page session (resetting to `Light` on route navigation or reload, without browser-storage or URL query-parameter persistence).
- **Platform assumption — Avalonia `12.2.x` on `.NET 10` targets built by `.NET 11.0.101` SDK**: It is assumed that published Avalonia `12.2.x` NuGet packages (`net10.0` / `net10.0-browser1.0`) restore, compile, trim, and execute cleanly under the repository's pinned `.NET 11.0.101` SDK outputting `net10.0` / `net10.0-browser`. *Verification*: verified by `tools/verify.ps1 -Wasm` (`dotnet build A2Ui.slnx --configuration Release`, trimmed publish of `A2Ui.Avalonia.Composer.Host`, and `tests/A2Ui.Wasm.E2E.Tests/`).
- **Runtime assumption — `Avalonia.Themes.Fluent2` `12.2.x` headless and trimmed WASM behavior**: It is assumed that `Avalonia.Themes.Fluent2` loads cleanly both inside `Avalonia.Headless.XUnit` (with isolated theme hosts under `AvaloniaTestIsolationLevel.PerAssembly`) and inside a full-trimmed `net10.0-browser` WebAssembly host without losing compiled XAML resources. *Verification*: verified by dual-theme tests in `tests/A2Ui.Avalonia.Tests/`, trimmed publish of `samples/A2Ui.Avalonia.Composer.Host`, and `tests/A2Ui.Wasm.E2E.Tests/`.
- **Platform assumption — `AvaloniaUI.DiagnosticsSupport` `2.2.3` compatibility**: It is assumed that `AvaloniaUI.DiagnosticsSupport` `2.2.3` remains compatible with Avalonia `12.2.x` in Debug builds of `A2Ui.Avalonia.Gallery` and `A2Ui.Avalonia.Shell`. *Verification*: verified by a Debug build check of `A2Ui.Avalonia.Gallery` and `A2Ui.Avalonia.Shell` during implementation.
- **Runtime assumption — Blazor Gallery Light/Dark toggle under strict CSP**: It is assumed that toggling `data-a2ui-theme="light|dark"` on `samples/A2Ui.Blazor.Gallery` switches both gallery chrome and `A2UiSurface` tokens cleanly across `/server`, `/wasm`, and `/auto` render modes with zero CSP violations and zero WCAG 2.2 AA violations. *Verification*: verified by `tests/A2Ui.Blazor.E2E.Tests/` (Playwright + AxeCore) and `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.
- **Platform assumption — No upstream specification drift**: It is assumed that Basic Catalog `v1` component definitions and `Button.variant` values (`default`, `primary`, `borderless`, with `danger` as a local renderer styling extension) remain unchanged from read-only `catalogs/basic/v1/catalog.json` and `specification/v1_0/`. *Verification*: verified by `tests/A2Ui.Core.Tests/` and `tests/A2Ui.Renderer.ContractTests/`.
