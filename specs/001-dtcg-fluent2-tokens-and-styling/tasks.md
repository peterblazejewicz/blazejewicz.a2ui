---

description: "Task list for 001-dtcg-fluent2-tokens-and-styling"
---

# Tasks: DTCG Fluent 2 Design Tokens and Replaceable Styling

**Input**: Design documents from `/specs/001-dtcg-fluent2-tokens-and-styling/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/` (`dtcg-token-schema.md`, `token-taxonomy-and-migration.md`, `avalonia-options-api.md`), `quickstart.md`

**Tests**: Tests are MANDATORY for generator validation, drift protection, contrast verification, strict CSP, and renderer customization/override contracts (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., `US1`, `US2`, `US3`, `US4`)
- Exact file paths are included in every task description

## Path Conventions

- **Canonical token inputs**: `tokens/`
- **Token generator tool**: `tools/A2Ui.TokenGen/`
- **Libraries**: `src/A2Ui.Blazor/`, `src/A2Ui.Avalonia/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/`
- **Samples**: `samples/A2Ui.Blazor.Composer.Host/`
- **Docs**: `docs/theming.md`, `README.md`, `CHANGELOG.md`

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Create the zero-dependency pure-.NET token generator project and wire it into `A2Ui.slnx` and `tests/A2Ui.Core.Tests/`

- [X] T001 Create zero-dependency console project `tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj` (`TargetFramework=net10.0`, `OutputType=Exe`, `IsPackable=false`, zero external `PackageReference`s) and register it under `/tools/` in `A2Ui.slnx`
- [X] T002 [P] Add `<ProjectReference Include="../../tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj" />` to `tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Author the canonical DTCG `2025.10` token sources and build the deterministic pure-.NET generator that ALL user stories depend on

**CRITICAL**: No user story work can begin until this phase is complete

- [X] T003 [P] Author canonical Fluent 2 base token source in `tokens/fluent2.tokens.json` covering all 74 semantic tokens per `contracts/dtcg-token-schema.md` and `contracts/token-taxonomy-and-migration.md`
- [X] T004 [P] Author canonical Composer parity overlay token source in `tokens/composer.tokens.json` per `contracts/dtcg-token-schema.md` and `contracts/token-taxonomy-and-migration.md`
- [X] T005 Write initial failing TDD unit tests for DTCG parsing, `{alias}` resolution, hex-alpha conversion, typed Avalonia emission, and CSS emission in `tests/A2Ui.Core.Tests/DesignTokenTests.cs`
- [X] T006 Define token generator domain types in `tools/A2Ui.TokenGen/TokenModel.cs`, enforcing the canonical definitions in `data-model.md` for `DesignTokenDocument.Role`, `DesignTokenDocument.SourcePath`, `DesignTokenDocument.Tokens`, `TokenType` (`Color`, `Dimension`, `FontFamily`, `FontWeight`, `Number`), `TokenDefinition.Path`, `TokenDefinition.Type`, `TokenDefinition.DefaultValue`, `TokenDefinition.Modes`, `TokenDefinition.Description`, `ModeValues.Light`, `ModeValues.Dark`, `ResolvedToken.Path`, `ResolvedToken.Type`, `ResolvedToken.CssName`, `ResolvedToken.AvaloniaKey`, `ResolvedToken.IsModeAware`, `ResolvedToken.LightValue`, `ResolvedToken.DarkValue`, and `GeneratedArtifact`
- [X] T007 Implement bounded W3C DTCG `2025.10` JSON parser, group `$type` inheritance, `{alias}` and cycle resolver, and overlay validator in `tools/A2Ui.TokenGen/TokenParser.cs`, enforcing `contracts/dtcg-token-schema.md` and `data-model.md` rules for `DesignTokenDocument.Role`, `DesignTokenDocument.SourcePath`, `DesignTokenDocument.Tokens`, `TokenDefinition.Path`, `TokenDefinition.Type`, `TokenDefinition.DefaultValue`, `TokenDefinition.Modes`, `ModeValues.Light`, and `ModeValues.Dark`
- [X] T008 Implement deterministic Blazor CSS (`@layer a2ui`, `@layer a2ui.composer`, `#rrggbbaa` → `rgb(r g b / a)`) and Avalonia AXAML (`Light`/`Dark` `ThemeDictionaries`, `#rrggbbaa` → `#AARRGGBB`/`Transparent`, typed `<CornerRadius>` for `radius.*`, `<Thickness>` for `stroke.width*` and uniform `control.*.padding`, composite `A2UiControlButtonPadding`/`A2UiControlInputPadding` `Thickness` with single-axis overlay fallback to base, and `<x:Double>` for scalars) emitters in `tools/A2Ui.TokenGen/TokenEmitters.cs`, honoring `data-model.md` `TokenType`, `ResolvedToken.Path`, `ResolvedToken.Type`, `ResolvedToken.CssName`, `ResolvedToken.AvaloniaKey`, `ResolvedToken.IsModeAware`, `ResolvedToken.LightValue`, `ResolvedToken.DarkValue`, and `GeneratedArtifact` UTF-8/LF invariants
- [X] T009 Implement CLI entry point (default atomic write mode, `--check`, `--root`) in `tools/A2Ui.TokenGen/Program.cs` per `contracts/dtcg-token-schema.md` §4 and `data-model.md` `GeneratedArtifact` atomic generation invariants (build all 4 artifacts in memory before any disk write)
- [X] T010 Verification gate (Setup + Foundational): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T011 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T012 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Canonical token sources and pure-.NET generator are built, tested, reviewed, and committed; user story implementation can begin

