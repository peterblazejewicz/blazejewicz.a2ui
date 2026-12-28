---

description: "Task list for Upstream Conformance 30/30 Closure and Custom @catalogId Authoring DX"
---

# Tasks: Upstream Conformance 30/30 Closure and Custom @catalogId Authoring DX

**Input**: Design documents from `/specs/005-conformance-30-and-custom-catalog-dx/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: Tests are MANDATORY for protocol, adapter, validation, security, renderer contract, and bug-fix changes (`.specify/memory/constitution.md`, Principle III). Write tests FIRST so they fail before implementation. Pin cross-renderer behavior in `tests/A2Ui.Renderer.ContractTests/` so both Avalonia and Blazor test projects exercise it.

**Organization**: Tasks are grouped into standalone vertical slices (Setup + Foundational, each User Story, and Polish). Each slice ends with a verification gate, a fresh-context review gate, and an explicit-path auto-commit before the next slice begins.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., `US1`, `US2`, `US3`, `US4`)
- Include exact file paths in descriptions

## Path Conventions

- **Libraries**: `src/A2Ui.<Project>/` (or `src/AgUi.Protocol/`)
- **Tests**: `tests/A2Ui.<Project>.Tests/`, `tests/AgUi.Protocol.Tests/`, `tests/A2Ui.Composer.Tests/`, `tests/A2Ui.Blazor.E2E.Tests/`, `tests/A2Ui.Wasm.E2E.Tests/`
- **Shared test libraries**: `tests/A2Ui.Renderer.ContractTests/`, `tests/A2Ui.TestHelpers/`
- **Samples**: `samples/A2Ui.<Sample>/`

---

## Phase 1 & Phase 2: Setup & Foundational (Shared Infrastructure & Blocking Prerequisites)

**Purpose**: Synchronize upstream specifications, extract shared YAML test loading infrastructure, and add shared error code constants required by all downstream stories

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T001 Audit and synchronize the 9 curated upstream paths from `a2ui-project/a2ui` `main` past commit `dcc9f182` via `.agents/skills/sync-upstream-specs/SKILL.md` (zero manual edits to read-only files under `specification/`, `catalogs/basic/v1/`, or `conformance/`; reconcile any regressions in existing tests or record clean no-op)
- [X] T002 [P] Create shared `internal static class ConformanceYamlLoader` (`YamlDotNet` `18.1.2`, `MaxDepth = 128`) in `tests/A2Ui.Core.Tests/ConformanceYamlLoader.cs` per `contracts/conformance-and-core-api-contract.md` §4
- [X] T003 [P] Add `A2UiErrorCodes.UnknownComponentType` (`"UNKNOWN_COMPONENT_TYPE"`) and `A2UiErrorCodes.CyclicReference` (`"CYCLIC_REFERENCE"`) in `src/A2Ui.Core/A2UiErrorCodes.cs` per `contracts/conformance-and-core-api-contract.md` §3
- [X] T004 Verification gate (Setup + Foundational): `tools/verify.ps1` (or `bash tools/verify.sh`) passes with zero warnings
- [X] T005 Review gate (Setup + Foundational): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T006 Auto-commit (Setup + Foundational): verify `git status --short` has no unrelated changes, stage only this phase's files (`tests/A2Ui.Core.Tests/ConformanceYamlLoader.cs`, `src/A2Ui.Core/A2UiErrorCodes.cs`, plus any synced upstream files under `specification/`, `catalogs/`, `conformance/` and reconciled files if changed) by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: Upstream baseline verified/synced, shared YAML loader and error code constants in place, clean baseline committed

---

## Phase 3: User Story 1 - Upstream Spec Sync and 100% Core Conformance Suite Execution (Priority: P1 — MVP)

**Goal**: Achieve 100% automated execution of `conformance/core/*.yaml` (`30/30` at baseline + any synced additions) via YAML-driven `data_model.yaml` (52 cases) and `adapter_conformance.yaml` (22 cases), opt-in `V10VersionAdapter` `strictMode: false`, cross-renderer adapter parity scenarios, and a permanent suite-wiring completeness guard

**Independent Test**: Run `ConformanceDataModelTests`, `ConformanceAdapterTests`, `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners`, and `AdapterConformanceParityContractSuite` across both `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests` offline with zero silent skips

- [X] T007 [P] [US1] Write failing YAML-driven `tests/A2Ui.Core.Tests/ConformanceDataModelTests.cs` executing all 52 cases of `conformance/core/data_model.yaml` (`get`, `set`, `delete`, `dispose`, `mutate_input`, plus all 6 `expect*` assertion keys) via `ConformanceYamlLoader` per `contracts/conformance-and-core-api-contract.md` §4
- [X] T008 [P] [US1] Write failing YAML-driven `tests/A2Ui.Core.Tests/ConformanceAdapterTests.cs` executing all 22 cases of `conformance/core/adapter_conformance.yaml` (`process_messages`, `user_input`, `user_gesture`, `programmatic_invoke`, `unmount_surface`, plus all 12 `expect*` keys; normalizing any residual upstream bare draft keys strictly inside the test loader without weakening `V10VersionAdapter` strict mode) per `contracts/conformance-and-core-api-contract.md` §4
- [X] T009 [P] [US1] Write failing completeness guard `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs` verifying 100% of `conformance/core/*.yaml` files on disk are wired to active loaders (preserving pre-existing `ComplianceGap`/`MissingFixture` buckets across the 28 already-wired suites) and zero stale filenames remain per `contracts/conformance-and-core-api-contract.md` §4 and `data-model.md` (`Core Conformance Suite Inventory.Already-wired suites`, `Core Conformance Suite Inventory.Total`)
- [X] T010 [P] [US1] Implement `IDisposable`, `Subscribe(string path, Action<JsonElement?> listener)`, `TryGetValue(string path, out JsonElement value)`, canonical pointer normalization, segment-boundary structural change detection, nullability cleanup in `DeleteAtPath`, and 3 forbidden segments (`__proto__`, `constructor`, `prototype`) throwing `JsonException` (`"Forbidden path segment"`) across `Apply`, `Delete`, `TryGetValue`, `ResolvePath`, and `Subscribe` in `src/A2Ui.Core/Surfaces/DataModel.cs` per `contracts/conformance-and-core-api-contract.md` §1 and `data-model.md` (`DataModel.Normalized Pointer`, `DataModel.Forbidden Segments`, `DataModel.Subscription Entry`, `DataModel.Raw Lookup`, `DataModel.Disposal Lifecycle`)
- [X] T011 [P] [US1] Implement opt-in `V10VersionAdapter(bool strictMode)` / `StrictMode` (parameterless ctor stays `strictMode: true`; `false` drops `createSurface.theme`) in `src/A2Ui.Core/Versioning/V10VersionAdapter.cs`, `VersionAdapterFactory.GetAdapter(..., bool strictMode)` in `src/A2Ui.Core/Versioning/VersionAdapterFactory.cs`, `SurfaceManagerOptions.StrictMode` in `src/A2Ui.Core/Surfaces/SurfaceManagerOptions.cs`, and instance `Process`/`TryProcess` strict-mode routing in `src/A2Ui.Core/Surfaces/SurfaceManager.cs` per `contracts/conformance-and-core-api-contract.md` §2 and `data-model.md` (`V10VersionAdapter.StrictMode`, `SurfaceManagerOptions.StrictMode`)
- [X] T012 [P] [US1] Implement core adapter refinements: `OpenUrl` user-activation `ErrorCode = A2UiErrorCodes.ExpressionError` in `src/A2Ui.Core/Functions/BuiltInFunctions.cs`; optional `bool userActivation = true` on `src/A2Ui.Core/Rendering/ActionDispatcher.cs`, `src/A2Ui.Core/Rendering/IA2UiEvaluationContext.cs`, and `src/A2Ui.Core/Rendering/SurfaceEvaluationSession.cs`; `CheckEvaluationResult.Code` preservation in `src/A2Ui.Core/Rendering/CheckEvaluator.cs` per `data-model.md` (`CheckEvaluationResult.Code`); and implicit single-child `TextComponent.Text` label fallback in `src/A2Ui.Core/Rendering/AccessibilityProjection.cs` per `data-model.md` (`AccessibilityProjectionResult.Label`) and `contracts/conformance-and-core-api-contract.md` §3
- [X] T013 [US1] Create `tests/A2Ui.Renderer.ContractTests/Suites/AdapterConformanceParityContractSuite.cs` pinning key cross-renderer adapter parity scenarios and wire it into `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaContractTests.cs` and `tests/A2Ui.Blazor.Tests/Contract/BlazorContractTests.cs` per `contracts/conformance-and-core-api-contract.md` §4
- [X] T014 [US1] Verification gate (User Story 1): `tools/verify.ps1 -E2E` (or `bash tools/verify.sh --e2e`) passes with zero warnings
- [X] T015 [US1] Review gate (User Story 1): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T016 [US1] Auto-commit (User Story 1): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Story 1 (MVP) is complete — 30/30 core conformance suites execute automatically, completeness guard enforces zero drift, and cross-renderer adapter parity is verified and committed

---

## Phase 4: User Story 2 - End-to-End 2-Component Custom `@catalogId` Dogfood Catalog (Priority: P2)

**Goal**: Author `samples/A2Ui.CustomCatalog.Sample/` (`MetricCard` + `RatingBar`, `<IsPackable>false</IsPackable>`, zero `InternalsVisibleTo`, leaving local Galleries and published WASM Composer hosts pure Basic Catalog `v1`), fix the Avalonia `A2UiComposerHost.SyncSurfaces` attachment ordering bug, add core/Avalonia public helpers needed by external custom catalogs, and verify mixed-catalog rendering, strict web CSP, Composer preview merging, and negative rejection across `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests`

**Independent Test**: Run `GenericComponentHelpersTests`, `CustomCatalogRenderContextTests`, `CustomCatalogContractSuite` (Avalonia + Blazor), and `CustomCatalogComposerTests` (bUnit + headless Avalonia) verifying zero `InternalsVisibleTo`, zero inline `style=` / `MarkupString`, safe rejection of unregistered/unknown/version-mismatched catalogs, and unchanged Galleries/WASM Composer hosts

- [X] T017 [P] [US2] Write failing unit tests for `GenericComponent.TryGet*` helpers and `DynamicValue.BindingPath` in `tests/A2Ui.Core.Tests/GenericComponentHelpersTests.cs` and for Avalonia `IRenderContext` (`ProtocolVersion`, `EvaluationContext`, `DispatchAction` preserving `component.CatalogId`) in `tests/A2Ui.Avalonia.Tests/CustomCatalogRenderContextTests.cs` per `contracts/custom-catalog-and-ergonomics-contract.md` §1
- [X] T018 [P] [US2] Write failing regression test for Avalonia `A2UiComposerHost.SyncSurfaces` custom-catalog attachment ordering in `tests/A2Ui.Composer.Tests/CustomCatalogComposerTests.cs` (to be expanded with full `SampleCustomCatalogComposerData` Blazor + Avalonia `A2UiComposerHost` tests in `T026`) per `contracts/custom-catalog-and-ergonomics-contract.md` §1 & §3
- [X] T019 [P] [US2] Create renderer-agnostic `tests/A2Ui.Renderer.ContractTests/Suites/CustomCatalogContractSuite.cs` (referencing only `A2Ui.Core` and `A2Ui.TestHelpers`) verifying mixed Basic + `MetricCard` + `RatingBar` rendering, reactive data updates, interactive selection + action dispatch, accessibility attributes, strict web CSP, and negative rejection (unregistered `@catalogId`, unknown component in registered custom catalog, mismatched protocol version) per `contracts/custom-catalog-and-ergonomics-contract.md` §3
- [X] T020 [P] [US2] Implement version-aware AOT-safe `TryGetDynamicValue`, `TryGetAction`, `TryGetString`, `TryGetDouble`, `TryGetInt32`, `TryGetBoolean` in `src/A2Ui.Core/Components/GenericComponent.cs` and `BindingPath` in `src/A2Ui.Core/Bindings/DynamicValue.cs` per `contracts/custom-catalog-and-ergonomics-contract.md` §1
- [X] T021 [P] [US2] Add default-implemented `ProtocolVersion`, `EvaluationContext`, and `DispatchAction(A2UiComponent, ComponentAction)` to `src/A2Ui.Avalonia/Catalog/IRenderContext.cs`, implement them in `src/A2Ui.Avalonia/RenderContext.cs`, and preserve `component.CatalogId` in `src/A2Ui.Avalonia/A2UiRenderer.cs` per `contracts/custom-catalog-and-ergonomics-contract.md` §1
- [X] T022 [P] [US2] Fix `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs` (`SyncSurfaces`) so newly created `A2UiSurface` controls are added to `this._surfacePanel.Children` before setting `host.Surface = surface` per `contracts/custom-catalog-and-ergonomics-contract.md` §1
- [X] T023 [US2] Create `samples/A2Ui.CustomCatalog.Sample/A2Ui.CustomCatalog.Sample.csproj` (`Microsoft.NET.Sdk.Razor`, `net10.0`, `<IsPackable>false</IsPackable>`, CPM, zero `InternalsVisibleTo`; per `data-model.md` `Package Train Release Metadata.Sample`), add it to `A2Ui.slnx` under `/samples/`, author `samples/A2Ui.CustomCatalog.Sample/Catalog/catalog.json`, `samples/A2Ui.CustomCatalog.Sample/SampleCustomCatalog.cs` per `data-model.md` (`MetricCard.component`, `MetricCard.@catalogId`, `MetricCard.title`, `MetricCard.value`, `MetricCard.unit`, `MetricCard.trend`, `MetricCard.child`, `MetricCard.@accessibility`, `RatingBar.component`, `RatingBar.@catalogId`, `RatingBar.label`, `RatingBar.value`, `RatingBar.max`, `RatingBar.action`, `RatingBar.@checks`, `RatingBar.@accessibility`), and `samples/A2Ui.CustomCatalog.Sample/Composer/SampleCustomCatalogComposerData.cs` calling `BasicCatalogComposerData.MergeCustomCatalog` per `contracts/custom-catalog-and-ergonomics-contract.md` §2
- [X] T024 [P] [US2] Implement Avalonia custom catalog entries `samples/A2Ui.CustomCatalog.Sample/Avalonia/MetricCardCatalogEntry.cs`, `samples/A2Ui.CustomCatalog.Sample/Avalonia/RatingBarCatalogEntry.cs`, and `samples/A2Ui.CustomCatalog.Sample/Avalonia/SampleCustomCatalogAvaloniaExtensions.cs` per `data-model.md` (`MetricCard.component`, `MetricCard.title`, `MetricCard.value`, `MetricCard.unit`, `MetricCard.trend`, `MetricCard.child`, `MetricCard.@accessibility`, `RatingBar.component`, `RatingBar.label`, `RatingBar.value`, `RatingBar.max`, `RatingBar.action`, `RatingBar.@checks`, `RatingBar.@accessibility`) strictly via public APIs
- [X] T025 [P] [US2] Implement strict-CSP Blazor custom catalog components `samples/A2Ui.CustomCatalog.Sample/Blazor/MetricCard.razor`, `samples/A2Ui.CustomCatalog.Sample/Blazor/MetricCard.razor.cs`, `samples/A2Ui.CustomCatalog.Sample/Blazor/RatingBar.razor`, `samples/A2Ui.CustomCatalog.Sample/Blazor/RatingBar.razor.cs`, `samples/A2Ui.CustomCatalog.Sample/wwwroot/css/sample-custom-catalog.css`, and `samples/A2Ui.CustomCatalog.Sample/Blazor/SampleCustomCatalogBlazorExtensions.cs` (zero `MarkupString`, zero inline `style="..."`, zero inline scripts) per `data-model.md` (`MetricCard.component`, `MetricCard.title`, `MetricCard.value`, `MetricCard.unit`, `MetricCard.trend`, `MetricCard.child`, `MetricCard.@accessibility`, `RatingBar.component`, `RatingBar.label`, `RatingBar.value`, `RatingBar.max`, `RatingBar.action`, `RatingBar.@checks`, `RatingBar.@accessibility`) strictly via public APIs
- [X] T026 [US2] Add optional `configureAvalonia` / `configureBlazor` constructor parameters to `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaHeadlessTestDriver.cs` and `tests/A2Ui.Blazor.Tests/Contract/BlazorBunitTestDriver.cs`; reference `samples/A2Ui.CustomCatalog.Sample` from `tests/A2Ui.Avalonia.Tests/A2Ui.Avalonia.Tests.csproj`, `tests/A2Ui.Blazor.Tests/A2Ui.Blazor.Tests.csproj`, and `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj`; wire `CustomCatalogContractSuite` into `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaContractTests.cs` and `tests/A2Ui.Blazor.Tests/Contract/BlazorContractTests.cs`; and complete full Blazor + Avalonia `A2UiComposerHost` custom-catalog tests (including bUnit zero inline `style=` / `MarkupString` assertions) in `tests/A2Ui.Composer.Tests/CustomCatalogComposerTests.cs` per `contracts/custom-catalog-and-ergonomics-contract.md` §3
- [X] T027 [US2] Verification gate (User Story 2): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings
- [X] T028 [US2] Review gate (User Story 2): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [X] T029 [US2] Auto-commit (User Story 2): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1 and 2 are independently functional, verified, reviewed, and committed

---

## Phase 5: User Story 3 - Public Multi-Catalog API Ergonomics Polish and Copy-Paste Authoring Guide (Priority: P3)

**Goal**: Polish multi-catalog registration ergonomics (additive `RegisterCatalog` merging, `CatalogRegistryBuilder<TEntry>.Register(catalogId, entry)`, Blazor `A2UiBlazorCatalogBuilderExtensions`) and publish the copy-paste end-to-end authoring guide `docs/custom-catalogs.md`

**Independent Test**: Run `CatalogRegistryBuilderMultiCatalogTests`, `AvaloniaOptionsMultiCatalogTests`, and `BlazorCatalogBuilderExtensionsTests`, verify `docs/custom-catalogs.md` snippets match shipped public APIs, and confirm all 8 `src/` libraries stay AOT-compatible, browser-portable, and warning-free

- [ ] T030 [P] [US3] Write failing tests for `CatalogRegistryBuilder<TEntry>.Register(catalogId, entry)`, additive repeated `RegisterCatalog` merging (plus version-mismatch and duplicate-component rejection), and `A2UiBlazorCatalogBuilderExtensions` in `tests/A2Ui.Core.Tests/CatalogRegistryBuilderMultiCatalogTests.cs`, `tests/A2Ui.Avalonia.Tests/AvaloniaOptionsMultiCatalogTests.cs`, and `tests/A2Ui.Blazor.Tests/BlazorCatalogBuilderExtensionsTests.cs` per `contracts/custom-catalog-and-ergonomics-contract.md` §1
- [ ] T031 [P] [US3] Implement `CatalogRegistryBuilder<TEntry>.Register(string catalogId, TEntry entry, string? protocolVersion = null)` and additive sub-catalog merging on repeated `RegisterCatalog` calls in `src/A2Ui.Core/Rendering/CatalogRegistryBuilder.cs`, `src/A2Ui.Avalonia/A2UiAvaloniaOptions.cs`, and `src/A2Ui.Blazor/A2UiBlazorOptions.cs` per `contracts/custom-catalog-and-ergonomics-contract.md` §1
- [ ] T032 [P] [US3] Implement `src/A2Ui.Blazor/Catalog/A2UiBlazorCatalogBuilderExtensions.cs` (`Register<TComponent>`, `RegisterOrReplace<TComponent>`, `Register(string, RenderFragment<A2UiComponentContext>)`) and update `samples/A2Ui.CustomCatalog.Sample/Blazor/SampleCustomCatalogBlazorExtensions.cs` to use it per `contracts/custom-catalog-and-ergonomics-contract.md` §1
- [ ] T033 [US3] Author concise copy-paste end-to-end custom-catalog authoring guide in `docs/custom-catalogs.md` (covering `catalog.json`, `GenericComponent` parsing, Avalonia registration, Blazor strict-CSP registration, Composer merging via `BasicCatalogComposerData.MergeCustomCatalog`, cross-renderer contract testing, and optional manual `a2ui` CLI validation) verifying every snippet matches shipped public APIs per `contracts/custom-catalog-and-ergonomics-contract.md` §3
- [ ] T034 [US3] Verification gate (User Story 3): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings
- [ ] T035 [US3] Review gate (User Story 3): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T036 [US3] Auto-commit (User Story 3): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–3 are independently functional, verified, reviewed, and committed

---

## Phase 6: User Story 4 - `0.6.0` Release Preparation and Full-Tier Verification Hygiene (Priority: P4)

**Goal**: Bump the 5 `lock-step:a2ui` packages to `0.6.0` (leaving preview `A2Ui.Composer*` outside the train at `0.2.0-preview.1`), update `CHANGELOG.md`, `README.md`, and `AGENTS.md` §3–4 (deferring live project counts/inventories to `A2Ui.slnx` / `A2Ui.Wasm.slnx`), verify packed artifacts contain zero sample types, and pass the full verification gate

**Independent Test**: Inspect `Directory.Build.props`, `src/A2Ui.Composer*/*.csproj`, `CHANGELOG.md`, `README.md`, `AGENTS.md`, `tools/pack.sh` output `.nupkg` archives, and `git diff` of read-only upstream trees; confirm `tools/verify.ps1 -E2E -Wasm` passes cleanly

- [ ] T037 [P] [US4] Bump `<VersionPrefix>` from `0.5.0` to `0.6.0` in `Directory.Build.props` and verify `src/A2Ui.Composer/A2Ui.Composer.csproj`, `src/A2Ui.Composer.Blazor/A2Ui.Composer.Blazor.csproj`, and `src/A2Ui.Composer.Avalonia/A2Ui.Composer.Avalonia.csproj` remain outside `lock-step:a2ui` at `0.2.0-preview.1` per `data-model.md` (`Package Train Release Metadata.Core / Renderers`, `Package Train Release Metadata.Preview Composer`)
- [ ] T038 [P] [US4] Update `CHANGELOG.md` with the `0.6.0` release section recording the upstream sync SHA (or clean no-op), 30/30 core conformance closure, opt-in `V10VersionAdapter` `strictMode: false`, `DataModel` reactivity and forbidden segments, custom catalog sample/guide, public multi-catalog ergonomics polish, and the `A2UiComposerHost` Avalonia fix
- [ ] T039 [P] [US4] Update `README.md` (link `docs/custom-catalogs.md`, document core conformance suite coverage, and defer live project inventories/counts to `A2Ui.slnx` and `A2Ui.Wasm.slnx`) and `AGENTS.md` §3–4 (defer live project counts/inventories to `A2Ui.slnx` and `A2Ui.Wasm.slnx` plain XML files instead of duplicating hardcoded totals)
- [ ] T040 [US4] Run `tools/pack.sh` and inspect generated `.nupkg` contents confirming `lock-step:a2ui` packages version at `0.6.0-*`, omit any `MetricCard`/`RatingBar` sample types or assets, keep `A2Ui.Composer*` outside `lock-step:a2ui`, and confirm zero manual edits under read-only upstream directories (`git diff` check)
- [ ] T041 [US4] Verification gate (User Story 4): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings and zero CSP violations
- [ ] T042 [US4] Review gate (User Story 4): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of the phase diff against its tasks, cited spec/contract sections, and `.specify/memory/constitution.md`; check (a) whether a test fails if each changed argument, constant, or branch changes and (b) whether any new constant, format, or validation check already exists in `src/`; fix blocking findings and re-run the verification gate; record non-blocking findings or one-line rejections in the implement report
- [ ] T043 [US4] Auto-commit (User Story 4): verify `git status --short` has no unrelated changes, stage only this phase's files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive vertical-slice message, never use `--no-verify`, never push

**Checkpoint**: User Stories 1–4 are independently functional, verified, reviewed, and committed

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: End-to-end `quickstart.md` validation, comment hygiene scan across all touched files (including `samples/A2Ui.CustomCatalog.Sample/`), and final verification gate

- [ ] T044 Run `specs/005-conformance-30-and-custom-catalog-dx/quickstart.md` validation scenarios end-to-end and verify zero SpecKit planning IDs in comments across all added/modified files (including `samples/A2Ui.CustomCatalog.Sample/`)
- [ ] T045 Verification gate (Polish): `tools/verify.ps1 -E2E -Wasm` (or `bash tools/verify.sh --e2e --wasm`) passes with zero warnings (skip re-commit if no files changed)
- [ ] T046 Review gate (Polish): fresh-context read-only review (`code-reviewer` subagent running `code-review-and-quality`) of any Polish diff (if files changed) against `quickstart.md`, `spec.md`, and `.specify/memory/constitution.md`; fix blocking findings and re-run verification
- [ ] T047 Auto-commit (Polish): if Polish modified any files, verify `git status --short` has no unrelated changes, stage only those files by explicit path (never `git add -A`, `git add .`, or `git commit -a`), commit with a descriptive message, never use `--no-verify`, never push (otherwise skip)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup + Foundational (Phase 1–2)**: No dependencies — starts immediately
- **User Story 1 (Phase 3)**: Depends on Phase 1–2 completion (`T001` upstream sync, `T002` `ConformanceYamlLoader`, `T003` error code constants)
- **User Story 2 (Phase 4)**: Depends on Phase 3 completion (stable `DataModel`, `V10VersionAdapter`, `CheckEvaluationResult`, `AccessibilityProjection` baseline before custom catalog and cross-renderer parity additions)
- **User Story 3 (Phase 5)**: Depends on Phase 4 completion (refactors `SampleCustomCatalogBlazorExtensions.cs` onto `A2UiBlazorCatalogBuilderExtensions` and documents shipped APIs in `docs/custom-catalogs.md`)
- **User Story 4 (Phase 6)**: Depends on Phase 5 completion (`CHANGELOG.md`, `README.md`, and `0.6.0` `.nupkg` inspection reflect the completed milestone)
- **Polish (Phase 7)**: Depends on Phase 6 completion

### Within Each User Story

- Tests MUST be written and FAIL before implementation
- Core/model changes before renderer/sample integration
- Verification gate → Review gate → Auto-commit before moving to the next phase

## Parallel Execution Examples (Up to 3 Concurrent Subagents)

- **Setup + Foundational**: Run `T001` (upstream sync) first; once clean, run `T002` (`ConformanceYamlLoader.cs`) and `T003` (`A2UiErrorCodes.cs`) in parallel (2 subagents).
- **User Story 1**:
  - Wave 1 (3 subagents, TDD red): `T007` (`ConformanceDataModelTests.cs`), `T008` (`ConformanceAdapterTests.cs`), `T009` (`ArchitectureInvariantTests.cs`).
  - Wave 2 (3 subagents, green): `T010` (`DataModel.cs`), `T011` (`V10VersionAdapter.cs` / `VersionAdapterFactory.cs` / `SurfaceManager*.cs`), `T012` (`BuiltInFunctions.cs`, `ActionDispatcher.cs`, `IA2UiEvaluationContext.cs`, `SurfaceEvaluationSession.cs`, `CheckEvaluator.cs`, `AccessibilityProjection.cs`).
- **User Story 2**:
  - Wave 1 (3 subagents, TDD red): `T017` (`GenericComponentHelpersTests.cs` + `CustomCatalogRenderContextTests.cs`), `T018` (`CustomCatalogComposerTests.cs`), `T019` (`CustomCatalogContractSuite.cs`).
  - Wave 2 (3 subagents, green): `T020` (`GenericComponent.cs` + `DynamicValue.cs`), `T021` (`IRenderContext.cs` + `RenderContext.cs` + `A2UiRenderer.cs`), `T022` (`A2UiComposerHost.cs`).
  - Wave 3 (after `T023` creates project/schema): `T024` (Avalonia entries) and `T025` (Blazor strict-CSP components) in parallel (2 subagents).
- **User Story 3**:
  - Wave 1 (3 subagents): `T030` (multi-catalog tests across 3 test projects — or split per project).
  - Wave 2 (3 subagents): `T031` (`CatalogRegistryBuilder.cs` + options), `T032` (`A2UiBlazorCatalogBuilderExtensions.cs` + sample update), `T033` (`docs/custom-catalogs.md` after APIs finalize).
- **User Story 4**: Run `T037` (`Directory.Build.props` check), `T038` (`CHANGELOG.md`), and `T039` (`README.md` + `AGENTS.md`) in parallel (3 subagents).

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1–2: Setup + Foundational (`T001`–`T006`)
2. Complete Phase 3: User Story 1 (`T007`–`T016`)
3. **STOP and VALIDATE**: Confirm 30/30 core conformance suites, completeness guard, and adapter parity pass offline

### Incremental Delivery

1. Setup + Foundational → upstream synced, shared YAML loader + error codes committed
2. User Story 1 → 30/30 core conformance + `V10VersionAdapter` `strictMode: false` + `DataModel` reactivity + cross-renderer adapter parity (MVP)
3. User Story 2 → `samples/A2Ui.CustomCatalog.Sample` + `A2UiComposerHost` fix + public helpers + cross-renderer/Composer tests
4. User Story 3 → additive multi-catalog registration ergonomics + `docs/custom-catalogs.md`
5. User Story 4 → `0.6.0` bump + `CHANGELOG.md` + `README.md` + `AGENTS.md` + `.nupkg` inspection
6. Polish → `quickstart.md` validation + comment hygiene + final gate

## Notes

- `[P]` tasks = different files, no dependencies
- `[Story]` label maps each task to its user story (`US1`–`US4`) for traceability
- Search `src/` before adding new helpers, constants, or validation checks; reuse existing types/members
- Do NOT write SpecKit planning IDs or file names (`FR-nnn`, `SC-nnn`, `US<n>`, `T001`, `research.md`, `plan.md`, `tasks.md`) in C#, Razor, JS, CSS, or YAML comments
- Do NOT modify read-only upstream files under `specification/`, `catalogs/basic/v1/`, or `conformance/` outside `sync-upstream-specs`
- Keep `lock-step:a2ui` (`0.6.0`) strictly separate from preview `A2Ui.Composer*` (`0.2.0-preview.1`)
- Run `cupid` `guard` before the first edit and `cupid` `review` (`cupid-reviewer` subagent) after `/speckit-implement` completes
- One auto-commit per completed standalone vertical slice, staged by explicit path; never push, never use `--no-verify`
