---

description: "Task list for Core Component Codec Consolidation and Schema Guards"
---

# Tasks: Core Component Codec Consolidation and Schema Guards

**Input**: Design documents from `/specs/006-core-component-codec-and-schema-guards/`

**Prerequisites**: plan.md (required), spec.md (required for user stories), research.md, data-model.md, contracts/, quickstart.md

**Tests**: Tests are MANDATORY for protocol, adapter, validation, security, renderer contract, and bug-fix changes (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation. Cross-layer completeness guards stay partitioned by project dependency boundary across `A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests`.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., US1, US2, US3, US4)
- Include exact file paths in descriptions

## Path Conventions

- **Libraries**: `src/A2Ui.Core/`
- **Tests**: `tests/A2Ui.Core.Tests/`, `tests/A2Ui.Avalonia.Tests/`, `tests/A2Ui.Blazor.Tests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Shared test libraries**: `tests/A2Ui.TestHelpers/`
- **Solutions**: `A2Ui.slnx`, `A2Ui.Wasm.slnx`

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Wire the shared schema-loader helper library across all affected test projects and solutions

- [X] T001 Add `tests/A2Ui.TestHelpers/A2Ui.TestHelpers.csproj` to `A2Ui.Wasm.slnx` and add `<ProjectReference Include="../A2Ui.TestHelpers/A2Ui.TestHelpers.csproj" />` to `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj` and `tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj`
- [X] T002 Create `BasicCatalogSchemaLoader` in `tests/A2Ui.TestHelpers/BasicCatalogSchemaLoader.cs` implementing `BasicCatalogSchemaLoader.CatalogJsonPath`, `BasicCatalogSchemaLoader.ComponentNames`, and `BasicCatalogSchemaLoader.ComponentNameSet` per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §4

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Introduce internal zero-reflection codec types, helpers, and base component polymorphic hooks required by all user stories

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T003 [P] Create `ComponentCodec` implementing `ComponentCodec.ComponentType`, `ComponentCodec.ClrType`, `ComponentCodec.ConsumedProperties`, `ComponentCodec.Read`, and `ComponentCodec.Write` per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §1 in `src/A2Ui.Core/Components/ComponentCodec.cs`
- [X] T004 [P] Create zero-reflection `ComponentCodecHelpers` (`GetOptionalString`, `GetOptionalDouble`, `GetOptionalBoolean`, `ReadOptional<T>`, `WriteOptionalString`, `WriteOptionalBoolean`, `WriteOptional<T>` via `A2UiJsonUtilities.GetTypeInfo<T>`) per `contracts/core-component-codec-and-guards-contract.md` §1 in `src/A2Ui.Core/Components/ComponentCodecHelpers.cs`
- [X] T005 [P] Add `AdditionalChildReference` (`AdditionalChildReference.ChildId`, `AdditionalChildReference.RelativePointerSegment` per `data-model.md`) and base hooks `A2UiComponent.EnumerateDynamicValues()`, `A2UiComponent.EnumerateComponentDynamicValues()`, and `A2UiComponent.EnumerateAdditionalChildIds()` per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §2 in `src/A2Ui.Core/Components/A2UiComponent.cs`
- [X] T006 Verification gate (Setup + Foundational): run `tools/verify.ps1` (or `bash tools/verify.sh`), `dotnet format A2Ui.Wasm.slnx --verify-no-changes`, and `dotnet build tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj --configuration Release --tl:off` and confirm zero warnings
- [X] T007 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the phase diff against `T001`–`T005`, `contracts/core-component-codec-and-guards-contract.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T006`
- [X] T008 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only Phase 1–2 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Foundation ready — user story implementation can now begin

---

## Phase 3: User Story 1 - Collocated Component Serialization Descriptors and Stale-Property Bug Fix (Priority: P1) 🎯 MVP

**Goal**: Consolidate component read, write, and consumed-property tables into 19 collocated zero-reflection `ComponentCodec` descriptors in a single `ComponentCodecRegistry` and remove all 10 unparsed stale `GetConsumedProperties` entries.

**Independent Test**: Run core serialization round-trip tests across `v0.9`, `v0.9.1`, and `v1.0` plus targeted tests verifying all 10 unparsed stale properties (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, `DateTimeInput.variant`) are preserved in `ExtensionData` on `v0.9`/`v0.9.1` (and validated/rejected on `v1.0`) and `GenericComponent` serialization when `ComponentType` matches a known wire name.

### Tests for User Story 1 (MANDATORY - write first) ⚠️

> **NOTE: Write these tests FIRST, ensure they FAIL before implementation**

- [X] T009 [US1] Write failing tests in `tests/A2Ui.Core.Tests/ComponentCodecAndSchemaGuardTests.cs` covering all 10 removed stale consumed-property entries (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, `DateTimeInput.variant`) preserved in `ExtensionData` on `v0.9`/`v0.9.1` deserialization (and validated/rejected on `v1.0`), plus `GenericComponent` serialization when `ComponentType` matches a known wire name

### Implementation for User Story 1

- [X] T010 [P] [US1] Add collocated `Codec` (`ComponentCodec.ComponentType`, `ComponentCodec.ClrType`, `ComponentCodec.ConsumedProperties`, `ComponentCodec.Read`, `ComponentCodec.Write` per `data-model.md` 19-Component Descriptor Matrix) to display and media components in `src/A2Ui.Core/Components/TextComponent.cs`, `src/A2Ui.Core/Components/ImageComponent.cs`, `src/A2Ui.Core/Components/IconComponent.cs`, `src/A2Ui.Core/Components/VideoComponent.cs`, `src/A2Ui.Core/Components/AudioPlayerComponent.cs`, and `src/A2Ui.Core/Components/DividerComponent.cs`
- [X] T011 [P] [US1] Add collocated `Codec` (`ComponentCodec.ComponentType`, `ComponentCodec.ClrType`, `ComponentCodec.ConsumedProperties`, `ComponentCodec.Read`, `ComponentCodec.Write` per `data-model.md` 19-Component Descriptor Matrix) to layout, container, and extension components in `src/A2Ui.Core/Components/ColumnComponent.cs`, `src/A2Ui.Core/Components/RowComponent.cs`, `src/A2Ui.Core/Components/CardComponent.cs`, `src/A2Ui.Core/Components/ListComponent.cs`, `src/A2Ui.Core/Components/TabsComponent.cs`, `src/A2Ui.Core/Components/ModalComponent.cs`, and `src/A2Ui.Core/Components/Extensions/TableComponent.cs`
- [X] T012 [P] [US1] Add collocated `Codec` (`ComponentCodec.ComponentType`, `ComponentCodec.ClrType`, `ComponentCodec.ConsumedProperties`, `ComponentCodec.Read`, `ComponentCodec.Write` per `data-model.md` 19-Component Descriptor Matrix) to interactive components in `src/A2Ui.Core/Components/ButtonComponent.cs`, `src/A2Ui.Core/Components/TextFieldComponent.cs`, `src/A2Ui.Core/Components/DateTimeInputComponent.cs`, `src/A2Ui.Core/Components/ChoicePickerComponent.cs`, `src/A2Ui.Core/Components/CheckBoxComponent.cs`, and `src/A2Ui.Core/Components/SliderComponent.cs`
- [X] T013 [US1] Create `ComponentCodecRegistry` implementing `ComponentCodecRegistry.ByWireName` per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §1 registering all 19 component codecs in `src/A2Ui.Core/Components/ComponentCodecRegistry.cs`
- [X] T014 [US1] Refactor `src/A2Ui.Core/Components/A2UiComponentConverter.cs`, `src/A2Ui.Core/Components/A2UiComponentConverter.Read.cs`, and `src/A2Ui.Core/Components/A2UiComponentConverter.Write.cs` to remove `GetConsumedProperties` and the 19-case Read/Write switches, dispatch via `ComponentCodecRegistry.ByWireName` (handling `GenericComponent` first in `Write`), filter unknown keys against common sets plus `ComponentCodec.ConsumedProperties` without per-component `HashSet` allocations (skipping the `ExtensionData` scan when `codec is null` since `GenericComponent` parses and validates its own properties), and apply common fields plus `ExtensionData` once via `record with`
- [X] T015 [US1] Run `tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj` to confirm `T009` passes and all 30/30 upstream core conformance suites remain green
- [X] T016 [US1] Verification gate (User Story 1): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T017 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the phase diff against `T009`–`T015`, `spec.md` US1, `contracts/core-component-codec-and-guards-contract.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T016`
- [X] T018 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only US1 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is independently functional, verified, reviewed, and committed

---

## Phase 4: User Story 2 - Polymorphic Binding Inspection and Child-Reference Traversal with Table Rows Fix (Priority: P2)

**Goal**: Replace parallel type switches in RPC binding validation, surface root discovery, and composition validation with polymorphic hooks on `A2UiComponent`, closing the missing `TableComponent.Rows` binding-validation bug.

**Independent Test**: Run regression tests confirming `RpcHandler.ValidateComponentBindings` rejects an `AllowedCallers.AgentOnly` function call inside `TableComponent.Rows` (fails without the fix) and inside `AccessibilityAttributes` (`Label`/`Description`/`Hidden`), plus tests confirming `Surface.GetRootComponents()` and `CompositionValidator.Validate()` preserve exact root discovery and JSON Pointer error paths for `Modal` (`trigger`, `content`) and `Tabs` (`tabs/{i}/child`).

### Tests for User Story 2 (MANDATORY - write first) ⚠️

- [X] T019 [US2] Add failing regression tests in `tests/A2Ui.Core.Tests/ComponentCodecAndSchemaGuardTests.cs` verifying `RpcHandler.ValidateComponentBindings` rejects an `AllowedCallers.AgentOnly` function call inside `TableComponent.Rows` (fails before fix) and inside `AccessibilityAttributes` (`Label`/`Description`/`Hidden`), plus tests verifying `Surface.GetRootComponents()` and `CompositionValidator.Validate()` root discovery and exact JSON Pointer error paths for `Modal` (`trigger`, `content`) and `Tabs` (`tabs/{i}/child`)

### Implementation for User Story 2

- [X] T020 [P] [US2] Override `A2UiComponent.EnumerateComponentDynamicValues()` per `data-model.md` 19-Component Descriptor Matrix and `contracts/core-component-codec-and-guards-contract.md` §2 in `src/A2Ui.Core/Components/TextComponent.cs`, `src/A2Ui.Core/Components/ButtonComponent.cs`, `src/A2Ui.Core/Components/ImageComponent.cs`, `src/A2Ui.Core/Components/VideoComponent.cs`, `src/A2Ui.Core/Components/AudioPlayerComponent.cs`, `src/A2Ui.Core/Components/IconComponent.cs`, and `src/A2Ui.Core/Components/Extensions/TableComponent.cs` (`Rows` bug fix)
- [X] T021 [P] [US2] Override `A2UiComponent.EnumerateComponentDynamicValues()` and `A2UiComponent.EnumerateAdditionalChildIds()` (`AdditionalChildReference.ChildId`, `AdditionalChildReference.RelativePointerSegment` per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §2) in `src/A2Ui.Core/Components/TextFieldComponent.cs`, `src/A2Ui.Core/Components/DateTimeInputComponent.cs`, `src/A2Ui.Core/Components/ChoicePickerComponent.cs`, `src/A2Ui.Core/Components/CheckBoxComponent.cs`, `src/A2Ui.Core/Components/SliderComponent.cs`, `src/A2Ui.Core/Components/TabsComponent.cs`, and `src/A2Ui.Core/Components/ModalComponent.cs`
- [X] T022 [P] [US2] Refactor `RpcHandler.ValidateComponentBindings` in `src/A2Ui.Core/Rpc/RpcHandler.cs` to iterate `A2UiComponent.EnumerateDynamicValues()` per `contracts/core-component-codec-and-guards-contract.md` §3, removing the 13-branch `switch (c)` while retaining `GenericComponent.Properties` and `ExtensionData` inspection
- [X] T023 [P] [US2] Refactor `Surface.GetRootComponents` in `src/A2Ui.Core/Surfaces/Surface.cs` and `CompositionValidator.ExtractChildEdges` in `src/A2Ui.Core/Validation/CompositionValidator.cs` to consume `A2UiComponent.EnumerateAdditionalChildIds()` (`AdditionalChildReference.ChildId`, `AdditionalChildReference.RelativePointerSegment` per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §3), removing duplicate `ModalComponent`/`TabsComponent` type checks
- [X] T024 [US2] Run `tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj` to confirm `T019` passes and all 30/30 upstream core conformance suites remain green
- [X] T025 [US2] Verification gate (User Story 2): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T026 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the phase diff against `T019`–`T024`, `spec.md` US2, `contracts/core-component-codec-and-guards-contract.md`, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T025`
- [X] T027 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only US2 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are both independently functional, verified, reviewed, and committed