---

## Phase 3: User Story 1 - Cohesive Fluent 2 Light and Dark Defaults Across Both Renderers (Priority: P1) — MVP

**Goal**: Deliver cohesive, accessible Fluent 2 light and dark default styling across all 18 Basic Catalog controls (including nested `Card` containers 2+ levels deep, `Button` variants `default`/`primary`/`borderless` plus local extension `danger`, form inputs, dividers, modals, tabs, chips, and validation states) generated from `tokens/*.tokens.json` under strict Blazor CSP

**Independent Test**: Render representative Basic Catalog surfaces (including nested `Card` containers 2+ levels deep, all `Button` variants, form inputs, `Divider`, `Modal`, `Tabs`, `ChoicePicker` chips, and `error`/`warning`/`info` validation states) in both Blazor and Avalonia under light and dark modes; verify visual hierarchy, WCAG 2.2 AA contrast, and strict web CSP compliance

- [ ] T013 [P] [US1] Add/update failing tests asserting Fluent 2 light/dark defaults, nested `Card` (2+ levels) tonal and border distinction, and `A2UiFontFamilyMono` resource lookup in `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs` and `tests/A2Ui.Avalonia.Tests/V04WasmReadinessTests.cs`
- [ ] T014 [P] [US1] Update failing Blazor stylesheet tests for `@layer a2ui, a2ui.composer;`, `@import url("./a2ui-tokens.css");`, new Fluent 2 `--a2ui-*` tokens, explicit theme hooks, and Composer overrides in `tests/A2Ui.Blazor.Tests/V04WasmReadinessTests.cs`
- [ ] T015 [P] [US1] Add Tier 2 Playwright + AxeCore WCAG 2.2 AA tests covering light and dark modes (explicit `data-a2ui-theme="light|dark"` and OS `prefers-color-scheme: dark` overridden by explicit light), nested cards (2+ levels), all button variants (`default`, `primary`, `borderless`, plus local extension `danger`), inputs, captions, validation states (`error`, `warning`, `info`), and strict CSP with relative `@import` in `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs`
- [ ] T016 [US1] Run `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj` to emit `src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css`, `src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css`, `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml`, and `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml`
- [ ] T017 [P] [US1] Add compiled `ResourceDictionary` code-behind classes `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml.cs` and `src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml.cs` calling `AvaloniaXamlLoader.Load(this)` per `contracts/avalonia-options-api.md` §2
- [ ] T018 [P] [US1] Migrate `src/A2Ui.Blazor/wwwroot/css/a2ui-default.css` to declare `@layer a2ui, a2ui.composer;`, `@import url("./a2ui-tokens.css");`, new Fluent 2 `--a2ui-*` tokens per `contracts/token-taxonomy-and-migration.md`, and alternating nested `.a2ui-card` rules (2+/3+ levels) while preserving strict CSP and avoiding `.razor.css`
- [ ] T019 [P] [US1] Migrate `samples/A2Ui.Blazor.Composer.Host/wwwroot/css/host.css` from `--a2ui-color-background` / `--a2ui-color-on-background` to `--a2ui-color-bg-canvas` / `--a2ui-color-fg-default`
- [ ] T020 [US1] Migrate `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` and `src/A2Ui.Avalonia/Themes/A2UiComposerStyles.axaml` to merge `<themes:A2UiTokens />` and `<themes:A2UiComposerTokens />` via `<ResourceDictionary.MergedDictionaries>`, bind the new `A2Ui*` keys per `contracts/token-taxonomy-and-migration.md`, and add alternating nested `Border.Card` descendant rules (`Border.Card Border.Card` and `Border.Card Border.Card Border.Card`)
- [ ] T021 [P] [US1] Update `ResolveMonospaceFont` resource lookup from `"A2UiMonospaceFontFamily"` to `"A2UiFontFamilyMono"` in `src/A2Ui.Avalonia/Catalog/Entries/AvaloniaMarkdownHelper.cs` and update the XML doc comment on `MonospaceFontFamily` in `src/A2Ui.Avalonia/A2UiAvaloniaOptions.cs` per `contracts/avalonia-options-api.md` §1 and §4
- [ ] T022 [US1] Verification gate (User Story 1): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings
- [ ] T023 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T024 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional across both renderers in light and dark modes under strict CSP, verified, reviewed, and committed

