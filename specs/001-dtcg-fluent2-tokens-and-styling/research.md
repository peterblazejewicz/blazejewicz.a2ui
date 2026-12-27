# Research: DTCG Fluent 2 Design Tokens and Replaceable Styling

**Feature**: `001-dtcg-fluent2-tokens-and-styling`  
**Date**: 2026-12-27  
**Branch**: `feat/milestone-001`  
**Spec**: [spec.md](spec.md)

All technical unknowns are resolved below. Zero `NEEDS CLARIFICATION` items remain.

---

## R1 — Bounded W3C DTCG `2025.10` JSON Subset and Light/Dark Modes

- **Decision**: Author `tokens/fluent2.tokens.json` (canonical default Fluent 2 theme) and `tokens/composer.tokens.json` (canonical opt-in Composer parity overlay) using a strictly bounded subset of the W3C Design Tokens Format Module `2025.10`:
  - **Allowed `$type` values (5)**: `color`, `dimension`, `fontFamily`, `fontWeight`, `number`.
  - **Value representations**:
    - `color`: sRGB hex string (`#rrggbb` or `#rrggbbaa`, case-insensitive on input, normalized lowercase for CSS and uppercase `#AARRGGBB` for Avalonia). Non-sRGB color spaces (`oklch`, `display-p3`, structured color objects) are rejected fail-fast.
    - `dimension`: DTCG `2025.10` object `{ "value": <number>, "unit": "px" | "rem" }`.
    - `fontFamily`: ordered JSON array of non-empty font-family strings (CSP-safe system fonts only; external font URLs rejected).
    - `fontWeight`: integer in `100..900` (multiples of `100`).
    - `number`: finite JSON number.
  - **Aliases**: `{group.token}` dot-path references within the same document (or into the Fluent 2 base document for `tokens/composer.tokens.json` overlay entries). Self-references, cycles, and unresolved targets fail fast without emitting partial output.
  - **Light/dark modes**: Mode-aware tokens declare `$value` equal to the `light` mode value (ensuring standard DTCG `2025.10` single-value interoperability) plus `$extensions: { "a2ui.modes": { "light": <val>, "dark": <val> } }`. Missing `light`, missing `dark`, or `$value != light` drift fails fast. Mode-invariant tokens omit `a2ui.modes`.
  - **Overlay rule**: Every token path in `tokens/composer.tokens.json` MUST exist in `tokens/fluent2.tokens.json` with the same `$type` (unknown overlay keys fail fast).
  - **Hex alpha conversion**: DTCG and CSS 8-digit hex encode `#RRGGBBAA`, whereas Avalonia XAML 8-digit hex encodes `#AARRGGBB`. The generator converts `#RRGGBBAA` → `#AARRGGBB` (emitting `Transparent` for `#00000000`) for Avalonia `SolidColorBrush`, and emits `rgb(r g b / a)` (or `#rrggbb` when opaque) for CSS.
- **Rationale**: Stays valid against W3C DTCG `2025.10` `$type`/`$value` rules while avoiding a full spec compiler, color-space converter, or Resolver module (per Constitution Principle V and Milestone 1 non-goals). Storing `light` in `$value` ensures third-party DTCG viewers read a valid default value.
- **Alternatives considered**:
  - *Full DTCG Resolver module / Style Dictionary / Terrazzo*: Requires Node.js/npm tooling, violating the pure-.NET core build guardrail and adding unnecessary complexity.
  - *Unstructured custom JSON format*: Loses DTCG `2025.10` interoperability with design tools.

---

## R2 — Fluent 2 Semantic Token Taxonomy (Option B) and WCAG 2.2 AA Verification

