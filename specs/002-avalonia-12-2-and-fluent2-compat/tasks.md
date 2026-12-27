---

description: "Task list for 002-avalonia-12-2-and-fluent2-compat"
---

# Tasks: Avalonia 12.2 Upgrade, Fluent2 Compatibility, and Gallery Theme Toggles

**Input**: Design documents from `/specs/002-avalonia-12-2-and-fluent2-compat/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/` (`package-and-theme-boundaries.md`, `dual-theme-and-sample-gate.md`, `gallery-theme-toggle-contract.md`), `quickstart.md`

**Tests**: Tests are MANDATORY for architecture invariants, dual-theme renderer compatibility, gallery Light/Dark toggling, strict CSP, and WCAG 2.2 AA accessibility (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., `US1`, `US2`, `US3`, `US4`)
- Exact file paths are included in every task description

## Path Conventions

- **Package & build configuration**: `Directory.Packages.props`, `Directory.Build.props`
- **Libraries**: `src/A2Ui.Avalonia/`, `src/A2Ui.Composer.Avalonia/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Samples**: `samples/A2Ui.Avalonia.Gallery/`, `samples/A2Ui.Avalonia.Shell/`, `samples/A2Ui.Avalonia.Composer.Host/`, `samples/A2Ui.Blazor.Gallery/`, `samples/A2Ui.Blazor.Gallery.Client/`
- **Docs**: `CHANGELOG.md`, `README.md`, `AGENTS.md`, `docs/theming.md`

## Phase 1: Setup & Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Lock in repository architecture invariants guarding zero `Avalonia.Themes.*` references on shipped Avalonia libraries and `net10.0` / `net10.0-browser` target frameworks before upgrading packages or toggling themes

**CRITICAL**: No user story work can begin until this phase is complete

- [X] T001 Add `ProjectFiles_AvaloniaLibraries_DoNotReferenceAvaloniaThemes` (banning any `Avalonia.Themes.*` `PackageReference` in `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` and `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`) and verify `net10.0` / `net10.0-browser` target framework invariants in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`, enforcing `contracts/package-and-theme-boundaries.md` §2–§3 and `data-model.md` (`Host Theme System.Kind`, `Host Theme System.PackageId`)
- [X] T002 Verification gate (Setup + Foundational): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T003 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T004 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Architecture invariants are guarded, verified, reviewed, and committed; user story implementation can begin

---

## Phase 3: User Story 1 - Avalonia `12.2.x` Upgrade on `.NET 10` Targets Without Theme Lock-In (Priority: P1) — MVP

**Goal**: Upgrade all 6 version-coupled Avalonia packages from `12.1.5` to `12.2.2` and register `Avalonia.Themes.Fluent2` (`12.2.2`) centrally for tests and samples only, keeping `net10.0` / `net10.0-browser` TFMs, AOT/browser portability, and zero `Avalonia.Themes.*` dependencies on shipped libraries

**Independent Test**: Restore, format-verify, build `A2Ui.slnx` and Debug sample diagnostics, publish full-trimmed `A2Ui.Avalonia.Composer.Host`, and run Tier 0/1/2/3 tests on Avalonia `12.2.2` with zero warnings and zero forced theme dependencies on shipped libraries

