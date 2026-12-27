---

description: "Task list template for feature implementation"
---

# Tasks: [FEATURE NAME]

**Input**: Design documents from `/specs/[###-feature-name]/`

**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/

**Tests**: Tests are MANDATORY for protocol, adapter, validation, security, renderer contract, and bug-fix changes (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation. Pin cross-renderer behavior in `tests/A2Ui.Renderer.ContractTests/` so both Avalonia and Blazor test projects exercise it.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., US1, US2, US3)
- Include exact file paths in descriptions

## Path Conventions

- **Libraries**: `src/A2Ui.<Project>/` (or `src/AgUi.Protocol/`)
- **Tests**: `tests/A2Ui.<Project>.Tests/`, `tests/AgUi.Protocol.Tests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Shared test libraries**: `tests/A2Ui.Renderer.ContractTests/`, `tests/A2Ui.TestHelpers/`
- **Samples**: `samples/A2Ui.<Sample>/`

<!--
  ============================================================================
  IMPORTANT: The tasks below are SAMPLE TASKS for illustration purposes only.

  The /speckit-tasks command MUST replace these with actual tasks based on:
  - User stories from spec.md (with their priorities P1, P2, P3...)
  - Feature requirements from plan.md
  - Entities from data-model.md
  - Endpoints/APIs from contracts/

  Tasks MUST be organized by user story so each story can be:
  - Implemented independently
  - Tested independently
  - Reviewed and committed as a standalone vertical slice

  DO NOT keep these sample tasks in the generated tasks.md file.
  ============================================================================
-->

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Project initialization and basic structure

- [ ] T001 Create/update project structure per implementation plan
- [ ] T002 Update `Directory.Packages.props` and `.csproj` references (if needed; no inline package versions)
- [ ] T003 [P] Update configuration or composable `.editorconfig` files (if needed)

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core infrastructure that MUST be complete before ANY user story can be implemented

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [ ] T004 Add shared DTOs/contracts/adapters in `src/A2Ui.Core/`
- [ ] T005 [P] Add shared rendering helpers in `src/A2Ui.Core/Rendering/`
- [ ] T006 [P] Add unit/contract tests for foundational code in `tests/A2Ui.Core.Tests/`
- [ ] TXXX Verification gate (Setup + Foundational): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings (add `-E2E`/`--e2e` and/or `-Wasm`/`--wasm` if Blazor UI/interop or WASM/Composer paths changed)
- [ ] TXXX Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] TXXX Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push (skip only if plan, tasks, or user prompt explicitly disables commits)

**Checkpoint**: Foundation ready - user story implementation can now begin

---

## Phase 3: User Story 1 - [Title] (Priority: P1) 🎯 MVP

**Goal**: [Brief description of what this story delivers]

**Independent Test**: [How to verify this story works on its own]

### Tests for User Story 1 (MANDATORY - write first) ⚠️

> **NOTE: Write these tests FIRST, ensure they FAIL before implementation**

- [ ] T007 [P] [US1] Contract test in `tests/A2Ui.Renderer.ContractTests/` or `tests/A2Ui.Core.Tests/`
- [ ] T008 [P] [US1] Unit/component/E2E test in `tests/A2Ui.<Project>.Tests/`

### Implementation for User Story 1

- [ ] T009 [P] [US1] Create/update model or DTO in `src/A2Ui.<Project>/`
- [ ] T010 [US1] Implement core behavior in `src/A2Ui.<Project>/`
- [ ] T011 [US1] Add validation, error handling, and telemetry (`ActivitySource` / `[LoggerMessage]`) per `TELEMETRY.md`
- [ ] TXXX [US1] Verification gate (User Story 1): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings (add `-E2E`/`--e2e` and/or `-Wasm`/`--wasm` if Blazor UI/interop or WASM/Composer paths changed)
- [ ] TXXX [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] TXXX [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push (skip only if plan, tasks, or user prompt explicitly disables commits)

**Checkpoint**: User Story 1 is independently functional, verified, reviewed, and committed

---

## Phase 4: User Story 2 - [Title] (Priority: P2)

**Goal**: [Brief description of what this story delivers]

**Independent Test**: [How to verify this story works on its own]

### Tests for User Story 2 (MANDATORY - write first) ⚠️

- [ ] T012 [P] [US2] Contract test in `tests/A2Ui.Renderer.ContractTests/` or `tests/A2Ui.Core.Tests/`
- [ ] T013 [P] [US2] Unit/component/E2E test in `tests/A2Ui.<Project>.Tests/`

### Implementation for User Story 2

- [ ] T014 [P] [US2] Create/update model or DTO in `src/A2Ui.<Project>/`
- [ ] T015 [US2] Implement behavior in `src/A2Ui.<Project>/`
- [ ] TXXX [US2] Verification gate (User Story 2): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings (add `-E2E`/`--e2e` and/or `-Wasm`/`--wasm` if Blazor UI/interop or WASM/Composer paths changed)
- [ ] TXXX [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] TXXX [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push (skip only if plan, tasks, or user prompt explicitly disables commits)

**Checkpoint**: User Stories 1 and 2 are both independently functional, verified, reviewed, and committed

---

## Phase N: Polish & Cross-Cutting Concerns

**Purpose**: Documentation, cleanup, and final cross-cutting validation

- [ ] TXXX [P] Update documentation (`README.md`, `CHANGELOG.md`, `TELEMETRY.md`, or `AGENTS.md`) if public behavior changed
- [ ] TXXX Code cleanup and simplification without changing behavior
- [ ] TXXX Run `quickstart.md` validation scenarios
- [ ] TXXX Verification gate (Polish): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings (add `-E2E`/`--e2e` and/or `-Wasm`/`--wasm` if Blazor UI/interop or WASM/Composer paths changed)
- [ ] TXXX Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] TXXX Auto-commit (Polish): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push (skip only if plan, tasks, or user prompt explicitly disables commits)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — can start immediately
- **Foundational (Phase 2)**: Depends on Setup completion — BLOCKS all user stories
- **User Stories (Phase 3+)**: Depend on Foundational completion; proceed sequentially in priority order (P1 → P2 → P3) so each vertical slice is verified, reviewed, and committed cleanly
- **Polish (Final Phase)**: Depends on all desired user stories being complete

### Within Each User Story

- Tests MUST be written and FAIL before implementation
- Core/model changes before renderer/sample integration
- Verification gate → Review gate → Auto-commit before moving to the next phase

### Parallel Opportunities

- Tasks marked `[P]` within the same phase touch different files with no ordering dependency

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup + Phase 2: Foundational (verify, review, commit)
2. Complete Phase 3: User Story 1 (verify, review, commit)
3. **STOP and VALIDATE**: Confirm User Story 1 works independently

### Incremental Delivery

1. Setup + Foundational → clean baseline commit
2. User Story 1 → verify, review, commit (MVP)
3. User Story 2 → verify, review, commit
4. Polish → verify, review, commit

---

## Notes

- `[P]` tasks = different files, no dependencies
- `[Story]` label maps each task to its user story for traceability
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types/members
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`
- Avoid: vague tasks, same-file conflicts, cross-story dependencies that break independence
