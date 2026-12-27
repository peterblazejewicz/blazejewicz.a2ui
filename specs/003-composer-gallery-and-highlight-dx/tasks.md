---

description: "Task list for 003-composer-gallery-and-highlight-dx"
---

# Tasks: Composer Gallery Coverage, Component Highlighting, Theme Presets, and Node.js LTS Governance

**Input**: Design documents from `/specs/003-composer-gallery-and-highlight-dx/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/` (`basic-catalog-composer-data-contract.md`, `highlight-and-preset-contract.md`, `node-pin-and-release-contract.md`), `quickstart.md`

**Tests**: Tests are MANDATORY for protocol/catalog payloads, highlight lifecycle, query-preset parsing, architecture/tooling-pin invariants, and trimmed WASM E2E verification (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies; structured for up to 3 concurrent subagents per wave)
- **[Story]**: Which user story this task belongs to (e.g., `US1`, `US2`, `US3`, `US4`, `US5`)
- Exact file paths are included in every task description

## Path Conventions

- **Tooling / CI**: `.nvmrc`, `.github/workflows/composer-nightly.yml`, `tools/verify-real-composer.mjs`
- **Libraries**: `src/A2Ui.Composer/`, `src/A2Ui.Composer.Blazor/`, `src/A2Ui.Composer.Avalonia/`
- **Samples**: `samples/A2Ui.Blazor.Composer.Host/`, `samples/A2Ui.Avalonia.Composer.Host/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Docs**: `docs/composer-dx.md`, `docs/theming.md`, `CHANGELOG.md`, `AGENTS.md`, `README.md`

---

## Phase 1: Setup & Phase 2: Foundational (Baseline Readiness)

**Purpose**: Confirm a clean, passing baseline on `feat/milestone-003` and read-only upstream authorities before starting User Story 1 (no code edits, no commit)

**CRITICAL**: No user story work can begin until this baseline check succeeds

- [X] T001 Verify clean baseline on `feat/milestone-003` (`git status --short`), run `tools/verify.ps1` (or `bash tools/verify.sh`), and confirm read-only `catalogs/basic/v1/catalog.json` (18 components) and `tests/composer-pin.json` (`nodeVersion: "24"`, commit `00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee`) match `plan.md`

**Checkpoint**: Baseline is verified clean; User Story 1 implementation can begin

---

## Phase 3: User Story 1 - Complete 18-Component Basic Catalog Gallery Usages, Curated Multi-Component Demos, and Custom-Catalog Merge Helper (Priority: P1) — MVP

**Goal**: Eliminate duplicated catalog/demo/usage setup between both WASM Composer hosts by extracting a reusable, non-mutating `BasicCatalogComposerData` helper covering all 18 Basic Catalog `v1` `ComponentUsages`, 5 curated `Demos` (retaining `"Interactive Button"` and `"Profile Form"`), and additive custom `@catalogId` merging

**Independent Test**: Run `BasicCatalogComposerDataTests` and Tier 3 WASM E2E (`BlazorWasmComposerHostE2eTests`, `AvaloniaWasmComposerHostE2eTests`) confirming `GET_COMPONENT_USAGES` returns all 18 Basic Catalog `v1` components, `GET_DEMOS` returns all 5 curated demos cleanly within compressed transfer budgets, and additive custom `@catalogId` merging leaves defaults unmutated

- [X] T002 [US1] Write TDD unit tests in `tests/A2Ui.Composer.Tests/BasicCatalogComposerDataTests.cs` covering all 18 Basic Catalog `v1` usages, all 5 curated demos (`"Interactive Button"`, `"Profile Form"`, `"Validated Signup Form"`, `"Tabs, List & Modal"`, `"Media & Icons Showcase"`), `MediaUrlPolicy` compliance (no `image/svg+xml`), `PopulateBasicCatalogDefaults`, and non-mutating additive `MergeCustomCatalog` per `contracts/basic-catalog-composer-data-contract.md` and `data-model.md` (`BasicCatalogComposerData.ComponentUsages`, `BasicCatalogComposerData.Demos`, `BasicCatalogComposerData.MergeCustomCatalog(catalogSchema, demos, componentUsages)`)
- [X] T003 [US1] Implement `BasicCatalogComposerData` (`CreateDefaultDemos`, `CreateDefaultComponentUsages` returning `IReadOnlyDictionary<string, ComposerComponentUsage>`, `PopulateBasicCatalogDefaults`, `MergeCustomCatalog`) with freshly cloned JSON templates and offline/CSP-safe media URIs in `src/A2Ui.Composer/BasicCatalogComposerData.cs` per `contracts/basic-catalog-composer-data-contract.md` and `data-model.md` (`BasicCatalogComposerData.ComponentUsages`, `BasicCatalogComposerData.Demos`, `BasicCatalogComposerData.MergeCustomCatalog(catalogSchema, demos, componentUsages)`)
- [X] T004 [P] [US1] Refactor `samples/A2Ui.Blazor.Composer.Host/ComposerHostCatalogData.cs` to delegate default catalog, demo, and component usage setup to `BasicCatalogComposerData.PopulateBasicCatalogDefaults` (removing duplicated JSON builders) per `contracts/basic-catalog-composer-data-contract.md`
- [X] T005 [P] [US1] Refactor `samples/A2Ui.Avalonia.Composer.Host/Program.cs` to delegate default catalog, demo, and component usage setup to `BasicCatalogComposerData.PopulateBasicCatalogDefaults` (removing duplicated JSON builders) per `contracts/basic-catalog-composer-data-contract.md`
- [X] T006 [P] [US1] Update `tests/A2Ui.Wasm.E2E.Tests/Suites/BlazorWasmComposerHostE2eTests.cs` and `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` to assert all 18 Basic Catalog `v1` keys in `COMPONENT_USAGES` and all 5 curated demos in `DEMOS` while staying within existing compressed transfer budgets (`< 2,240,049` bytes Blazor; `< 5,423,711` bytes Avalonia)
- [X] T007 [US1] Verification gate (User Story 1): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings
- [X] T008 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T009 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional, verified, reviewed, and committed

---

## Phase 4: User Story 2 - End-to-End Component Highlighting (`HIGHLIGHT_COMPONENT`) Across Both Renderers (Priority: P2)

**Goal**: Default `SupportsHighlight = true` in `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` (keeping bare `A2UiComposerOptions.SupportsHighlight = false`) and wire zero-layout-shift `HIGHLIGHT_COMPONENT` end-to-end across both `A2UiComposerHost` controls with strict CSP in Blazor and `AdornerLayer` in Avalonia

**Independent Test**: Run `ComposerBridgeSessionTests`, `ComposerHostIntegrationTests` (bUnit + headless Avalonia), and Tier 3 WASM E2E (`BlazorWasmComposerHostE2eTests`, `AvaloniaWasmComposerHostE2eTests`) confirming `supportsHighlight: true` advertisement, highlight set/label/move/clear/surface-removal/unknown-target lifecycle, zero layout shift, and zero CSP/page/console errors

- [X] T010 [P] [US2] Update TDD DI registration tests in `tests/A2Ui.Composer.Tests/ComposerBridgeSessionTests.cs` (`AddA2UiComposer` defaults `SupportsHighlight` to `false`; `AddA2UiComposerBlazor` and `AddA2UiComposerAvalonia` default `SupportsHighlight` to `true` before caller `configure` and allow opt-out to `false`) per `contracts/highlight-and-preset-contract.md` §1
- [X] T011 [P] [US2] Add TDD bUnit and headless Avalonia `HIGHLIGHT_COMPONENT` lifecycle tests in `tests/A2Ui.Composer.Tests/ComposerHostIntegrationTests.cs` (valid target with and without escaped plain-text label, HTML-metacharacter and long label case e.g. `<b>Label</b>`, multi-surface `s1` vs. `s2` disambiguation, move highlight, explicit clear payload, deleted/replaced surface, unknown target, and `host.Content` staying `StackPanel` on Avalonia) per `contracts/highlight-and-preset-contract.md` §2–§3 and `data-model.md` (`ComposerHighlightEventArgs.SurfaceId`, `ComposerHighlightEventArgs.ComponentId`, `ComposerHighlightEventArgs.Label`)
- [X] T012 [P] [US2] Update `src/A2Ui.Composer.Blazor/DependencyInjection/A2UiComposerBlazorServiceCollectionExtensions.cs` and `src/A2Ui.Composer.Avalonia/DependencyInjection/A2UiComposerAvaloniaServiceCollectionExtensions.cs` to set `SupportsHighlight = true` prior to invoking the caller's optional `configure` delegate per `contracts/highlight-and-preset-contract.md` §1
- [X] T013 [P] [US2] Wire Blazor strict-CSP zero-layout-shift highlighting across `src/A2Ui.Composer.Blazor/Components/A2UiComposerHost.razor`, `src/A2Ui.Composer.Blazor/Components/A2UiComposerHost.razor.cs` (subscribing `HighlightRequested`, clearing on surface removal/`DisposeAsync`, lazy `setHighlight` interop when dirty), `src/A2Ui.Composer.Blazor/wwwroot/js/a2ui-composer-blazor.js` (exact attribute equality matching), `src/A2Ui.Composer.Blazor/wwwroot/css/a2ui-composer-host.css` (`outline` + `::after attr(data-a2ui-highlight-label)`), and `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html` per `contracts/highlight-and-preset-contract.md` §2 and `data-model.md` (`ComposerHighlightEventArgs.SurfaceId`, `ComposerHighlightEventArgs.ComponentId`, `ComposerHighlightEventArgs.Label`)
- [X] T014 [P] [US2] Wire Avalonia `AdornerLayer` zero-layout-shift highlighting and read-only `ActiveHighlight` (`ComposerHighlightEventArgs?`) in `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs` (matching `AutomationProperties.GetAutomationId`, `AdornerLayer.SetAdorner`, `AdornerLayer.SetIsClipEnabled(false)`, non-hit-testable `2px` border + ellipsis `TextBlock` badge, full cleanup on switch/clear/unknown/surface removal/replacement/`Dispose`, keeping `Content` as `_surfacePanel`) per `contracts/highlight-and-preset-contract.md` §3 and `data-model.md` (`ComposerHighlightEventArgs.SurfaceId`, `ComposerHighlightEventArgs.ComponentId`, `ComposerHighlightEventArgs.Label`)
- [X] T015 [US2] Add Tier 3 WASM E2E checks for `supportsHighlight: true` on `RENDERER_READY` and `HIGHLIGHT_COMPONENT` (valid + HTML-metacharacter label case, multi-surface disambiguation, zero layout shift, move, clear, unknown target, 0 CSP/page/console errors) in `tests/A2Ui.Wasm.E2E.Tests/Suites/BlazorWasmComposerHostE2eTests.cs` and `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs`
- [X] T016 [US2] Verification gate (User Story 2): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings
- [X] T017 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T018 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are independently functional, verified, reviewed, and committed

---

## Phase 5: User Story 3 - Runtime Theme Preset Switching (`?preset=fluent2|composer`) and Custom Composer Theme-Swapping Documentation (Priority: P3)

**Goal**: Support `?preset=fluent2|composer` (defaulting to `fluent2`, first occurrence on duplicates, orthogonal to `SET_THEME`, preserving `?origin=`) in both WASM Composer hosts under strict CSP, and document preset switching plus custom theme swapping in `docs/theming.md`

**Independent Test**: Run `ComposerThemePresetParserTests` and Tier 3 WASM E2E across default/omitted, `?preset=fluent2`, `?preset=composer`, mixed-case, unknown fallback, `?origin=` preservation, and `SET_THEME` light/dark toggling with zero CSP violations

- [X] T019 [P] [US3] Write TDD parser unit tests in `tests/A2Ui.Composer.Tests/ComposerThemePresetParserTests.cs` covering missing, empty, `fluent2`, `composer`, mixed-case, unknown fallback, duplicate `?preset=` first-occurrence rule, malformed URI, and `?origin=` coexistence per `contracts/highlight-and-preset-contract.md` §4 and `data-model.md` (`ComposerThemePreset.Fluent2`, `ComposerThemePreset.Composer`)
- [X] T020 [US3] Implement pure-BCL `ComposerThemePreset` and `ComposerThemePresetParser` (`ParseFromUri`, `ParsePresetValue`) in `src/A2Ui.Composer/ComposerThemePreset.cs` per `contracts/highlight-and-preset-contract.md` §4 and `data-model.md` (`ComposerThemePreset.Fluent2`, `ComposerThemePreset.Composer`)
- [X] T021 [P] [US3] Add strict-CSP external ES module `samples/A2Ui.Blazor.Composer.Host/wwwroot/js/preset-init.js` (first-occurrence `URLSearchParams.get("preset")`, `<html data-a2ui-preset>`, conditional `a2ui-composer.css` insertion before `css/host.css`) and update `samples/A2Ui.Blazor.Composer.Host/wwwroot/index.html` (remove static `a2ui-composer.css` link, load `preset-init.js`) per `contracts/highlight-and-preset-contract.md` §4
- [X] T022 [P] [US3] Update `samples/A2Ui.Avalonia.Composer.Host/Program.cs` (parse `args[0]` via `ComposerThemePresetParser.ParseFromUri` to assign `avaloniaOptions.UseComposerTheme`) and `samples/A2Ui.Avalonia.Composer.Host/wwwroot/main.js` (mirror `data-a2ui-preset` on `<html>`) per `contracts/highlight-and-preset-contract.md` §4
- [X] T023 [P] [US3] Document `?preset=fluent2|composer` and custom Composer theme swapping (unlayered Blazor CSS / omitting `a2ui-default.css`, Avalonia `ResourceDictionary` / `UseDefaultStyles = false`) in `docs/theming.md` per `contracts/highlight-and-preset-contract.md` §5
- [X] T024 [US3] Extend `tests/A2Ui.Wasm.E2E.Tests/Fixtures/WasmStaticHostServer.cs` (optional `preset` query parameter helper), `tests/A2Ui.Wasm.E2E.Tests/Suites/BlazorWasmComposerHostE2eTests.cs`, and `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs` to verify default `fluent2` (and no `a2ui-composer.css` fetch on Blazor), `?preset=composer`, unknown fallback, `?origin=` preservation, `SET_THEME` orthogonality, and 0 CSP violations
- [X] T025 [US3] Verification gate (User Story 3): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings
- [X] T026 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T027 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently functional, verified, reviewed, and committed

---

## Phase 6: User Story 4 - Locked Node.js LTS Governance for Composer Tooling and Local Composer DX Guide (Priority: P4)

**Goal**: Pin local `nvm` auto-switching DX via root `.nvmrc` (`24`), switch `.github/workflows/composer-nightly.yml` to `node-version-file: .nvmrc` (no `package.json` added), enforce pin parity in `ArchitectureInvariantTests.cs`, keep core `.NET` builds Node-free, and publish `docs/composer-dx.md`

**Independent Test**: Run `ArchitectureInvariantTests.NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` and pure-.NET `tools/verify.ps1` + `A2Ui.TokenGen -- --check` (zero Node.js dependency); verify `docs/composer-dx.md` covers all required topics

- [ ] T028 [US4] Add TDD invariant test `NodeToolingPin_MatchesNvmrcComposerPinAndWorkflows` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` validating `.nvmrc`, `tests/composer-pin.json` `nodeVersion`, every `actions/setup-node` step in `.github/workflows/*.yml` (`with.node-version-file`), and any future repo-managed `package.json` (`engines.node` / `engines.npm`) per `contracts/node-pin-and-release-contract.md` §1 and `data-model.md` (`NodeToolingPin.Nvmrc`, `NodeToolingPin.ComposerPinNodeVersion`, `NodeToolingPin.WorkflowNodeVersionFile`, `NodeToolingPin.PackageJsonEngines`)
- [ ] T029 [P] [US4] Create root `.nvmrc` containing `24\n` (LF-terminated) for local `nvm` auto-switching DX per `contracts/node-pin-and-release-contract.md` §1 and `data-model.md` (`NodeToolingPin.Nvmrc`)
- [ ] T030 [P] [US4] Update `.github/workflows/composer-nightly.yml` so `actions/setup-node@v4` uses `node-version-file: .nvmrc` (removing manual `node_ver` output extraction) per `contracts/node-pin-and-release-contract.md` §1 and `data-model.md` (`NodeToolingPin.WorkflowNodeVersionFile`)
- [ ] T031 [P] [US4] Create `docs/composer-dx.md` concisely covering `.nvmrc` (`nvm use`, Node 24 Maintenance LTS through 2028-04-30), local hosts, `?preset=fluent2|composer`, custom theme swapping (linking `docs/theming.md`), Chrome 142+ Local Network Access (`loopback-network`) prompt behavior, and Layer 4 `tools/verify-real-composer.mjs` per `contracts/node-pin-and-release-contract.md` §2
- [ ] T032 [US4] Verification gate (User Story 4): `tools/verify.ps1` (or `bash tools/verify.sh`) and `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` pass with zero warnings (confirming pure-.NET core independence)
- [ ] T033 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T034 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–4 are independently functional, verified, reviewed, and committed