- **Decision**: Per Clarification Q3 (Option B), replace the `0.4.0` token keys (`--a2ui-color-background`, `A2UiColorPrimaryBrush`, `A2UiMonospaceFontFamily`, etc.) under pre-`1.0` SemVer with a clean, mechanically derived Fluent 2 semantic token naming taxonomy:
  - DTCG path `a.b.c` → Blazor CSS custom property `--a2ui-<kebab-path>` (e.g., `color.bg.canvas` → `--a2ui-color-bg-canvas`, `color.brand.bg` → `--a2ui-color-brand-bg`, `font.family.mono` → `--a2ui-font-family-mono`).
  - DTCG path `a.b.c` → Avalonia resource key `A2Ui<PascalPath>` with `Brush` suffix on `color.*` tokens (e.g., `color.bg.canvas` → `A2UiColorBgCanvasBrush`, `font.family.mono` → `A2UiFontFamilyMono`, `radius.card` → `A2UiRadiusCard`).
  - Migrate all library stylesheets, AXAML styles, C# resource lookups/docs (`A2UiMonospaceFontFamily` → `A2UiFontFamilyMono` in `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs` and `src/A2Ui.Avalonia/A2UiAvaloniaOptions.cs`), samples (`samples/A2Ui.Blazor.Composer.Host/wwwroot/css/host.css`), tests (`tests/A2Ui.Avalonia.Tests/V04WasmReadinessTests.cs`, `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs`, `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs`), and documentation in one pass.
  - **WCAG 2.2 AA contrast verification**: Every foreground/background pair across Fluent 2 Light, Fluent 2 Dark, Composer Light, and Composer Dark (including nested cards `#f0f0f0` / `#333333` for Fluent 2 and `#f6f7f9` / `#25282e` for Composer, borderless hover states, validation states, and input borders ≥ 3.0:1) was pre-verified mathematically (46/46 pairs passing: all text pairs ≥ 4.5:1, all input borders ≥ 3.0:1; full matrix in [contracts/token-taxonomy-and-migration.md](contracts/token-taxonomy-and-migration.md)).
- **Rationale**: With no known external `0.4.0` consumers, establishing a consistent, self-documenting Fluent 2 taxonomy now eliminates legacy `web_core` naming inconsistencies (`--a2ui-text-caption-color` vs `--a2ui-color-on-background`, inconsistent `A2UiColor*Brush` vs `A2UiTextField*Brush`) before `1.0.0`.
- **Alternatives considered**:
  - *Preserve `0.4.0` token names*: Avoids churn but locks in legacy `web_core` naming inconsistencies that do not map cleanly to DTCG paths or nested-card layering.

---

## R3 — Pure-.NET Zero-Dependency Token Generator (`tools/A2Ui.TokenGen`)

- **Decision**: Create `tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj` (`TargetFramework=net10.0`, `OutputType=Exe`, `IsPackable=false`, zero external `PackageReference`s, added under `/tools/` in `A2Ui.slnx`):
  - Uses `System.Text.Json` only (~300–350 LOC across clean, focused internal/public files: parser/validator, CSS emitter, AXAML emitter, and CLI entry point).
  - Supports default write mode (writes all 4 generated artifacts atomically after full validation) and `--check` mode (regenerates in memory and exits non-zero listing any out-of-sync path without modifying disk).
  - Referenced directly via `<ProjectReference>` from `tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj` so Tier 0 tests verify byte-for-byte drift detection, determinism, fail-fast error diagnostics, and WCAG 2.2 AA contrast ratios in-process in milliseconds without spawning child processes.
  - Note: `tools/A2Ui.TokenGen` is a build-time/dev tool outside `src/`, so it is not classified as a NuGet library package by `ArchitectureInvariantTests.cs` (which scans `src/`).
- **Rationale**: Keeps core builds, generation, and Tier 0/1 CI 100% pure `.NET` with zero Node.js/npm/external tools, obeys `dotnet format A2Ui.slnx --verify-no-changes` and `TreatWarningsAsErrors=true`, and enables fast deterministic unit testing.
- **Alternatives considered**:
  - *File-based C# script (`dotnet run tools/tokengen.cs`)*: Excluded from `dotnet format A2Ui.slnx` and cannot be directly referenced by `A2Ui.Core.Tests`.
  - *MSBuild design-time codegen target*: Adds build-graph complexity and incremental-build risk; checked-in generated files backed by a fast CI drift test are transparent and debuggable.