---

## Phase 4: User Story 2 - Single-Source Canonical Design Tokens and Automated Drift Protection (Priority: P2)

**Goal**: Guarantee byte-for-byte drift protection, cross-platform determinism, fail-fast validation diagnostics, and automated mathematical WCAG 2.2 AA contrast assertions over the canonical token sources

**Independent Test**: Run the generator tests against valid and invalid DTCG fixtures, verify repeated runs emit identical raw UTF-8 LF bytes, verify CLI `--check` exits non-zero on simulated drift without modifying disk, and verify all 46 WCAG 2.2 AA contrast pairs pass

- [ ] T025 [P] [US2] Add byte-for-byte drift-detection tests (all 4 checked-in artifacts vs. in-memory generation, UTF-8 no BOM, LF), repeated-run determinism tests, and CLI `--check` exit-code tests (including drift failure against a temporary copy) in `tests/A2Ui.Core.Tests/DesignTokenTests.cs`
- [ ] T026 [P] [US2] Add fail-fast negative validation tests covering unsupported `$type`, non-sRGB color (`oklch`), malformed hex/dimension, unresolved `{alias}`, self-referential and multi-hop cyclic `{alias}`, missing `light`/`dark` mode pairs, `$value != light` mismatch, and unknown overlay keys in `tests/A2Ui.Core.Tests/DesignTokenValidationTests.cs`
- [ ] T027 [P] [US2] Add automated WCAG 2.2 AA mathematical contrast-ratio assertions over all 46 Fluent 2 and Composer light/dark color pairs in `tests/A2Ui.Core.Tests/DesignTokenContrastTests.cs` per `contracts/token-taxonomy-and-migration.md` §3
- [ ] T028 [US2] Fix any validation diagnostic, atomic write, or formatting edge-case gaps surfaced by `T025`–`T027` in `tools/A2Ui.TokenGen/TokenParser.cs`, `tools/A2Ui.TokenGen/TokenEmitters.cs`, and `tools/A2Ui.TokenGen/Program.cs`
- [ ] T029 [US2] Verification gate (User Story 2): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [ ] T030 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T031 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Automated drift detection, determinism, fail-fast validation, and contrast verification are active, reviewed, and committed

---

## Phase 5: User Story 3 - Consumer-Replaceable Theming and Composer Parity Switching (Priority: P3)

**Goal**: Enable all three consumer customization workflows on both renderers: (a) individual token overrides without specificity hacks, (b) Fluent 2 ↔ Composer parity switching in light and dark modes, and (c) full default-theme omission/replacement (`A2UiAvaloniaOptions.UseDefaultStyles = false` and omitting Blazor `<link>`), plus remove the unused `Avalonia.Themes.Fluent` dependency from `Blazejewicz.A2Ui.Avalonia`

**Independent Test**: Run automated override, preset-switching, and replacement tests on both Blazor (Playwright real browser) and Avalonia (headless UI tests), and confirm `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` declares zero `Avalonia.Themes.*` references