---

## Phase 7: User Story 5 - Preview Composer Package Release Preparation (`0.2.0-preview.1`) Without Lock-Step Train Coupling (Priority: P5)

**Goal**: Advance the 3 preview Composer packages from `0.1.0-preview.1` to `0.2.0-preview.1` outside `lock-step:a2ui` (leaving `Directory.Build.props` at `0.5.0`), update `CHANGELOG.md`, `AGENTS.md`, and `README.md`, and keep `tools/verify-real-composer.mjs` aligned with the expanded demos/usages

**Independent Test**: Inspect all 3 preview Composer `.csproj` files, `Directory.Build.props`, `CHANGELOG.md`, `AGENTS.md`, and `README.md`; run `ArchitectureInvariantTests` and `tools/verify.ps1 -Wasm`

- [ ] T035 [P] [US5] Bump `<VersionPrefix>` from `0.1.0` to `0.2.0` (keeping `<VersionSuffix>preview.1</VersionSuffix>` and omitting `<LockStepTrain>`) in `src/A2Ui.Composer/A2Ui.Composer.csproj`, `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`, and `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj` while leaving `Directory.Build.props` at `0.5.0` per `contracts/node-pin-and-release-contract.md` §3 and `data-model.md` (`PreviewComposerPackageMetadata.Train`, `PreviewComposerPackageMetadata.LockStepTrain`, `PreviewComposerPackageMetadata.Version`)
- [ ] T036 [P] [US5] Update `CHANGELOG.md` (add `0.2.0-preview.1` preview Composer release notes), `AGENTS.md` (line 40 `0.1.0-preview.1` → `0.2.0-preview.1`), and `README.md` (preview Composer version refs + link to `docs/composer-dx.md`) per `contracts/node-pin-and-release-contract.md` §3
- [ ] T037 [P] [US5] Update `tools/verify-real-composer.mjs` to retain `"Interactive Button"` and `"Profile Form"` assertions while checking expanded demo count (`>= 5`) and Gallery coverage cleanly per `contracts/node-pin-and-release-contract.md` §3
- [ ] T038 [US5] Verification gate (User Story 5): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`) passes with zero warnings
- [ ] T039 [US5] Review gate (User Story 5): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T040 [US5] Auto-commit (User Story 5): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All 5 user stories are complete, verified, reviewed, and committed

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Final `quickstart.md` validation sweep, scope/hygiene audit, and closing gate

- [ ] T041 Run `quickstart.md` validation sweep verifying zero edits to `specification/`, `catalogs/basic/v1/`, `conformance/`, and `.specify/memory/constitution.md`, zero `package.json`, zero `.github/workflows/pages.yml`, zero planning IDs in source comments, and run optional Layer 4 `node tools/verify-real-composer.mjs` (plus manual Chromium Chrome 142+ LNA note check if Composer build/browser available; record exact outcome or skip reason)
- [ ] T042 Verification gate (Polish): `tools/verify.ps1 -Wasm` (or `bash tools/verify.sh --wasm`; add `-E2E`/`--e2e` if any shared `A2Ui.Blazor` files changed) passes with zero warnings
- [ ] T043 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the polish diff (skip if no files changed during Polish); fix blocking findings and re-run the verification gate
- [ ] T044 Auto-commit (Polish): if Polish modified any tracked files, verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 & 2 (Setup / Foundational)**: No dependencies — starts immediately (`T001`)
- **Phase 3 (US1 — P1, MVP)**: Depends on `T001`
- **Phase 4 (US2 — P2)**: Depends on US1 commit (`T009`) for clean sequential vertical-slice history; code only touches DI/host highlight paths
- **Phase 5 (US3 — P3)**: Depends on US2 commit (`T018`); touches `ComposerThemePreset.cs`, `index.html`, `Program.cs`, `main.js`, `docs/theming.md`, and WASM E2E tests
- **Phase 6 (US4 — P4)**: Depends on US3 commit (`T027`); touches `.nvmrc`, `composer-nightly.yml`, `ArchitectureInvariantTests.cs`, and `docs/composer-dx.md`
- **Phase 7 (US5 — P5)**: Depends on US4 commit (`T034`); bumps preview `.csproj` versions, docs (`CHANGELOG.md`, `AGENTS.md`, `README.md`), and `tools/verify-real-composer.mjs`
- **Phase 8 (Polish)**: Depends on US5 commit (`T040`)

### Within Each User Story

- TDD tests MUST be written and confirmed failing before production code edits
- Verification gate → fresh-context Review gate → explicit-path Auto-commit before advancing to the next phase

### Parallel Opportunities (Up to 3 Concurrent Subagents per Wave)

- **US1**: After `T002` + `T003`, run `T004` (`Blazor` host), `T005` (`Avalonia` host), and `T006` (`WASM E2E` suites) in parallel (3 subagents)
- **US2**: Wave 1 (TDD): `T010` + `T011` in parallel; Wave 2 (impl): `T012` (DI defaults), `T013` (Blazor highlight), and `T014` (Avalonia `AdornerLayer` highlight) in parallel (3 subagents), followed by `T015`
- **US3**: After `T019` + `T020`, run `T021` (Blazor `preset-init.js`), `T022` (Avalonia `Program.cs` + `main.js`), and `T023` (`docs/theming.md`) in parallel (3 subagents), followed by `T024`
- **US4**: After `T028` (failing invariant test), run `T029` (`.nvmrc`), `T030` (`composer-nightly.yml`), and `T031` (`docs/composer-dx.md`) in parallel (3 subagents)
- **US5**: Run `T035` (`.csproj` bumps), `T036` (`CHANGELOG.md`/`AGENTS.md`/`README.md`), and `T037` (`tools/verify-real-composer.mjs`) in parallel (3 subagents)

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1 & 2 (`T001`) baseline verification
2. Complete Phase 3 (`T002`–`T009`): `BasicCatalogComposerData`, 18/18 usages, 5 curated demos, non-mutating custom merge
3. **STOP and VALIDATE**: Confirm both WASM Composer hosts pass Tier 3 E2E with 18/18 usages and 5 demos

### Incremental Delivery

1. Baseline (`T001`) → verified starting point
2. US1 (`T002`–`T009`) → verify, review, commit (MVP)
3. US2 (`T010`–`T018`) → verify, review, commit (`HIGHLIGHT_COMPONENT` + `SupportsHighlight` DI defaults)
4. US3 (`T019`–`T027`) → verify, review, commit (`?preset=fluent2|composer` + custom theme-swapping docs)
5. US4 (`T028`–`T034`) → verify, review, commit (`.nvmrc` + CI pin + parity test + `docs/composer-dx.md`)
6. US5 (`T035`–`T040`) → verify, review, commit (`0.2.0-preview.1` + release docs + `verify-real-composer.mjs`)
7. Polish (`T041`–`T044`) → `quickstart.md` sweep + final gate

---

## Notes

- `[P]` tasks touch distinct files with zero ordering dependency — dispatch up to 3 subagents per parallel wave
- `[Story]` labels (`US1`–`US5`) map every story task directly to `spec.md`; Setup/Foundational and Polish carry no story label
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types (`ComposerDemo`, `ComposerComponentUsage`, `MediaUrlPolicy`, `A2UiProtocol.BasicCatalogIdV10`, `A2UiRenderer.ApplyAutomationId`)
- Do NOT write SpecKit planning IDs or filenames (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments
- One auto-commit per completed vertical slice, staged by explicit path; never push, never use `--no-verify`
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`, and do NOT edit `.specify/memory/constitution.md`
- Mandatory `cupid` `guard` runs before the first edit in `/speckit-implement`; mandatory `cupid` `review` (`cupid-reviewer`) runs after `/speckit-implement`