- [X] T005 [US1] Upgrade `Avalonia`, `Avalonia.Browser`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.Themes.Fluent`, and `Avalonia.Headless.XUnit` from `12.1.5` to `12.2.2` and add `Avalonia.Themes.Fluent2` at `12.2.2` (leaving `AvaloniaUI.DiagnosticsSupport` at `2.2.3`) in `Directory.Packages.props` per `contracts/package-and-theme-boundaries.md` §1 and `data-model.md` (`Host Theme System.PackageId`)
- [X] T006 [US1] Reconcile any Avalonia `12.2.2` compiler, analyzer, or API changes across `src/A2Ui.Avalonia/`, `src/A2Ui.Composer.Avalonia/`, `samples/A2Ui.Avalonia.*/`, `tests/A2Ui.Avalonia.Tests/`, and `tests/A2Ui.Composer.Tests/` (if any surface after `T005`), preserving `net10.0` / `net10.0-browser` TFMs, `<IsAotCompatible>true</IsAotCompatible>`, `<SupportedPlatform Include="browser" />`, `A2UiRowPanel` in `src/A2Ui.Avalonia/Catalog/Entries/LayoutCatalogEntries.cs`, and the Composer bridge protocol
- [X] T007 [P] [US1] Verify Debug builds of `samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj` and `samples/A2Ui.Avalonia.Shell/A2Ui.Avalonia.Shell.csproj` pass with zero warnings confirming `AvaloniaUI.DiagnosticsSupport` `2.2.3` compatibility on Avalonia `12.2.2`
- [X] T008 [US1] Verification gate (User Story 1): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings (confirming Release build, Tier 0/1/2 tests, full-trimmed `A2Ui.Avalonia.Composer.Host` publish, and Tier 3 WASM E2E)
- [X] T009 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T010 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional on Avalonia `12.2.2` across `.NET 10` desktop, web, and trimmed WASM hosts, verified, reviewed, and committed

---

## Phase 4: User Story 2 - Dual-Theme Compatibility Across `<FluentTheme/>`, `<Fluent2Theme/>`, and Custom Themes (Priority: P2)

**Goal**: Prove all 18 Basic Catalog `v1` controls render cleanly under both `<FluentTheme/>` and `<Fluent2Theme/>` (alone, without theme merging) in `Light` and `Dark` modes, plus custom overrides and `UseDefaultStyles = false`, adding targeted fallback brushes in `A2UiDefaultStyles.axaml` only where reproduced

**Independent Test**: Run the serialized headless `DualThemeCompatibilityTests` suite covering 18/18 controls × `{FluentTheme, Fluent2Theme} × {Light, Dark}` plus override and opt-out checks, alongside `DesignTokenTests` and `tools/A2Ui.TokenGen -- --check`

- [X] T011 [US2] Add `<PackageReference Include="Avalonia.Themes.Fluent2" />` (no inline version) to `tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj` per `contracts/package-and-theme-boundaries.md` §1
- [X] T012 [US2] Write TDD dual-theme headless test suite in `tests/A2Ui.Avalonia.Tests/Themes/DualThemeCompatibilityTests.cs` (serialized `[CollectionDefinition("DualTheme", DisableParallelization = true)]` swapping `Application.Current.Styles` inside `try`/`finally` under `PerAssembly`) covering all 18 Basic Catalog `v1` controls (`Text`, `Image`, `Icon`, `Video`, `AudioPlayer`, `Row`, `Column`, `List`, 1-/2-/3-level nested `Card`, `Tabs`/`TabItem`, `Modal`, `Divider`, `Button` across upstream `default`/`primary`/`borderless` + local `danger`, `TextField`/`TextBox`, `CheckBox`, `ChoicePicker`, `Slider`, `DateTimeInput`), consumer resource overrides, `UseDefaultStyles = false`, and `UseComposerTheme` across `{FluentTheme, Fluent2Theme} × {Light, Dark}` per `contracts/dual-theme-and-sample-gate.md` §1 and `data-model.md` (`Host Theme System.Kind`, `Host Theme System.UseDefaultStyles`, `Host Theme System.UseComposerTheme`, `Theme Variant.Mode`, `Theme Variant.AvaloniaValue`)
- [X] T013 [US2] If `T012` reproduces a real upstream Avalonia `12.2.2` missing-brush or contrast defect under `<Fluent2Theme/>` (such as `#22567`), add only minimal, consumer-overridable fallback brush entries in `src/A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml` per `contracts/dual-theme-and-sample-gate.md` §2 and `data-model.md` (`Fallback Brush Override.ResourceKey`, `Fallback Brush Override.TargetThemes`, `Fallback Brush Override.UpstreamIssue`, `Fallback Brush Override.OverridableByHost`, `Host Theme System.UseDefaultStyles`, `Host Theme System.UseComposerTheme`), keeping generated `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` untouched and `tests/A2Ui.Core.Tests/DesignTokenTests.cs` + `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` green (no-op if zero defects reproduce)
- [X] T014 [US2] Verification gate (User Story 2): `tools/verify.ps1` (or `bash tools/verify.sh`) and `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` pass with zero warnings
- [X] T015 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T016 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are independently functional, verified, reviewed, and committed