- [ ] T032 [P] [US3] Write failing Avalonia customization tests covering `A2UiAvaloniaOptions.UseDefaultStyles = false` (detaching DI-managed default styles, toggling `false` ↔ `true` at index `0`, preserving manually added `A2UiDefaultStyles`, orthogonal `UseComposerTheme`), per-surface `surface.Resources` overrides, app-level `Application.Styles` overrides, and Composer parity light/dark overrides in `tests/A2Ui.Avalonia.Tests/Catalog/DefaultStylesTests.cs`
- [ ] T033 [P] [US3] Add real-browser Playwright tests verifying Blazor unlayered CSS `--a2ui-*` overrides winning without `!important`, Composer parity overlay switching in light and dark modes, and omitted-stylesheet functional/accessible rendering in `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` (serving test override/Composer sheets via same-origin Playwright route interception and omitting default styling via `link.disabled = true` so strict `style-src 'self'` CSP stays intact)
- [ ] T034 [US3] Add `public bool UseDefaultStyles { get; set; } = true;` with XML docs to `src/A2Ui.Avalonia/A2UiAvaloniaOptions.cs` per `contracts/avalonia-options-api.md` §1
- [ ] T035 [US3] Implement `UseDefaultStyles` lifecycle tracking in `src/A2Ui.Avalonia/Controls/A2UiSurface.cs` honoring the `data-model.md` §2 state machine for `A2UiSurface._appliedDefaultStyles` and `A2UiSurface._appliedComposerStyles` (insert at index `0` when re-enabled; never remove manually added style instances) per `contracts/avalonia-options-api.md` §3
- [ ] T036 [P] [US3] Remove unused `<PackageReference Include="Avalonia.Themes.Fluent" />` from `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` and add direct `<PackageReference Include="Avalonia.Themes.Fluent" />` to `tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj` and `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj` per `contracts/avalonia-options-api.md` §5
- [ ] T037 [US3] Verification gate (User Story 3): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings
- [ ] T038 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T039 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Both renderers prove full consumer replaceability and `Blazejewicz.A2Ui.Avalonia` ships theme-package-free, reviewed, and committed

---

## Phase 6: User Story 4 - Self-Contained Theme-Swapping Documentation and Pre-0.5.0 Migration Notes (Priority: P4)

**Goal**: Publish concise, self-contained theming/theme-swapping documentation for Blazor and Avalonia, record unreleased `0.5.0` migration notes in `CHANGELOG.md` (holding `<VersionPrefix>` at `0.4.0`), and enforce zero dangling retired `0.4.0` token keys via an automated source scan

**Independent Test**: Verify `docs/theming.md` accurately covers all three customization workflows for both renderers, `CHANGELOG.md` documents the `0.4.0` → `0.5.0` token migration mapping and unreleased hold note, and the automated retired-token source scan test passes with zero matches

- [ ] T040 [P] [US4] Author concise single-page theming and theme-swapping guide in `docs/theming.md` covering Blazor and Avalonia individual token overrides (including Avalonia logical-tree precedence for `surface.Resources` vs `UseDefaultStyles = false` + `Application.Styles`), Fluent 2 ↔ Composer preset switching, full theme replacement, light/dark hooks, and the semantic token reference table from `contracts/token-taxonomy-and-migration.md`
- [ ] T041 [P] [US4] Link `docs/theming.md` from `README.md` and add an `## [Unreleased]` (`0.5.0` target, noting `<VersionPrefix>` stays `0.4.0` until Milestone `002`) section in `CHANGELOG.md` with the intentional Fluent 2 visual pivot, complete `0.4.0` → `0.5.0` Blazor and Avalonia migration table, `A2UiAvaloniaOptions.UseDefaultStyles`, and `Avalonia.Themes.Fluent` library dependency removal
- [ ] T042 [P] [US4] Add a retired-`0.4.0`-token-key source scan test in `tests/A2Ui.Core.Tests/DesignTokenTests.cs` verifying zero residual `0.4.0` `--a2ui-*` or `A2Ui*` keys remain across `src/`, `samples/`, `tests/`, and `docs/theming.md` (excluding `CHANGELOG.md` migration notes and `docs/assessment/`/`docs/ideas/`)
- [ ] T043 [US4] Verification gate (User Story 4): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [ ] T044 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T045 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Documentation, migration notes, and retired-token guard are complete, verified, reviewed, and committed

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Final quickstart validation, cleanup, and full cross-tier verification gate