---

## Phase 5: User Story 3 - Schema-Driven Basic Catalog Expectations Across Test Suites (Priority: P3)

**Goal**: Eliminate all hardcoded `18`-component count assertions and inline Basic Catalog component lists across all 5 affected test files by deriving expectations dynamically from `catalogs/basic/v1/catalog.json` via `BasicCatalogSchemaLoader`.

**Independent Test**: Run `Get-ChildItem -Recurse -Path tests -Filter *.cs | Select-String -Pattern "Assert\.Equal\(18\b|Expected.*18|expectedComponents\s*="` to confirm zero matches for Basic Catalog counts, and run `tools/verify.ps1 -E2E -Wasm` confirming all 5 migrated test files pass.

### Implementation for User Story 3

- [X] T028 [P] [US3] Replace hardcoded `18` and inline component list in `tests/A2Ui.Avalonia.Tests/Catalog/CatalogRegistryTests.cs` with `BasicCatalogSchemaLoader.ComponentNames` and `BasicCatalogSchemaLoader.ComponentNameSet` (per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §5)
- [X] T029 [P] [US3] Replace hardcoded `18`, `19` (`BasicCatalogSchemaLoader.ComponentNames.Count + 1`), and `s_expectedBasicCatalogComponents` in `tests/A2Ui.Composer.Tests/BasicCatalogComposerDataTests.cs` with `BasicCatalogSchemaLoader.ComponentNames` (per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §5)
- [X] T030 [P] [US3] Replace hardcoded `18` and `expectedComponents` / `s_expectedComponents` arrays in `tests/A2Ui.Wasm.E2E.Tests/Suites/AvaloniaWasmComposerHostE2eTests.cs`, `tests/A2Ui.Wasm.E2E.Tests/Suites/BlazorWasmComposerHostE2eTests.cs`, and `tests/A2Ui.Wasm.E2E.Tests/Suites/GitHubPagesStaticSiteE2eTests.cs` with `BasicCatalogSchemaLoader.ComponentNames` (per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §5)
- [X] T031 [US3] Verification gate (User Story 3): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings (includes `A2Ui.Wasm.slnx` format/publish and Tier 3 WASM E2E)
- [X] T032 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the phase diff against `T028`–`T030`, `spec.md` US3, `contracts/core-component-codec-and-guards-contract.md` §5, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T031`
- [X] T033 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only US3 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1, 2, and 3 are independently functional, verified, reviewed, and committed

---

## Phase 6: User Story 4 - Multi-Layer Completeness Guards Respecting Project Boundaries (Priority: P4)

**Goal**: Add deterministic browser-free Tier 0 completeness invariant tests partitioned by project dependency boundary across Core, Avalonia (delivered via `T028`), Blazor, and Composer (delivered via `T029`).

**Independent Test**: Run `tests/A2Ui.Core.Tests`, `tests/A2Ui.Avalonia.Tests`, `tests/A2Ui.Blazor.Tests`, and `tests/A2Ui.Composer.Tests` verifying every completeness guard executes offline and passes with zero warnings.

### Implementation & Guards for User Story 4

- [X] T034 [P] [US4] Add Core Tier 0 completeness guards in `tests/A2Ui.Core.Tests/ComponentCodecAndSchemaGuardTests.cs` per `contracts/core-component-codec-and-guards-contract.md` §5 verifying: (a) every concrete non-generic `A2UiComponent` subtype is registered in `ComponentCodecRegistry.ByWireName`, (b) every component in `BasicCatalogSchemaLoader.ComponentNames` is modeled and registered, (c) every codec's `ComponentCodec.ConsumedProperties` matches declared `[JsonPropertyName]` properties on `ComponentCodec.ClrType` (excluding `[JsonIgnore]`), (d) every concrete non-generic subtype has a generated `JsonTypeInfo<T>` property on `A2UiJsonSerializerContext` (and `A2UiJsonSerializerContext.Default.GetTypeInfo(typeof(A2UiComponent)) is not null`), and (e) reflection-driven `AllowedCallers.AgentOnly` sweep covers every `DynamicValue` property (plus `ChoiceOption.Label`, `TabDefinition.Title`, `ComponentAction`, and common `Text`/`Label`/`Checks`/`Accessibility`) across all 19 concrete subtypes
- [X] T035 [P] [US4] Create `tests/A2Ui.Blazor.Tests/BlazorCatalogCompletenessTests.cs` asserting `A2UiBlazorCatalog.CreateDefault().RegisteredTypes` matches `BasicCatalogSchemaLoader.ComponentNames` 1:1 per `data-model.md` and `contracts/core-component-codec-and-guards-contract.md` §5
- [X] T036 [US4] Verification gate (User Story 4): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T037 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the phase diff against `T034`–`T035`, `spec.md` US4, `contracts/core-component-codec-and-guards-contract.md` §5, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run `T036`
- [X] T038 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only US4 files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: All four user stories are independently functional, verified, reviewed, and committed

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Final cross-cutting validation, cleanup, and milestone-wide review

- [X] T039 Execute all checks in `specs/006-core-component-codec-and-schema-guards/quickstart.md` (including zero hardcoded `18`-component count assertions across `tests/`, zero upstream file diffs, unchanged `0.6.0` / `0.2.0-preview.1` versions, and zero SpecKit IDs in source comments)
- [X] T040 Perform final code cleanup and formatting verification across modified files without changing behavior
- [X] T041 Verification gate (Polish): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings across all tiers (Tier 0/1, Tier 2 Blazor E2E, `A2Ui.Wasm.slnx` trimmed publish, Tier 3 WASM E2E)
- [X] T042 Review gate (Polish): fresh-context read-only review (`code-reviewer` running `code-review-and-quality` plus `cupid-reviewer`) of the full `main...HEAD` milestone diff against `spec.md`, `plan.md`, and `.specify/memory/constitution.md`; verify every finding (`confirmed` or `refuted` with `file:line`), fix blocking findings, and re-run `T041`
- [X] T043 Auto-commit (Polish): verify `git status --short`, stage only Polish files (if any changed) by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit cleanly, never use `--no-verify`, never push (skip commit if Phase 7 produced zero file diffs)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1: `T001`–`T002`)**: No dependencies — start immediately
- **Foundational (Phase 2: `T003`–`T008`)**: Depends on Phase 1 completion — BLOCKS all user stories
- **User Story 1 (Phase 3: `T009`–`T018`)**: Depends on Phase 2 completion — MVP vertical slice
- **User Story 2 (Phase 4: `T019`–`T027`)**: Depends on Phase 3 completion (shares concrete component files and `ComponentCodecAndSchemaGuardTests.cs`)
- **User Story 3 (Phase 5: `T028`–`T033`)**: Depends on Phase 2 completion (`BasicCatalogSchemaLoader`); executed after Phase 4 to keep vertical-slice commits clean
- **User Story 4 (Phase 6: `T034`–`T038`)**: Depends on Phases 3–5 completion (`ComponentCodecRegistry`, `EnumerateDynamicValues`, `BasicCatalogSchemaLoader`)
- **Polish (Phase 7: `T039`–`T043`)**: Depends on Phases 3–6 completion

### Within Each User Story

- Tests (`T009`, `T019`) MUST be written and FAIL before implementation
- Collocated descriptors/hooks before registry and converter/consumer refactors
- Verification gate → Review gate (`code-reviewer` + `cupid-reviewer`) → Auto-commit before moving to the next phase

### Parallel Opportunities (up to 3 subagents per wave)

- **Phase 2 wave**: `T003` (`ComponentCodec.cs`), `T004` (`ComponentCodecHelpers.cs`), and `T005` (`A2UiComponent.cs`) touch disjoint files and can run concurrently (3 subagents).
- **Phase 3 wave**: `T010` (display/media components), `T011` (layout/container/extension components), and `T012` (interactive components) touch disjoint component files and can run concurrently (3 subagents).
- **Phase 4 wave**: `T020` (7 component files), `T021` (7 component files), and `T022` (`RpcHandler.cs`) / `T023` (`Surface.cs` + `CompositionValidator.cs`) touch disjoint files and can run in waves of up to 3 subagents (`T020` + `T021` + `T022`, then `T023`).
- **Phase 5 wave**: `T028` (`CatalogRegistryTests.cs`), `T029` (`BasicCatalogComposerDataTests.cs`), and `T030` (3 WASM E2E files) touch disjoint test projects and can run concurrently (3 subagents).
- **Phase 6 wave**: `T034` (`ComponentCodecAndSchemaGuardTests.cs`) and `T035` (`BlazorCatalogCompletenessTests.cs`) touch disjoint test projects and can run concurrently (2 subagents).

---

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup + Phase 2: Foundational (`T001`–`T008`: verify, review, commit)
2. Complete Phase 3: User Story 1 (`T009`–`T018`: verify, review, commit)
3. **STOP and VALIDATE**: Confirm collocated `ComponentCodec` consolidation and all 10 stale-property fixes work independently with 30/30 conformance passing

### Incremental Delivery

1. Setup + Foundational (`T001`–`T008`) → clean baseline commit
2. User Story 1 (`T009`–`T018`) → verify, review, commit (MVP)
3. User Story 2 (`T019`–`T027`) → verify, review, commit
4. User Story 3 (`T028`–`T033`) → verify (`-E2E -Wasm`), review, commit
5. User Story 4 (`T034`–`T038`) → verify, review, commit
6. Polish (`T039`–`T043`) → full `-E2E -Wasm` verify, full-diff review, conditional commit

---

## Notes

- `[P]` tasks = different files, no dependencies; cap parallel subagents at **3** per wave
- `[Story]` label maps each task to its user story (`US1`–`US4`) for traceability
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types/members
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, or JS comments
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/`
- Package versions remain held at `0.6.0` (`lock-step:a2ui`) and `0.2.0-preview.1` (`A2Ui.Composer*`)