---

## Phase 5: User Story 3 - Sample `<Fluent2Theme/>` Adoption and Runtime Light/Dark Gallery Toggles (Priority: P3)

**Goal**: Evaluate each of the 3 Avalonia sample hosts independently on `<Fluent2Theme/>` (falling back per-sample to `<FluentTheme/>` with a documented upstream issue link if blocked) and add binary runtime Light/Dark toggles starting in `Light` mode to both `A2Ui.Avalonia.Gallery` and `A2Ui.Blazor.Gallery` (in-memory per page session on Blazor under strict CSP and WCAG 2.2 AA)

**Independent Test**: Run `GalleryParityTests`, `ShellParityTests`, `AvaloniaWasmComposerHostE2eTests` (compressed size `< 5,423,711` bytes), `RenderModeAndHydrationE2eTests`, `CspAndAccessibilityAxeE2eTests` (Light & Dark across `/server`, `/wasm`, `/auto`), and Debug builds of `Gallery` and `Shell`

- [X] T017 [P] [US3] *(Wave 1)* Add failing headless tests in `tests/A2Ui.Avalonia.Tests/GalleryParityTests.cs` merging `GalleryThemeResources` (from `samples/A2Ui.Avalonia.Gallery/Themes/GalleryThemeResources.axaml`) onto the test `Window.Resources` so `TestApp` never instantiates a second `Application`, verifying `A2Ui.Avalonia.Gallery` initial `Light` mode, single-click `ToggleThemeCommand` switching `Light` ↔ `Dark`, updated shell `ThemeDictionaries` (`GalleryBackground`, `GalleryText`, `GallerySurface`, `GallerySelectedItemBackground`) and `A2UiSurface` tokens, and clean rendering across all 79 golden examples per `contracts/gallery-theme-toggle-contract.md` §1 and `data-model.md` (`Theme Variant.AvaloniaValue`, `Gallery Theme Toggle State.State field`, `Gallery Theme Toggle State.Initial value`, `Gallery Theme Toggle State.Command / handler`, `Gallery Theme Toggle State.Toggle label`, `Gallery Theme Toggle State.Persistence`)
- [X] T018 [P] [US3] *(Wave 1)* Add failing Tier 2 Playwright + AxeCore E2E tests in `tests/A2Ui.Blazor.E2E.Tests/Suites/RenderModeAndHydrationE2eTests.cs` and `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` verifying `/server`, `/wasm`, and `/auto` initial `data-a2ui-theme="light"`, clicking `.gallery-theme-toggle` flips `<html data-a2ui-theme="dark">` and `aria-pressed="true"` with updated chrome and `A2UiSurface` colors, 0 CSP/console/page/AxeCore WCAG 2.2 AA violations in both Light and Dark modes, and route navigation or reload resets to `light` per `contracts/gallery-theme-toggle-contract.md` §2 and `data-model.md` (`Theme Variant.BlazorAttributeValue`, `Gallery Theme Toggle State.Initial value`, `Gallery Theme Toggle State.Persistence`)
- [X] T019 [P] [US3] *(Wave 1)* Evaluate `<Fluent2Theme/>` in `samples/A2Ui.Avalonia.Shell/A2Ui.Avalonia.Shell.csproj` and `samples/A2Ui.Avalonia.Shell/App.axaml` (adopt `<Fluent2Theme/>` if `ShellParityTests` and Debug/Release builds pass cleanly, or fall back to `<FluentTheme/>` with a documented upstream issue link) per `contracts/dual-theme-and-sample-gate.md` §3 and `data-model.md` (`Host Theme System.Kind`, `Sample Theme Adoption Decision.Sample Project`, `Sample Theme Adoption Decision.Theme Candidate`, `Sample Theme Adoption Decision.Allowed Outcomes`, `Sample Theme Adoption Decision.Fallback Requirement`)
- [X] T020 [P] [US3] *(Wave 1)* Evaluate `<Fluent2Theme/>` in `samples/A2Ui.Avalonia.Composer.Host/A2Ui.Avalonia.Composer.Host.csproj` and `samples/A2Ui.Avalonia.Composer.Host/App.cs` (adopt `new Fluent2Theme()` if full-trimmed `net10.0-browser` publish and `AvaloniaWasmComposerHostE2eTests` pass cleanly under `CompressedBudgetBytes = 5_423_711`, or fall back to `new FluentTheme()` with a documented upstream issue link) per `contracts/dual-theme-and-sample-gate.md` §3 and `data-model.md` (`Host Theme System.Kind`, `Sample Theme Adoption Decision.Sample Project`, `Sample Theme Adoption Decision.Theme Candidate`, `Sample Theme Adoption Decision.Allowed Outcomes`, `Sample Theme Adoption Decision.Fallback Requirement`)
- [X] T021 [US3] *(Wave 2 — after `T017` fails)* Update `samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj` and `samples/A2Ui.Avalonia.Gallery/App.axaml` to evaluate/adopt `<Fluent2Theme/>` (or document `<FluentTheme/>` fallback if blocked per `contracts/dual-theme-and-sample-gate.md` §3 and `data-model.md` `Host Theme System.Kind`, `Sample Theme Adoption Decision.Allowed Outcomes`, `Sample Theme Adoption Decision.Fallback Requirement`), switch `RequestedThemeVariant` from `"Dark"` to `"Light"`, and extract all 9 `Gallery*` brushes (including `GallerySelectedItemBackground`) into a mergeable `samples/A2Ui.Avalonia.Gallery/Themes/GalleryThemeResources.axaml` (with code-behind `GalleryThemeResources.axaml.cs` calling `AvaloniaXamlLoader.Load(this)`) with `Light` and `Dark` `ThemeDictionaries` merged by `App.axaml` per `contracts/gallery-theme-toggle-contract.md` §1 and `data-model.md` (`Theme Variant.Mode`, `Theme Variant.AvaloniaValue`)
- [X] T022 [US3] *(Wave 2 — after `T021`)* Add `IsDarkTheme` (default `false`), `ThemeToggleLabel`, `ActiveThemeVariant`, and `ToggleThemeCommand` to `samples/A2Ui.Avalonia.Gallery/ViewModels/GalleryViewModel.cs`, and wire the header Light/Dark toggle button and `RequestedThemeVariant` synchronization (with clean `UnwireViewModel()` cleanup) in `samples/A2Ui.Avalonia.Gallery/Views/GalleryWindow.axaml` and `samples/A2Ui.Avalonia.Gallery/Views/GalleryWindow.axaml.cs` per `contracts/gallery-theme-toggle-contract.md` §1 and `data-model.md` (`Gallery Theme Toggle State.State field`, `Gallery Theme Toggle State.Initial value`, `Gallery Theme Toggle State.Command / handler`, `Gallery Theme Toggle State.Toggle label`, `Gallery Theme Toggle State.Persistence`)
- [X] T023 [P] [US3] *(Wave 2 — after `T018` fails)* Set `<html lang="en" data-a2ui-theme="light">` in `samples/A2Ui.Blazor.Gallery/Components/App.razor`, create minimal CSP-safe ES module `samples/A2Ui.Blazor.Gallery/wwwroot/js/gallery-theme.js` exporting `setGalleryTheme`, and add WCAG 2.2 AA dark-mode chrome rules in `samples/A2Ui.Blazor.Gallery/wwwroot/css/gallery.css` per `contracts/gallery-theme-toggle-contract.md` §2 and `data-model.md` (`Theme Variant.Mode`, `Theme Variant.BlazorAttributeValue`)
- [X] T024 [US3] *(Wave 2 — after `T023`)* Implement binary in-memory `_isDarkTheme` (default `false`), `.gallery-theme-toggle` button with `aria-pressed`, `data-a2ui-theme` wrapper attribute, `OnAfterRenderAsync(firstRender: true)` `"light"` reset, and `IAsyncDisposable` JS module cleanup in `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor` per `contracts/gallery-theme-toggle-contract.md` §2 and `data-model.md` (`Gallery Theme Toggle State.State field`, `Gallery Theme Toggle State.Initial value`, `Gallery Theme Toggle State.Command / handler`, `Gallery Theme Toggle State.Toggle label`, `Gallery Theme Toggle State.Persistence`)
- [X] T025 [US3] Verification gate (User Story 3): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) plus Debug builds of `samples/A2Ui.Avalonia.Gallery/A2Ui.Avalonia.Gallery.csproj` and `samples/A2Ui.Avalonia.Shell/A2Ui.Avalonia.Shell.csproj` pass with zero warnings
- [X] T026 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T027 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently functional, verified, reviewed, and committed

