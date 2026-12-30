---

description: "Task list for Documentation Onboarding Fixes and Playground Polish"
---

# Tasks: Documentation Onboarding Fixes and Playground Polish

**Input**: Design documents from `/specs/011-docs-onboarding-fixes/`

**Prerequisites**: `plan.md` (required), `spec.md` (required for user stories), `research.md`, `data-model.md`, `contracts/`, `quickstart.md`

**Tests**: Tests are included per `.specify/memory/constitution.md` Principle III and `spec.md` (`FR-002`, `FR-004`, `FR-005`, `FR-011`–`FR-014`): failing tests and compiled fixtures are written first for the Avalonia/Blazor quick starts, Playground async `#payload=` race / heading split / default selection, and `GitHubPagesStaticSiteE2eTests`, and `Readme_DoesNotExceedMaximumLineCount` enforces the 140-line cap offline in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., `US1`, `US2`, `US3`, `US4`, `US5`)
- Include exact file paths in descriptions

## Path Conventions

- **Libraries & packaging**: `src/PackageReadme.md`, `tools/pack.ps1`, `tools/pack.sh`
- **Static showcase**: `site/index.html`, `site/images/` (all 4 existing PNGs retained)
- **Samples**: `samples/A2Ui.Gallery.Shared/`, `samples/A2Ui.Blazor.Gallery.Client/`, `samples/A2Ui.CustomCatalog.Sample*/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Docs**: `README.md`, `CONTRIBUTING.md`, `CHANGELOG.md`, `TELEMETRY.md`, `AGENTS.md`, `docs/getting-started.md`, `docs/architecture.md`, `docs/custom-catalogs.md`, `docs/theming.md`, `docs/visual-qa.md`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Baseline verification before editing documentation, fixtures, scripts, or Playground code.

- [X] T001 Verify clean baseline (`git status --short`) and confirm zero modifications to read-only upstream directories (`specification/`, `catalogs/basic/v1/`, `conformance/`)
- [X] T002 [P] Confirm `.specify/feature.json` points to `specs/011-docs-onboarding-fixes` and all design contracts exist under `specs/011-docs-onboarding-fixes/contracts/`

---

## Phase 2: Foundational (Blocking Prerequisites — README Line-Count Guardrail)

**Purpose**: Lock in the automated Tier 0 line-count invariant for `README.md` before any documentation rewrites begin.

**CRITICAL**: No user story work begins until this foundational guardrail is verified, reviewed, and committed.

- [X] T003 Add Tier 0 documentation hygiene test `Readme_DoesNotExceedMaximumLineCount` enforcing `README.md <= 140` lines in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` per `contracts/docs-and-static-site-invariants.md` §1
- [X] T004 Verification gate (Setup + Foundational): `pwsh -NoProfile -File tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings and `ArchitectureInvariantTests` green
- [X] T005 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T001`–`T004`, `contracts/docs-and-static-site-invariants.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T004`
- [X] T006 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Setup and Tier 0 README line-count guardrail are verified, reviewed, and committed.

---

## Phase 3: User Story 1 - Working, Compile-Checked Quick Starts for Avalonia and Blazor (Priority: P1 — MVP)