- [ ] T046 Run all end-to-end validation scenarios in `specs/001-dtcg-fluent2-tokens-and-styling/quickstart.md` (CLI `--check`, manual retired-token scan, `<VersionPrefix>0.4.0</VersionPrefix>` check in `Directory.Build.props`, and zero `Avalonia.Themes.*` check in `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj`)
- [ ] T047 Code cleanup and simplification across `tools/A2Ui.TokenGen/`, `src/A2Ui.Avalonia/`, and `src/A2Ui.Blazor/` without changing behavior (confirming zero SpecKit planning IDs in source comments)
- [ ] T048 Verification gate (Polish): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings
- [ ] T049 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T050 Auto-commit (Polish): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — starts immediately
- **Foundational (Phase 2)**: Depends on Setup completion — BLOCKS all user stories
- **User Story 1 (Phase 3 — P1, MVP)**: Depends on Foundational completion
- **User Story 2 (Phase 4 — P2)**: Depends on Phase 3 (drift check runs against the generated artifacts checked in by `T016`)
- **User Story 3 (Phase 5 — P3)**: Depends on Phase 3 (builds on migrated `A2UiDefaultStyles.axaml`, `A2UiComposerStyles.axaml`, and `a2ui-default.css`)
- **User Story 4 (Phase 6 — P4)**: Depends on Phases 3 and 5 (documents final token taxonomy, `UseDefaultStyles`, and `Avalonia.Themes.Fluent` removal; scans for zero retired `0.4.0` keys)
- **Polish (Phase 7)**: Depends on Phases 1–6 completion

### Within Each User Story

- Tests MUST be written and FAIL before production implementation
- Generated assets before stylesheet/AXAML consumers (`T016` before `T018`/`T020`)
- Verification gate → Review gate → Auto-commit before moving to the next phase

### Parallel Opportunities (Up to 3 Subagents)

- **Phase 2**: `T003` (`tokens/fluent2.tokens.json`) ∥ `T004` (`tokens/composer.tokens.json`) ∥ `T005` (`DesignTokenTests.cs`)
- **Phase 3 (US1 tests)**: `T013` (Avalonia tests) ∥ `T014` (Blazor tests) ∥ `T015` (Playwright E2E tests)
- **Phase 3 (US1 impl, after `T016`)**: `T017` (`.axaml.cs`) ∥ `T018` (`a2ui-default.css`) ∥ `T019` (`host.css`), with `T021` (`AvaloniaMarkdownHelper.cs` + `A2UiAvaloniaOptions.cs` XML doc) parallel to `T020` (`A2UiDefaultStyles.axaml` / `A2UiComposerStyles.axaml`)
- **Phase 4 (US2 tests)**: `T025` (`DesignTokenTests.cs`) ∥ `T026` (`DesignTokenValidationTests.cs`) ∥ `T027` (`DesignTokenContrastTests.cs`)
- **Phase 5 (US3)**: `T032` (Avalonia tests) ∥ `T033` (Playwright tests) ∥ `T036` (`.csproj` theme package cleanup)
- **Phase 6 (US4)**: `T040` (`docs/theming.md`) ∥ `T041` (`README.md` + `CHANGELOG.md`) ∥ `T042` (retired-token scan test)

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup + Phase 2: Foundational (`T001`–`T012`: verify, review, commit)
2. Complete Phase 3: User Story 1 (`T013`–`T024`: verify with `-E2E -Wasm`, review, commit)
3. **STOP and VALIDATE**: Confirm both renderers display cohesive Fluent 2 light/dark defaults with nested cards, WCAG 2.2 AA contrast, and strict CSP compliance

### Incremental Delivery

1. Setup + Foundational (`T001`–`T012`) → clean generator baseline commit
2. User Story 1 (`T013`–`T024`) → verify, review, commit (MVP)
3. User Story 2 (`T025`–`T031`) → verify, review, commit (drift, determinism, fail-fast, contrast)
4. User Story 3 (`T032`–`T039`) → verify, review, commit (`UseDefaultStyles`, theme-free library, overrides)
5. User Story 4 (`T040`–`T045`) → verify, review, commit (`docs/theming.md`, `CHANGELOG.md`, zero-retired-keys scan)
6. Polish (`T046`–`T050`) → quickstart check, cleanup, final `-E2E -Wasm` gate, review, commit

---

## Notes

- `[P]` tasks touch different files with no ordering dependency (sized cleanly for up to 3 concurrent subagents)
- `[Story]` labels (`[US1]`–`[US4]`) appear ONLY on User Story phases (Phases 3–6)
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types/members
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`
- Hold `<VersionPrefix>` at `0.4.0` in `Directory.Build.props` (the `0.5.0` bump and release tag occur after Milestone `002`)