---

## Phase 6: User Story 4 - `0.5.0` Lock-Step Release Preparation (Priority: P4)

**Goal**: Advance the 5 `lock-step:a2ui` packages to `0.5.0` while keeping the 3 preview Composer packages isolated at `0.1.0-preview.1`, finalize `CHANGELOG.md` `## [0.5.0]` combining Milestones 1 and 2, and align active documentation references to Avalonia `12.2.2`

**Independent Test**: Inspect `Directory.Build.props`, preview Composer `.csproj` files, `CHANGELOG.md`, `README.md`, `AGENTS.md`, and `docs/theming.md`; run `ArchitectureInvariantTests`, `DesignTokenTests`, and full `tools/verify.ps1 -E2E -Wasm`

- [X] T028 [US4] Bump `<VersionPrefix>` from `0.4.0` to `0.5.0` in `Directory.Build.props` and verify the 3 preview Composer projects (`src/A2Ui.Composer/A2Ui.Composer.csproj`, `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`, `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`) remain at `<VersionPrefix>0.1.0</VersionPrefix>` without `<LockStepTrain>` per `contracts/package-and-theme-boundaries.md` §4 and `data-model.md` (`Package Release Train.Train`, `Package Release Train.Tag / Property`, `Package Release Train.Projects`, `Package Release Train.0.4.0 Baseline`, `Package Release Train.Milestone 2 Target`)
- [X] T029 [P] [US4] Finalize `## [0.5.0]` in `CHANGELOG.md` consolidating Milestone 1 (Fluent 2 DTCG token pivot and `0.4.0` → `0.5.0` migration tables) and Milestone 2 (Avalonia `12.2.2` upgrade, dual-theme compatibility, per-sample `<Fluent2Theme/>` adoption/fallback outcomes, and Gallery Light/Dark toggles), keeping a clean `## [Unreleased]` header
- [X] T030 [P] [US4] Update active Avalonia `12.1.5` baseline references to `12.2.2` in `README.md` (lines 5, 13, 109) and `AGENTS.md` (line 38), and document `<Fluent2Theme/>` compatibility alongside `<FluentTheme/>` in `docs/theming.md`
- [X] T031 [US4] Verification gate (User Story 4): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) and `dotnet run --project tools/A2Ui.TokenGen/A2Ui.TokenGen.csproj -- --check` pass with zero warnings
- [X] T032 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T033 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All 4 user stories are complete, verified, reviewed, and committed; ready for final polish and `quickstart.md` sweep

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Final cross-cutting validation, upstream/scope diff audit, formatting cleanup, and closing gate