---

## R4 — Blazor Cascade Layering and Strict CSP Delivery

- **Decision**:
  - Generate `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css` (Fluent 2 light/dark custom properties inside `@layer a2ui`) and `src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css` (Composer parity overlay custom properties inside `@layer a2ui.composer`, plus surface canvas rule).
  - Hand-authored `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` declares `@layer a2ui, a2ui.composer;` followed by `@import url("./a2ui-tokens.css");` and `@layer a2ui { ... }` component rules consuming the new `--a2ui-*` tokens.
  - Same-origin relative `@import url("./a2ui-tokens.css");` keeps consumer HTML at a single `<link rel="stylesheet" href="_content/Blazejewicz.A2Ui.Blazor/css/a2ui-default.css" />`, works under both root (`/`) and subpath hosts (e.g., `/blazor-composer/`), and complies with `style-src 'self'` without `'unsafe-inline'`.
  - Preserve explicit theme hooks (`:root[data-a2ui-theme="light|dark"]`, `:root[data-theme="light|dark"]`, `:root.a2ui-light`, `:root.a2ui-dark`, `:root.dark-theme`) and `@media (prefers-color-scheme: dark)` guarded by `:root:not([data-a2ui-theme="light"]):not([data-theme="light"]):not(.a2ui-light)`.
  - Do **not** migrate `A2Ui.Blazor` components to `.razor.css` isolation.
  - **Nested cards**: Style alternating depth with `.a2ui-card`, `.a2ui-card .a2ui-card`, and `.a2ui-card .a2ui-card .a2ui-card` using `--a2ui-color-bg-surface`, `--a2ui-color-bg-surface-nested`, `--a2ui-color-stroke-card`, and `--a2ui-color-stroke-card-nested`.
  - **Runtime assumption (to verify)**: `@layer` declaration ordering with `@import url("./a2ui-tokens.css");`, unlayered consumer override precedence, and explicit theme-hook precedence over `prefers-color-scheme: dark` in Chromium under strict CSP (`style-src 'self'`). *Verification*: Tier 2 Playwright + AxeCore E2E tests in `tests/A2Ui.Blazor.E2E.Tests/`.
- **Rationale**: Separates generated tokens cleanly from hand-authored component CSS rules while preserving zero-friction single-`<link>` onboarding and full CSS Cascade Layers override ergonomics.
- **Alternatives considered**:
  - *Requiring consumers to add a second `<link>` for `a2ui-tokens.css`*: Increases setup friction and breaks single-link expectations.
  - *Generated comment-marker regions inside `a2ui-default.css`*: Fragile to manual edits and harder to diff/review.
  - *`.razor.css` isolation*: Explicitly disallowed by `AGENTS.md` and the roadmap vision because it degrades host override ergonomics.

---

## R5 — Avalonia Compiled `ResourceDictionary`, Precedence, `UseDefaultStyles`, and Package Cleanup