**Goal**: Make both the Avalonia and Blazor quick-start examples compile cleanly as real fixtures, fix the Blazor revisit duplicate-surface crash with a braced guard, remove obsolete anonymous `DataContext` advice, and keep all four snippet locations (`README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, and `GalleryHostCodeSamples`) verbatim identical.

**Independent Test**: Compile and render `MyApp.MainWindow` headless in `tests/A2Ui.Avalonia.Tests`, compile and render/dispose/re-render `HelloQuickstartPage` in `tests/A2Ui.Blazor.Tests`, and verify verbatim equality across fixtures, `GalleryHostCodeSamples`, `README.md`, `docs/getting-started.md`, and `src/PackageReadme.md`.

### Tests and Fixtures for User Story 1

- [X] T007 [P] [US1] Create folder-scoped `.editorconfig` (no `root = true`, `[*.cs]` `generated_code = true`), `MainWindow.axaml`, and `MainWindow.axaml.cs` (omitting unused `using Blazejewicz.A2Ui.Avalonia;`) in `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/` per `data-model.md` (`Quick-Start Snippet Pair.AvaloniaQuickstartAxaml`, `Quick-Start Snippet Pair.AvaloniaQuickstartCSharp`) and `contracts/quickstart-fixtures.md` §§1–2
- [X] T008 [P] [US1] Create `HelloQuickstartPage.razor` (using braced revisit guard `if (Surfaces.GetSurface("hello") is not null) { return; }`) in `tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/HelloQuickstartPage.razor` per `data-model.md` (`Quick-Start Snippet Pair.BlazorQuickstartRazor`) and `contracts/quickstart-fixtures.md` §§1–2
- [X] T009 [P] [US1] Update `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs` to compile and render `MyApp.MainWindow` headless and assert verbatim equality across `MainWindow.axaml`, `MainWindow.axaml.cs`, `GalleryHostCodeSamples`, `README.md`, `docs/getting-started.md`, and `src/PackageReadme.md` per `contracts/quickstart-fixtures.md` §3 (must fail before `T011`–`T014`)
- [X] T010 [P] [US1] Update `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs` to render `HelloQuickstartPage`, dispose it, and re-render it in the same scope without throwing, and assert verbatim equality across `HelloQuickstartPage.razor`, `GalleryHostCodeSamples`, `README.md`, `docs/getting-started.md`, and `src/PackageReadme.md` per `contracts/quickstart-fixtures.md` §3 (must fail before `T011`–`T014`)

### Implementation for User Story 1

- [X] T011 [US1] Update `BlazorQuickstartCSharp`, `BlazorQuickstartRazor`, `AvaloniaQuickstartCSharp`, and `AvaloniaQuickstartAxaml` constants in `samples/A2Ui.Gallery.Shared/Snippets/GalleryHostCodeSamples.cs` per `data-model.md` (`Quick-Start Snippet Pair.BlazorQuickstartCSharp`, `Quick-Start Snippet Pair.BlazorQuickstartRazor`, `Quick-Start Snippet Pair.AvaloniaQuickstartAxaml`, `Quick-Start Snippet Pair.AvaloniaQuickstartCSharp`) and `contracts/quickstart-fixtures.md` §2
- [X] T012 [P] [US1] Update quick-start snippets and Avalonia prerequisites (`Microsoft.Extensions.DependencyInjection`, `MyApp` namespace, Avalonia `12.2.2` minimum, host theme) in `README.md` per `contracts/quickstart-fixtures.md` §2 (keep prerequisite text concise so `README.md` stays `<= 140` lines until `T018` trims other sections in US2)
- [X] T013 [P] [US1] Update quick-start snippets, add Avalonia prerequisites (`Microsoft.Extensions.DependencyInjection`, `MyApp` namespace, Avalonia `12.2.2` minimum, host theme), and remove obsolete anonymous `DataContext` advice from §3.3 in `docs/getting-started.md` per `contracts/quickstart-fixtures.md` §2
- [X] T014 [P] [US1] Update quick-start snippets and Avalonia prerequisites in `src/PackageReadme.md` per `contracts/quickstart-fixtures.md` §2 (preserving NuGet CommonMark safety)
- [X] T015 [US1] Verification gate (User Story 1): `pwsh -NoProfile -File tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings, both `QuickstartSnippetTests` suites green, `GallerySharedServicesTests` green, and `README.md <= 140` lines
- [X] T016 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T007`–`T015`, `spec.md` US1/`FR-001`–`FR-004`, `contracts/quickstart-fixtures.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T015`
- [X] T017 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/.editorconfig`, `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml`, `tests/A2Ui.Avalonia.Tests/Fixtures/Quickstart/MainWindow.axaml.cs`, `tests/A2Ui.Avalonia.Tests/QuickstartSnippetTests.cs`, `tests/A2Ui.Blazor.Tests/Fixtures/Quickstart/HelloQuickstartPage.razor`, `tests/A2Ui.Blazor.Tests/QuickstartSnippetTests.cs`, `samples/A2Ui.Gallery.Shared/Snippets/GalleryHostCodeSamples.cs`, `README.md`, `docs/getting-started.md`, and `src/PackageReadme.md` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional, verified, reviewed, and committed.

---

## Phase 4: User Story 2 - Clear First-Time Onboarding Across README, Package README, and Landing Page (Priority: P1)

**Goal**: Make `README.md` (`<= 140` lines), `src/PackageReadme.md`, `docs/getting-started.md` install table, and `site/index.html` immediately understandable for first-time visitors while keeping live version checks, NuGet CommonMark safety, strict CSP, all 4 `site/images/` PNGs, and all `VerifyLandingPageAsync` invariants intact.

**Independent Test**: Run `tools/verify.ps1` (`README.md <= 140` lines, `ArchitectureInvariantTests` green) and assemble `_site/` + run `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) confirming CSP, `./composer/`, all 4 PNGs, and all 11 required body tokens.

### Implementation for User Story 2

- [X] T018 [P] [US2] Rewrite `README.md` (`<= 140` lines, zero emojis) in reader-first order: plain-language purpose (`"independent .NET implementation"`), pre-1.0 and not-yet-on-nuget.org status, two demo links (Playground + Composer with one-line explanation), light Fluent 2 screenshot pair only (retaining all 4 PNGs in `site/images/`), brief "why this project" without exclusivity claims, benefit-first highlights, `Version` install table without `lock-step:a2ui`, inline one-line definitions of `surface`, `catalog`, and `data model`, grouped Use/Extend/Contribute docs index without `AGENTS.md`, and credits/license per `contracts/docs-and-static-site-invariants.md` §1
- [X] T019 [P] [US2] Replace the `Train` column (`lock-step:a2ui`) with a version-agnostic `Status` column (`Pre-1.0` / `Preview`) in `src/PackageReadme.md` per `contracts/docs-and-static-site-invariants.md` §2 (preserving NuGet CommonMark safety)
- [X] T020 [P] [US2] Update the install table in `docs/getting-started.md` to rename `Train / Version` to `Version`, drop `lock-step:a2ui`, repeat not-yet-on-nuget.org status, and keep live versions (`0.8.0`, `0.2.0-preview.1`) per `contracts/docs-and-static-site-invariants.md` §1
- [X] T021 [P] [US2] Update `site/index.html` lead and install sections: plain-language opening removing `"trimmed"`, `"same-origin"`, `"Chrome Local Network Access prompts"`, and `Base URL: <code>{{SITE_BASE_URL}}</code>`; preserve `<a href="./composer/">`, exact meta CSP, all 4 `./images/*.png` elements, and all 11 `VerifyLandingPageAsync` tokens; replace `--source` local-feed install commands with two-source `nuget.config` per `data-model.md` (`Local Package Feed Configuration.Sources[0]`, `Local Package Feed Configuration.Sources[1]`, `Local Package Feed Configuration.InstallCommand`) and `contracts/docs-and-static-site-invariants.md` §3
- [X] T022 [US2] Verification gate (User Story 2): `pwsh -NoProfile -File tools/verify.ps1` passes with zero warnings (`README.md <= 140` lines, `ArchitectureInvariantTests` green) AND local static-site assembly (`tools/assemble-pages.ps1 -Output _site -BuildComposer`) + `Layer=PagesStaticSite` E2E (`tests/A2Ui.Wasm.E2E.Tests`) passes per `quickstart.md` §4
- [X] T023 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T018`–`T022`, `spec.md` US2/`FR-005`–`FR-010`, `contracts/docs-and-static-site-invariants.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T022`
- [X] T024 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only `README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, and `site/index.html` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are both independently functional, verified, reviewed, and committed.

---

## Phase 5: User Story 3 - Reliable Playground Share Links, Consistent Naming, and Rich v1.0 Default Screen (Priority: P2)

**Goal**: Preserve valid and invalid `#payload=` states across async catalog load, align the standalone Playground heading to `"A2UI Blazor Playground"` (keeping `"A2UI Blazor Gallery"` on hosted routes), and default both the standalone Playground and hosted multi-mode Blazor Gallery (`/server`, `/wasm`, `/auto`) to `v1_0/basic/login-form.json` (gallery heading `"Login Form"`, rendered card heading `"Welcome back"`).

**Independent Test**: Run `GalleryWorkspaceTests` (deterministic `TaskCompletionSource` race tests for valid/invalid `#payload=`, heading split, and `login-form.json` default) and `GitHubPagesStaticSiteE2eTests` (`Layer=PagesStaticSite`) including `/playground/#payload=...` persistence.

### Tests for User Story 3

- [X] T025 [P] [US3] Add failing deterministic bUnit tests in `tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs` using a `TaskCompletionSource`-backed `IGalleryExampleSource` covering valid `#payload=` async preservation, invalid/oversized `#payload=` error banner preservation, `IsStandalonePlayground` `<h1>` heading split (`"A2UI Blazor Playground"` vs. `"A2UI Blazor Gallery"`), and `v1_0/basic/login-form.json` default selection (`"Login Form"` / `"Welcome back"`) per `contracts/playground-launch-state.md` §2 (must fail before `T027`)
- [X] T026 [P] [US3] Update `VerifyPlaygroundAsync` in `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` to assert `"A2UI Blazor Playground"`, `"Login Form"`, `"Welcome back"`, and end-to-end `/playground/#payload=...` persistence across `NetworkIdle` per `contracts/playground-launch-state.md` §2 (must fail before `T027`)

### Implementation for User Story 3

- [X] T027 [US3] Update `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor` to branch `<h1>` on `IsStandalonePlayground`, prefer `v1_0/basic/login-form.json` before falling back to `_examples.FirstOrDefault()`, and guard `SelectExample(initial)` with `!this._isCustomPayloadActive && this._payloadError is null` per `data-model.md` (`Playground Launch State.IsStandalonePlayground`, `Playground Launch State._examples`, `Playground Launch State._isCustomPayloadActive`, `Playground Launch State._payloadError`, `Playground Launch State.initial`) and `contracts/playground-launch-state.md` §1
- [X] T028 [US3] Verification gate (User Story 3): `pwsh -NoProfile -File tools/verify.ps1 -E2E -Wasm` passes with zero warnings AND local static-site assembly (`tools/assemble-pages.ps1 -Output _site -BuildComposer`) + `Layer=PagesStaticSite` E2E passes per `quickstart.md` §4
- [X] T029 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T025`–`T028`, `spec.md` US3/`FR-011`–`FR-014`, `contracts/playground-launch-state.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T028`
- [X] T030 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only `samples/A2Ui.Blazor.Gallery.Client/Components/GalleryWorkspace.razor`, `tests/A2Ui.Blazor.Tests/GalleryWorkspaceTests.cs`, `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs`, and `tests/A2Ui.Blazor.E2E.Tests/Suites/CspAndAccessibilityAxeE2eTests.cs` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently functional, verified, reviewed, and committed.

---

## Phase 6: User Story 4 - Complete, Reproducible Adopter Guides and Local Pack Instructions (Priority: P2)

**Goal**: Replace `--source` with two-source `nuget.config` in `tools/pack.{ps1,sh}` and `docs/getting-started.md`, fix interactive event and AG-UI streaming samples in `docs/getting-started.md`, complete `docs/custom-catalogs.md` and `docs/architecture.md`, document OS dark-mode opt-out and button-width parity gap, scope `TELEMETRY.md` per package, and add a plain-language summary to `CHANGELOG.md` `[0.8.0]`.

**Independent Test**: Run `tools/verify.ps1`, inspect `tools/pack.ps1 -Local -Out artifacts/local-feed` stderr vs. stdout output, and verify every updated guide against `src/`, `samples/`, and `catalogs/basic/v1/examples/`.

### Implementation for User Story 4

- [ ] T031 [P] [US4] Update stderr local-feed usage output in `tools/pack.ps1` to print a two-source `nuget.config` (`nuget.org` + `"$outDir"`) and `dotnet add package <id> --version <version>` without `--source` while keeping machine-readable stdout unchanged per `data-model.md` (`Local Package Feed Configuration.Sources[0]`, `Local Package Feed Configuration.Sources[1]`, `Local Package Feed Configuration.InstallCommand`, `Local Package Feed Configuration.PackStdout`) and `contracts/docs-and-static-site-invariants.md` §4
- [ ] T032 [P] [US4] Update stderr local-feed usage output in `tools/pack.sh` to match `tools/pack.ps1` (two-source `nuget.config` + no `--source`, stdout unchanged) per `data-model.md` (`Local Package Feed Configuration.Sources[0]`, `Local Package Feed Configuration.Sources[1]`, `Local Package Feed Configuration.InstallCommand`, `Local Package Feed Configuration.PackStdout`) and `contracts/docs-and-static-site-invariants.md` §4
- [ ] T033 [P] [US4] Update `docs/getting-started.md`: replace `--source` local-feed steps with two-source `nuget.config` per `data-model.md` (`Local Package Feed Configuration.Sources[0]`, `Local Package Feed Configuration.Sources[1]`, `Local Package Feed Configuration.InstallCommand`); note `<html data-a2ui-theme="light">` dark-mode opt-out in §2.1; replace text-only event surfaces in §§2.3 & 3.4 with the v1.0 interactive form (`Column`, `TextField`, `Button`, `Text`), `A2UiActionSerializer.Serialize(action, surface)` (with null check), and link to `catalogs/basic/v1/examples/`; fix AG-UI streaming lifecycle in §4 (`Start()` once, `await bridge.FlushAsync(ct)` per turn, `DisposeAsync()` at shutdown) and add the SSE `TOOL_CALL_START`/`TOOL_CALL_ARGS`/`TOOL_CALL_END` wire format noting JSON string escaping in `delta`
- [ ] T034 [P] [US4] Add the complete `MetricCard.razor`, `MetricCard.razor.cs`, `MetricCardCatalogEntry.cs`, and `@catalogId` JSON payload from `samples/A2Ui.CustomCatalog.Sample*` to `docs/custom-catalogs.md`
- [ ] T035 [P] [US4] Prepend a 3-sentence plain-language round-trip summary (agent message, surface state, rendered controls, user action back) above the diagram and echo the one-line definitions of `surface`, `catalog`, and `data model` in `docs/architecture.md`
- [ ] T036 [P] [US4] Document the Avalonia-versus-Blazor button-width difference in stretched columns (`Column(align: "stretch")`) as a known cross-renderer difference (noting the parity fix is tracked separately) in `docs/theming.md`
- [ ] T037 [P] [US4] Label per-package telemetry registrations (`A2UiTelemetry`, `A2UiBlazorTelemetry`, `A2UiAvaloniaTelemetry`, `A2UiAgUiTelemetry`, `AgUiTelemetry`) for single-renderer apps and name `OpenTelemetry.Extensions.Hosting` in `TELEMETRY.md`
- [ ] T038 [P] [US4] Prepend a 2–3 sentence plain-language summary (breaking changes first) to the `[0.8.0]` release entry in `CHANGELOG.md` without modifying earlier historical entries
- [ ] T039 [US4] Verification gate (User Story 4): `pwsh -NoProfile -File tools/verify.ps1` passes with zero warnings, and `pwsh -NoProfile -File tools/pack.ps1 -Local -Out artifacts/local-feed` prints two-source `nuget.config` without `--source` on stderr and clean `<id> <version>` lines on stdout per `quickstart.md` §3
- [ ] T040 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T031`–`T039`, `spec.md` US4/`FR-015`–`FR-023`, `contracts/docs-and-static-site-invariants.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T039`
- [ ] T041 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only `tools/pack.ps1`, `tools/pack.sh`, `docs/getting-started.md`, `docs/custom-catalogs.md`, `docs/architecture.md`, `docs/theming.md`, `TELEMETRY.md`, and `CHANGELOG.md` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–4 are independently functional, verified, reviewed, and committed.

---

## Phase 7: User Story 5 - Clear Contributor Onboarding and Separation of Human vs. Agent Rules (Priority: P3)

**Goal**: Make `CONTRIBUTING.md` welcoming and accurate for human contributors in a fresh clone, separate human rules from `AGENTS.md` agent workflows, extract visual QA and screenshot regeneration into `docs/visual-qa.md`, and update cross-references in `docs/theming.md`, `README.md`, and `AGENTS.md` §3.

**Independent Test**: Run `tools/verify.ps1` (`ArchitectureInvariantTests` scans `docs/visual-qa.md`, zero broken relative links, zero decorative emojis, `README.md <= 140` lines) and verify every prerequisite, command, and component path in `CONTRIBUTING.md`.

### Implementation for User Story 5

- [ ] T042 [P] [US5] Create `docs/visual-qa.md` extracting visual QA, unused-token allowlists, two-suite blind behavioral parity, `ThemeShowcaseMatrix`, Skia visual tests, `visual-diff.{ps1,sh}`, and screenshot regeneration from `CONTRIBUTING.md` §§5–6 per `data-model.md` (`Contributor Onboarding Reference.Artifact`, `Contributor Onboarding Reference.Audience`, `Contributor Onboarding Reference.Owns`, `Contributor Onboarding Reference.Cross-Links`) and `contracts/docs-and-static-site-invariants.md` §5
- [ ] T043 [US5] Update `CONTRIBUTING.md`: add `.NET 10` runtime + ASP.NET Core 10 runtime prerequisite, clearly separate human contributor rules from `AGENTS.md` agent workflows, add `specs/`, `.specify/`, and `.agents/` to repository map, add "Your first change" (sample run, `dotnet test tests/A2Ui.Blazor.Tests -- --filter-query "/*/*/BlazorControlCompositionTests/*"`, `--filter` warning, changelog expectations), add "Where things live" component table, explain normal `"Failed! - Total: 0"` output under `--ignore-exit-code 8`, define Test Tiers 0–3 once, and replace §§5–6 with a pointer to `docs/visual-qa.md` per `data-model.md` (`Contributor Onboarding Reference.Artifact`, `Contributor Onboarding Reference.Audience`, `Contributor Onboarding Reference.Owns`, `Contributor Onboarding Reference.Cross-Links`) and `contracts/docs-and-static-site-invariants.md` §5
- [ ] T044 [US5] Update cross-references to `docs/visual-qa.md` in `docs/theming.md`, `README.md` (keeping `<= 140` lines), and `AGENTS.md` §3 per `contracts/docs-and-static-site-invariants.md` §5 (after `T042`)
- [ ] T045 [US5] Verification gate (User Story 5): `pwsh -NoProfile -File tools/verify.ps1` passes with zero warnings (`ArchitectureInvariantTests` scans `docs/visual-qa.md`, zero broken relative links, zero decorative emojis, `README.md <= 140` lines)
- [ ] T046 [US5] Review gate (User Story 5): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against `T042`–`T045`, `spec.md` US5/`FR-024`–`FR-025`, `contracts/docs-and-static-site-invariants.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T045`
- [ ] T047 [US5] Auto-commit (User Story 5): verify `git status --short` has no unrelated changes, stage only `docs/visual-qa.md`, `CONTRIBUTING.md`, `docs/theming.md`, `README.md`, and `AGENTS.md` by explicit path, commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All five user stories are independently functional, verified, reviewed, and committed.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Full end-to-end validation across all tiers and final hygiene check.

- [ ] T048 Run all end-to-end validation scenarios in `specs/011-docs-onboarding-fixes/quickstart.md` (Tier 0/1 `tools/verify.ps1`, targeted MTP filter checks, `tools/pack.ps1 -Local -Out artifacts/local-feed`, optional clean-cache `nuget.config` smoke check, and local Pages assembly + `Layer=PagesStaticSite` E2E) and verify zero modifications under `specification/`, `catalogs/basic/v1/`, or `conformance/`
- [ ] T049 Perform any minor prose/formatting cleanup surfaced during `T048` without changing behavior, keeping `README.md <= 140` lines and zero decorative emojis
- [ ] T050 Verification gate (Polish): `pwsh -NoProfile -File tools/verify.ps1 -E2E -Wasm` plus local Pages `Layer=PagesStaticSite` E2E passes with zero warnings
- [ ] T051 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of any Polish diff (skip if `T049` made no file changes)
- [ ] T052 Auto-commit (Polish): if `T049` changed files, stage only those files by explicit path and commit cleanly (skip if no Polish edits were needed)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — starts immediately.
- **Foundational (Phase 2)**: Depends on Setup — blocks User Stories 1–5 so the `README.md <= 140` line guardrail is active before edits.
- **User Stories (Phases 3–7)**: Proceed sequentially in priority order (`US1` -> `US2` -> `US3` -> `US4` -> `US5`) so overlapping doc files (`README.md`, `docs/getting-started.md`, `src/PackageReadme.md`, `docs/theming.md`) are committed cleanly per vertical slice with zero merge conflicts.
- **Polish (Phase 8)**: Depends on completion of Phases 1–7.

### Within Each User Story

- Fixtures/tests MUST be written and fail before implementation (`US1`: `T007`–`T010` before `T011`–`T014`; `US3`: `T025`–`T026` before `T027`).
- Complete Verification gate -> Review gate -> Auto-commit before starting the next phase.

---

## Parallel Execution Examples

- **User Story 1**: Run `T007`, `T008`, `T009`, and `T010` in parallel (separate fixture/test files); after `T011`, run `T012`, `T013`, and `T014` in parallel (`README.md`, `docs/getting-started.md`, `src/PackageReadme.md`).
- **User Story 2**: Run `T018`, `T019`, `T020`, and `T021` in parallel (distinct files: `README.md`, `src/PackageReadme.md`, `docs/getting-started.md`, `site/index.html`).
- **User Story 3**: Run `T025` and `T026` in parallel (bUnit vs. WASM E2E test files).
- **User Story 4**: Run `T031`, `T032`, `T033`, `T034`, `T035`, `T036`, `T037`, and `T038` in parallel (8 distinct scripts/docs).
- **User Story 5**: Run `T042` and `T043` in parallel (separate files), then run `T044` once `docs/visual-qa.md` exists.

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1 (Setup) + Phase 2 (Foundational) — verify, review, commit.
2. Complete Phase 3 (User Story 1 — compiled Avalonia & Blazor quick starts + revisit guard) — verify, review, commit.
3. **STOP and VALIDATE**: Confirm both quick-start examples compile, render, and match across all 4 locations.

### Incremental Delivery

1. Setup + Foundational (`T001`–`T006`) -> automated `README.md <= 140` guardrail.
2. User Story 1 (`T007`–`T017`) -> compile-checked quick starts (MVP).
3. User Story 2 (`T018`–`T024`) -> reader-first `README.md`, `PackageReadme.md`, and `site/index.html`.
4. User Story 3 (`T025`–`T030`) -> `#payload=` fix, Playground heading split, and `login-form.json` default.
5. User Story 4 (`T031`–`T041`) -> `nuget.config`, event/AG-UI fixes, and adopter guide completions.
6. User Story 5 (`T042`–`T047`) -> `CONTRIBUTING.md` onboarding + `docs/visual-qa.md` extraction.
7. Polish (`T048`–`T052`) -> full cross-tier validation.

---

## Notes

- `[P]` tasks touch different files with no ordering dependency within the same phase.
- `[Story]` labels map every user-story task to `spec.md` (`US1`–`US5`).
- Search `src/` before adding helpers, constants, or validation checks; reuse existing types/members.
- Do NOT write SpecKit planning IDs or filenames (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments.
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`.
- Commit each vertical slice by explicit file path only; never use `git add -A`, `git add .`, `git commit -a`, `--no-verify`, or push.