- [X] T034 Run all `specs/002-avalonia-12-2-and-fluent2-compat/quickstart.md` validation scenarios (including Debug builds of `samples/A2Ui.Avalonia.Gallery` and `samples/A2Ui.Avalonia.Shell`, `ArchitectureInvariantTests`, `DesignTokenTests`, and `git diff` audit confirming zero edits to `specification/`, `catalogs/basic/v1/`, `conformance/`, `A2UiRowPanel` in `src/A2Ui.Avalonia/Catalog/Entries/LayoutCatalogEntries.cs`, or Composer bridge protocol, and zero SpecKit planning IDs in C#/Razor/JS comments)
- [X] T035 Perform any minor formatting or code-clarity cleanup (`dotnet format A2Ui.slnx` / `dotnet format A2Ui.Wasm.slnx` if needed) without changing behavior
- [X] T036 Verification gate (Polish): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings
- [X] T037 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of any polish diff (or record clean no-op if no files changed)
- [X] T038 Auto-commit (Polish): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push (skip cleanly if Polish produced no file diffs)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup & Foundational (Phase 1–2)**: No dependencies — starts immediately (`T001`–`T004`)
- **User Story 1 (Phase 3, P1 — MVP)**: Depends on Phase 1–2 completion (`T005`–`T010`)
- **User Story 2 (Phase 4, P2)**: Depends on US1 (`12.2.2` packages restored) (`T011`–`T016`)
- **User Story 3 (Phase 5, P3)**: Depends on US2 (dual-theme compatibility confirmed before sample adoption) (`T017`–`T027`)
- **User Story 4 (Phase 6, P4)**: Depends on US3 (records final per-sample `<Fluent2Theme/>` adoption/fallback outcomes in `CHANGELOG.md`) (`T028`–`T033`)
- **Polish (Phase 7)**: Depends on US4 completion (`T034`–`T038`)

### Within Each User Story

- Tests written FIRST so they fail before implementation (`T012`, `T017`, `T018`)
- Package/dependency updates before code/test compilation (`T005`, `T011`)
- Verification gate → fresh-context review gate → explicit-path auto-commit before moving to the next phase

### Parallel Opportunities (Up to 3 Subagents)

- **Phase 3 (US1)**: Run `T007` (Debug builds check) in parallel with any non-overlapping cleanup during `T006` once `T005` finishes
- **Phase 5 (US3 — two waves, up to 3 parallel subagents per wave)**:
  - Wave 1 (tests first + independent sample evaluations): `T017` (`GalleryParityTests.cs`), `T018` (`A2Ui.Blazor.E2E.Tests`), and `T019` (`Shell`) / `T020` (`Composer.Host`)
  - Wave 2 (gallery implementations after Wave 1 tests fail): `T021` → `T022` (`Avalonia.Gallery`) in parallel with `T023` → `T024` (`Blazor.Gallery`)
- **Phase 6 (US4)**: Run `T028` (`Directory.Build.props`), `T029` (`CHANGELOG.md`), and `T030` (`README.md`, `AGENTS.md`, `docs/theming.md`) in parallel (3 independent doc/config streams once US3 outcomes are known)

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1–2: Setup + Foundational (`T001`–`T004`)
2. Complete Phase 3: User Story 1 (`T005`–`T010`)
3. **STOP and VALIDATE**: Confirm Avalonia `12.2.2` compiles, trims, and passes Tier 0/1/2/3 on `.NET 10` targets with zero forced library theme dependencies

### Incremental Delivery

1. Setup + Foundational → architecture invariant baseline committed
2. US1 (P1) → Avalonia `12.2.2` upgrade verified and committed (MVP)
3. US2 (P2) → Dual-theme (`FluentTheme` + `Fluent2Theme`) compatibility verified and committed
4. US3 (P3) → Per-sample `<Fluent2Theme/>` adoption/fallback + Light/Dark Gallery toggles verified and committed
5. US4 (P4) → `0.5.0` lock-step release bump, changelog, and doc alignment committed
6. Polish → `quickstart.md` sweep and final gate

---

## Notes

- `[P]` tasks touch different files with no ordering dependency
- `[Story]` label maps each task to its user story (`US1`–`US4`)
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types/members
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`
- Do NOT replace `A2UiRowPanel` with `FlexPanel` or modify the Composer bridge protocol
- Do NOT edit generated `src/A2Ui.Avalonia/Themes/A2UiTokens.axaml` or `A2UiComposerTokens.axaml` by hand
- Do NOT reference `Avalonia.Themes.*` from `src/A2Ui.Avalonia/A2Ui.Avalonia.csproj` or `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj`

## Phase 8: Convergence

- [X] T039 Verify all 79 golden examples render without errors in Light and Dark modes (with `GalleryThemeResources` merged) in `tests/A2Ui.Avalonia.Tests/GalleryParityTests.cs` per FR-007 / contracts/gallery-theme-toggle-contract.md §1 (partial)
- [X] T040 Add a headless test instantiating `GalleryWindow` directly with `GalleryThemeResources` merged to verify `OnDataContextChanged`, `OnViewModelPropertyChanged`, `ApplyThemeVariant`, and `UnwireViewModel` Light/Dark synchronization in `tests/A2Ui.Avalonia.Tests/GalleryParityTests.cs` per contracts/gallery-theme-toggle-contract.md §1 (partial)