- **Decision**:
  - Generate compiled `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` (`x:Class="Blazejewicz.A2Ui.Avalonia.Themes.A2UiTokens"`, root `<ResourceDictionary>`) and `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml` (`x:Class="Blazejewicz.A2Ui.Avalonia.Themes.A2UiComposerTokens"`, root `<ResourceDictionary>`), each paired with a minimal hand-authored `.axaml.cs` calling `AvaloniaXamlLoader.Load(this)`.
  - `A2UiDefaultStyles.axaml` and `A2UiComposerStyles.axaml` merge the generated dictionaries via `<ResourceDictionary.MergedDictionaries>` (trim-safe and NativeAOT-safe; zero URI `ResourceInclude`).
  - Style nested cards 2+ levels deep with alternating descendant selectors (`Border.Card`, `Border.Card Border.Card`, `Border.Card Border.Card Border.Card`) matching Blazor CSS.
  - **Resource precedence rule**: When `A2UiDefaultStyles` is attached to `A2UiSurface.Styles`, per-surface overrides go in `surface.Resources` (or a later `Styles` entry on `surface.Styles`). For app-wide `Application.Resources` / `Window.Resources` overrides, hosts set `A2UiAvaloniaOptions.UseDefaultStyles = false` and add `<a2ui:A2UiDefaultStyles />` once in `Application.Styles` before their override dictionary.
  - **`A2UiAvaloniaOptions.UseDefaultStyles`** (per Clarification Q2): Add `public bool UseDefaultStyles { get; set; } = true;` to `src/A2Ui.Avalonia/A2UiAvaloniaOptions.cs`. On `src/A2Ui.Avalonia/Controls/A2UiSurface.cs`, track `_appliedDefaultStyles` mirroring `_appliedComposerStyles`:
    - Constructors still attach `_appliedDefaultStyles = new A2UiDefaultStyles(); this.Styles.Add(this._appliedDefaultStyles);` so default behavior before `HostServices` is attached remains unchanged.
    - In `ApplyHostServices`, when `options?.UseDefaultStyles ?? true` is `false`, remove `_appliedDefaultStyles` if present (leaving manually added `A2UiDefaultStyles` untouched); when `true`, re-insert `_appliedDefaultStyles` at index `0` if absent so it always remains below `A2UiComposerStyles` and consumer styles.
  - **Theme package cleanup** (per Clarification Q1): Remove `<PackageReference Include="Avalonia.Themes.Fluent" />` from `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` and add direct `<PackageReference Include="Avalonia.Themes.Fluent" />` to `tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj` and `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj` (keeping version `12.1.5` in `Directory.Packages.props`).
  - **Runtime assumption (to verify)**: Avalonia `12.1.5` resolves `MergedDictionaries` containing `Light`/`Dark` `ThemeDictionaries` across runtime `RequestedThemeVariant` switches and applies `Border.Card Border.Card` selectors accurately without `Avalonia.Themes.Fluent` on the library project. *Verification*: headless Avalonia tests in `tests/A2Ui.Avalonia.Tests/` and `tests/A2Ui.Composer.Tests/`.
- **Rationale**: Keeps `Blazejewicz.A2Ui.Avalonia` genuinely theme-agnostic, trim/AOT-safe, and cleanly customizable at both per-surface and application scopes.
- **Alternatives considered**:
  - *Removing `A2UiDefaultStyles` attachment from `A2UiSurface` constructors*: Breaks existing parameterless `new A2UiSurface()` usage and existing tests (`V10AvaloniaPhaseTests.cs:602`, `DefaultStylesTests.cs:86`).
  - *URI-based `ResourceInclude` instead of compiled `x:Class` dictionaries*: Loses compile-time validation and NativeAOT/trimming safety guarantees.

---

## R6 — Cross-Platform Determinism and Verification Gates

- **Decision**:
  - Generator writes UTF-8 **without BOM**, LF (`\n`) line endings, `CultureInfo.InvariantCulture` formatting, and deterministic canonical traversal order with zero timestamps or machine-specific paths.
  - Repository `.gitattributes` already sets `* text=auto eol=lf` (covering `*.json`, `*.css`, `*.axaml`, `*.cs`, `*.md`), so drift tests compare raw UTF-8 LF bytes directly against disk files across Windows, macOS, and Linux.
  - Full verification gate for implementation: `tools/verify.ps1 -E2E -Wasm` / `tools/verify.sh --e2e --wasm` because this feature changes Blazor CSS/UI (Tier 2 E2E), `samples/A2Ui.Blazor.Composer.Host/wwwroot/css/host.css` (WASM host), and `tests/A2Ui.Composer.Tests/` (Composer test project).
- **Rationale**: Guarantees byte-identical outputs and catches any cross-platform line-ending, CSP, accessibility, or WASM host regression before merge.
- **Alternatives considered**:
  - *Tier 0/1 verification only*: Misses real-browser CSS cascade layer precedence, strict CSP `@import` checks, WCAG 2.2 AA AxeCore scans, and WASM Composer host CSS updates.
