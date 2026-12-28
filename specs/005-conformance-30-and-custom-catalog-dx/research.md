# Phase 0 Research: Upstream Conformance 30/30 Closure and Custom @catalogId Authoring DX

**Feature**: `005-conformance-30-and-custom-catalog-dx` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

## R1 — Upstream Specification & Conformance Sync (`a2ui-project/a2ui` past `dcc9f182`)

- **Decision**: Execute the repository's 9-path `sync-upstream-specs` routine verbatim from `a2ui-project/a2ui` `main` (covering `specification/versions.json`, `specification/v0_9`, `specification/v0_9_1`, `specification/v1_0`, `catalogs/basic/v1`, `conformance/conformance_schema.json`, `conformance/core`, `conformance/e2e`, and `conformance/adapter/markdown_subset.yaml`). Reconcile any schema, catalog, or conformance deltas strictly in `src/` and `tests/`, or record a clean no-op if no curated path changed past baseline commit `32ad061` (`a2ui-project/a2ui@dcc9f182`).
- **Rationale**: Preserves Constitution Principle I (read-only upstream references are never edited manually) and keeps upgrades reproducible and auditable with the synced commit SHA recorded in `CHANGELOG.md`.
- **Alternatives considered**:
  - Manual cherry-picking of individual YAML or schema files — rejected because partial overlays break upstream consistency and risk silent drift from deletions/renames.
  - Syncing deprecated `specification/v0_8`, draft `specification/v0_10`, `catalogs/extended`, or non-.NET `conformance/agent` suites — rejected as outside the repository's curated scope.
- *Unverified assumption*: Remote `a2ui-project/a2ui` `main` is reachable during implementation and either contains deltas reconcilable within `0.6.0` or produces a clean no-op against the 9 curated paths.
- *Verification*: Execute `.agents/skills/sync-upstream-specs/SKILL.md` during implementation, inspect `git status --short` / `git diff -- specification/ catalogs/ conformance/`, and record the synced SHA or no-op in `CHANGELOG.md`.

## R2 — `DataModel` Path-Scoped Reactivity, `TryGetValue`, and Forbidden Segments (`conformance/core/data_model.yaml`)

- **Decision**: Extend `Blazejewicz.A2Ui.Core.Surfaces.DataModel` (`src/A2Ui.Core/Surfaces/DataModel.cs`) to satisfy all 52 cases of `conformance/core/data_model.yaml` directly:
  1. Implement `IDisposable` (`Dispose()`) to detach all observers so subsequent writes/deletes emit zero notifications.
  2. Add `[NEW]` `Subscribe(string path, Action<JsonElement?> listener)` returning `IDisposable`, storing listeners keyed by normalized canonical JSON Pointer (leading/trailing/consecutive slashes collapsed; `""`/`///` → `/`).
  3. On `Apply`, `Delete`, and `SetSnapshot`, snapshot the before-value of every subscribed path whose normalized pointer matches exact, ancestor, or descendant at a strict **segment boundary** (so `/foo` never notifies `/foobar`), apply the mutation, and invoke each matching listener in registration order (preserving duplicate observers on the same path) **only if** structural JSON value equality (`JsonNode.DeepEquals` / absent-vs-present comparison) changed. Absent-before and absent-after descendants do not fire.
  4. Add `[NEW]` `TryGetValue(string path, out JsonElement value)` returning `false` for absent paths (distinguishing missing from explicit values for `expect_absent` and `expect_type`) while keeping existing `ResolveJsonElement` behavior unchanged.
  5. Extend forbidden path segment validation from `"__proto__"` only (in `Apply`) to `{"__proto__", "constructor", "prototype"}` across `Apply`, `Delete`, `TryGetValue`, `ResolvePath`, and `Subscribe`, throwing `JsonException` with message containing `"Forbidden path segment"` (preserving existing `JsonException` test expectations and `SurfaceManager`'s mapping to `A2UiErrorCodes.DataError`).
  6. Fix the minor nullability annotation inside `DeleteAtPath` (`JsonNode? current`).
  7. In `tests/A2Ui.Core.Tests/ConformanceDataModelTests.cs` `[NEW]`, drive all 5 YAML ops (`get`, `set`, `delete`, `dispose`, `mutate_input`) and all 6 assertion keys (`expect`, `expect_absent`, `expect_type`, `expect_error`, `expect_notified`, `expect_values`).
- **Rationale**: `DataModel` currently has zero observer APIs (blocking 21 of 52 cases), skips `"constructor"`/`"prototype"` and read/delete forbidden-segment checks, lacks a public absent-aware `TryGetValue`, and uses an error message missing `"Forbidden path segment"`. Existing surface-level events (`Surface.Changed`, `SurfaceManager.DataModelUpdated`, `SurfaceEvaluationSession.onDataModelChanged`) are too coarse to satisfy `data_model.yaml` semantics.
- **Alternatives considered**:
  - Wrapping `DataModel` in a test-only reactive shim — rejected because `DataModel` itself is the contract under test and real callers benefit from built-in segment-boundary reactivity and forbidden-segment hardening on reads/deletes.
  - Throwing `A2UiMessageValidationException` instead of `JsonException` — rejected because existing unit tests (`DataModelTests`, `SurfaceManagerStrictModeTests`, `SurfaceEvaluationSessionTests`) assert `JsonException` from `DataModel.Apply`, and `SurfaceManager` already maps it to `A2UiErrorCodes.DataError`.
- *Unverified assumption*: All 52 cases in `conformance/core/data_model.yaml` (including `mutate_input` defensive-copy isolation and `~01` decode order) align with `JsonNode.DeepEquals` equality and `SplitPath` normalization.
- *Verification*: Execute `ConformanceDataModelTests` against all 52 YAML cases in `tests/A2Ui.Core.Tests/` plus existing `DataModelTests`, `SurfaceManagerStrictModeTests`, and `SurfaceEvaluationSessionTests`.

## R3 — `V10VersionAdapter` Opt-In Permissive Mode (`strictMode: false`) & Core Adapter Refinements (`conformance/core/adapter_conformance.yaml`)

- **Decision**:
  1. **Opt-in permissive `v1.0` `createSurface.theme` drop**:
     - Add `[NEW]` `public V10VersionAdapter(bool strictMode)` (keeping parameterless `public V10VersionAdapter() : this(strictMode: true)` strict by default) and `[NEW]` `public bool StrictMode { get; }`.
     - Convert `MapCreateSurfaceOp` from `static` to an instance method: when `StrictMode` is `true` (default), retain unconditional rejection of `createSurface.theme`; when `StrictMode` is `false`, permit `"theme"` in the raw property allowlist and drop it (`Theme = null`).
     - Add `[NEW]` `GetAdapter(string? version, bool strictMode)` and `GetAdapter(JsonElement root, bool strictMode)` on `VersionAdapterFactory` (keeping existing 1-arg overloads strict by default).
     - Add `[NEW]` `public bool StrictMode { get; set; } = true;` on `SurfaceManagerOptions` (orthogonal to `ErrorHandlingMode`) and route instance `SurfaceManager.Process(AgentToRendererMessage)`, `Process(JsonElement)`, `TryProcess(string)`, and `TryProcess(JsonElement)` through `this._options.StrictMode`.
  2. **Minimal core refinements required by `adapter_conformance.yaml` (22 cases)**:
     - Add `[NEW]` constants `A2UiErrorCodes.UnknownComponentType = "UNKNOWN_COMPONENT_TYPE"` and `A2UiErrorCodes.CyclicReference = "CYCLIC_REFERENCE"` in `src/A2Ui.Core/A2UiErrorCodes.cs`.
     - Set `ErrorCode = A2UiErrorCodes.ExpressionError` on `BuiltInFunctions.OpenUrl`'s user-activation throw (currently defaults to `"EXECUTION_ERROR"`).
     - Add optional `bool userActivation = true` parameter (preserving binary compatibility via overloads where needed) on `ActionDispatcher.Dispatch`, `IA2UiEvaluationContext.InvokeActionFunction`, and `SurfaceEvaluationSession.InvokeActionFunction` so programmatic invocations (`userActivation: false`) fail user-activation-gated functions with `EXPRESSION_ERROR`.
     - Add optional `string? Code = null` parameter/property on `CheckEvaluationResult` (`src/A2Ui.Core/Rendering/CheckEvaluator.cs`, keeping a 3-argument compatibility constructor if needed for existing callers) and populate it from `"code"` in `CheckEvaluator.ParseCheckResult`.
     - Extend `AccessibilityProjection.Project` (`src/A2Ui.Core/Rendering/AccessibilityProjection.cs`) with implicit single-child `TextComponent.Text` label inference when explicit `Accessibility.Label` is absent (for example, `Button` wrapping a `Text` child); explicit `Accessibility.Label` always overrides the implicit label.
  3. **Draft bare-mixin syntax in `adapter_conformance.yaml` Cases 8–10**:
     - Under baseline `dcc9f182`, `adapter_conformance.yaml` Cases 8–10 use bare `catalogId`, `checks`, and `accessibility` inside `v1.0` YAML payloads, whereas `A2Ui.Core` strictly enforces `@catalogId`, `@checks`, and `@accessibility` (pinned by `V10ComponentConverterAndValidationTests.A2UiComponentConverter_V10_BareMixinsLandInExtensionDataAndFailValidation`).
     - Keep strict default `V10VersionAdapter` rejecting bare mixins. After syncing upstream in implementation, if `adapter_conformance.yaml` still contains bare draft mixins in Cases 8–10, normalize those keys strictly inside the `ConformanceAdapterTests` YAML test loader (documenting the upstream draft syntax difference explicitly) rather than weakening strict `v1.0` validation in `src/A2Ui.Core/`.
  4. **Two-layer test execution**:
     - Execute all 22 `adapter_conformance.yaml` cases directly from YAML in `tests/A2Ui.Core.Tests/ConformanceAdapterTests.cs` `[NEW]` via a deterministic headless adapter harness implementing persistent node identity, fallback states (`pending`, `resolved`, `unknown-type`, `cyclic`), `Tabs`/`Modal` local state, reactive `DataModel.Subscribe` counts, orphan node disposal, and the test-only `incrementCounter` function.
     - Pin key cross-renderer adapter parity scenarios in `tests/A2Ui.Renderer.ContractTests/Suites/AdapterConformanceParityContractSuite.cs` `[NEW]` (executed by both `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests`): declared hierarchy, progressive child arrival, dynamic list repeater with `@index`, two-way binding across inputs, event vs. local function action, validation severities (`error`/`warning`/`info`), accessibility implicit-vs-explicit override, permissive `v1.0` `theme` drop, tabs/modal switching, and `deleteSurface` cleanup.
- **Rationale**: Directly implements Clarifications Q1 (opt-in `strictMode: false` keeping strict rejection default) and Q3 (all 22 YAML cases in `A2Ui.Core.Tests` + cross-renderer parity scenarios in `A2Ui.Renderer.ContractTests`), honoring Constitution Principles I and III with minimal core surface changes.
- **Alternatives considered**:
  - Weakening default `V10VersionAdapter` to always drop `theme` or accept bare mixins — rejected because it breaks strict `v1.0` compliance and existing `V10ComponentConverterAndValidationTests`.
  - Driving all 22 YAML cases solely in `A2Ui.Core.Tests` with zero cross-renderer parity — rejected in Clarification Q3.
  - Driving raw YAML node-identity/subscription assertions directly against live Avalonia/Blazor UI frameworks — rejected in Clarification Q3 because framework trees differ from the abstract adapter node model.
- *Unverified assumption*: After `sync-upstream-specs`, `adapter_conformance.yaml` either migrates Cases 8–10 to `@`-prefixed mixins or continues using bare draft syntax; additionally, `agent_function_action_failure_reports_expression_error` (Case 22) uses async `ObserveRpcTaskAsync`, which requires deterministic task awaiting in the test harness.
- *Verification*: Run `ConformanceAdapterTests` (22/22 cases), `V10ComponentConverterAndValidationTests`, and `AdapterConformanceParityContractSuite` under both `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests`.

## R4 — 100% `conformance/core/*.yaml` Completeness Guard & Shared YAML Loader

- **Decision**:
  - Extract `internal static class ConformanceYamlLoader` `[NEW]` in `tests/A2Ui.Core.Tests/` (using already-pinned `YamlDotNet` `18.1.2` and `MaxDepth = 128` doc/writer options) for the new `ConformanceDataModelTests.cs` and `ConformanceAdapterTests.cs` suites. Keep the 6 existing conformance runner files untouched to avoid gratuitous churn outside Milestone 5 scope.
  - Add `[NEW]` `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners()` in `tests/A2Ui.Core.Tests/ArchitectureInvariantTests.cs`. It enumerates every `*.yaml` file in `conformance/core/` (top-level), scans all `tests/A2Ui.Core.Tests/*.cs` conformance test files for active loader calls referencing each filename (excluding comments), asserts 100% of on-disk YAML files are wired to an active loader call, and asserts zero stale referenced filenames remain.
  - Preserve all pre-existing `ComplianceGap` and `MissingFixture` buckets across the 28 already-wired suites as-is unless directly modified by upstream sync deltas (Clarification Q2).
- **Rationale**: Prevents future upstream syncs from silently introducing unwired conformance suites while keeping Milestone 5 diff minimal and focused.
- **Alternatives considered**:
  - Refactoring all 6 existing conformance runners onto `ConformanceYamlLoader` in the same milestone — deferred as unnecessary churn unrelated to closing the 2 unwired suites.
  - Resolving pre-existing `ComplianceGap` buckets across the 28 already-wired suites — explicitly declined in Clarification Q2.
- *Unverified assumption*: None beyond existing repository layout (30 `conformance/core/*.yaml` files confirmed: 28 wired across 6 runners, 2 unwired).
- *Verification*: `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners()` passes in `tools/verify.ps1`.

## R5 — Dedicated Custom `@catalogId` Sample Project (`samples/A2Ui.CustomCatalog.Sample/`)

- **Decision**: Create one `Microsoft.NET.Sdk.Razor` class library project at `samples/A2Ui.CustomCatalog.Sample/A2Ui.CustomCatalog.Sample.csproj` (`net10.0`, `<IsPackable>false</IsPackable>`, CPM with zero inline package versions, zero `InternalsVisibleTo` access from any `src/` assembly) and register it under `/samples/` in `A2Ui.slnx` (22 → 23 projects; `A2Ui.Wasm.slnx` stays unchanged at 9 projects). It references `A2Ui.Core`, `A2Ui.Avalonia`, `A2Ui.Blazor`, and `A2Ui.Composer` plus `Avalonia` (for Avalonia control construction; no `Avalonia.Themes.*` needed inside the library), and contains:
  - `Catalog/catalog.json`: valid `v1.0` custom catalog schema for `https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json` defining `MetricCard` and `RatingBar`.
  - `SampleCustomCatalog.cs`: constants (`CatalogId`, `MetricCardType`, `RatingBarType`), schema loader (`LoadCatalogSchema()`), `MetricCardModel`, `RatingBarModel`, and AOT-safe parsing helpers built strictly on `GenericComponent` public helpers.
  - `Avalonia/`: `MetricCardCatalogEntry`, `RatingBarCatalogEntry`, and `SampleCustomCatalogAvaloniaExtensions` (`AddSampleCustomCatalog(this A2UiAvaloniaOptions)`).
  - `Blazor/`: `MetricCard.razor` + `.razor.cs`, `RatingBar.razor` + `.razor.cs` (strict CSP: zero `MarkupString`, zero inline `style="..."`, zero inline scripts; dynamic rating visuals use semantic `<button>` elements + CSS classes like `sample-rating-star--active`), and `SampleCustomCatalogBlazorExtensions` (`AddSampleCustomCatalog(this A2UiBlazorOptions)`).
  - `wwwroot/css/sample-custom-catalog.css`: optional sample stylesheet (at project root for `Microsoft.NET.Sdk.Razor` static web asset auto-discovery).
  - `Composer/`: `SampleCustomCatalogComposerData` (`CreateDemos()`, `CreateComponentUsages()`, `MergeSampleCustomCatalog(this A2UiComposerOptions)`) calling `BasicCatalogComposerData.MergeCustomCatalog(...)`.
  - Leave `samples/A2Ui.Avalonia.Gallery`, `samples/A2Ui.Blazor.Gallery`, `samples/A2Ui.Blazor.Composer.Host`, and `samples/A2Ui.Avalonia.Composer.Host` untouched (pure Basic Catalog `v1`, Clarification Q4).
  - Wire the sample project into `tests/A2Ui.Renderer.ContractTests`? No — keep `A2Ui.Renderer.ContractTests` referencing only `A2Ui.Core` and `A2Ui.TestHelpers`! Put `CustomCatalogContractSuite` inside `tests/A2Ui.Renderer.ContractTests/Suites/CustomCatalogContractSuite.cs` using only catalog IDs / JSON payloads / `IA2UiRendererTestDriver` abstractions, and reference `samples/A2Ui.CustomCatalog.Sample` from `tests/A2Ui.Avalonia.Tests`, `tests/A2Ui.Blazor.Tests`, and `tests/A2Ui.Composer.Tests`.
- **Rationale**: A single `Microsoft.NET.Sdk.Razor` sample project under `samples/` avoids multiplying sample `.csproj` files (simplicity/YAGNI), avoids tripping `ArchitectureInvariantTests.ProjectFiles_EnforceAotBrowserCpmAndLockStepBoundaries` (which enforces an explicit list of all `src/*.csproj` files), passes `ProjectFiles_TargetFrameworks_StayOnNet10` (`net10.0`), keeps zero footprint in shipped NuGet packages, and leaves `A2Ui.Renderer.ContractTests` strictly renderer-agnostic.
- **Alternatives considered**:
  - Splitting into 4 sample projects (Core/Avalonia/Blazor/Composer) — rejected as unnecessary boilerplate for a 2-component dogfood example.
  - Placing the sample under `src/` — rejected because it would fail `src/` lock-step/preview invariant checks and bloat shipped library packages.
  - Mounting the sample inside the Galleries or published WASM Composer hosts — explicitly declined in Clarification Q4.
- *Unverified assumption*: `samples/A2Ui.CustomCatalog.Sample` (`Microsoft.NET.Sdk.Razor` referencing `A2Ui.Avalonia` and `A2Ui.Blazor`) compiles cleanly under `TreatWarningsAsErrors=true`, `GenerateDocumentationFile=true`, and zero trimming warnings when exercised from `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, and `A2Ui.Composer.Tests`.
- *Verification*: `dotnet build A2Ui.slnx --configuration Release --tl:off`, `ArchitectureInvariantTests`, `CustomCatalogContractSuite` (Avalonia + Blazor), and `CustomCatalogComposerTests` (bUnit + headless Avalonia).

## R6 — Public Multi-Catalog API Ergonomics Polish & Avalonia `A2UiComposerHost` Bug Fix

- **Decision**: Apply only the concrete, high-value fixes uncovered during the read-only public API audit (all strictly AOT-compatible, browser-portable, zero `#if BROWSER`, zero `AgUi.Protocol` dependency in renderers):
  1. **Bug fix — `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs` (`SyncSurfaces`)**: Attach each new `A2UiSurface` to `this._surfacePanel.Children` **before** assigning `host.Surface = surface` (so `A2UiSurface.HostServicesProperty` inheritance is active before `EnsureRenderer()` runs). Without this fix, rendering ANY custom `@catalogId` surface in Avalonia `A2UiComposerHost` throws `A2UiCatalogException`.
  2. **Avalonia `IRenderContext` public API (`src/A2Ui.Avalonia/Catalog/IRenderContext.cs`, `src/A2Ui.Avalonia/RenderContext.cs`, `src/A2Ui.Avalonia/A2UiRenderer.cs`)**:
     - Add default-implemented members on `IRenderContext`: `A2UiProtocolVersion ProtocolVersion`, `IA2UiEvaluationContext? EvaluationContext`, and `void DispatchAction(A2UiComponent component, ComponentAction action)`.
     - Implement them in internal `RenderContext` so external zero-`InternalsVisibleTo` Avalonia catalog entries can discover protocol version (picking `A2UiJsonUtilities.V10Context` vs `V09Context`), run `CheckEvaluator`, and dispatch actions via `ActionDispatcher.Dispatch` preserving `component.CatalogId` on `UserActionEventArgs.CatalogId`.
  3. **Core AOT-safe `GenericComponent` & `DynamicValue` helpers (`src/A2Ui.Core/Components/GenericComponent.cs`, `src/A2Ui.Core/Bindings/DynamicValue.cs`)**:
     - Add public `[NEW]` helpers on `GenericComponent`: `TryGetDynamicValue(string name, A2UiProtocolVersion version, out DynamicValue? value)`, `TryGetAction(string name, A2UiProtocolVersion version, out ComponentAction? action)`, `TryGetString(string name, out string? value)`, `TryGetDouble(string name, out double value)`, `TryGetInt32(string name, out int value)`, `TryGetBoolean(string name, out bool value)` (internally routing to `A2UiJsonUtilities.V10Context` or `V09Context` to avoid the `A2UiJsonSerializerContext.Default` v0.9-fallback footgun).
     - Add public `[NEW]` `DynamicValue.BindingPath` returning `DataPath` for `DynamicValue.PathValue` and `null` otherwise.
  4. **Additive sub-catalog registration (`CatalogRegistryBuilder<TEntry>`, `A2UiAvaloniaOptions`, `A2UiBlazorOptions`)**:
     - Add `[NEW]` `CatalogRegistryBuilder<TEntry>.Register(string catalogId, TEntry entry, string? protocolVersion = null)` and make repeated `RegisterCatalog` calls for the same `catalogId` merge entries additively (throwing only on version mismatch or duplicate component type in the same sub-catalog, matching `Register`).
     - Add `[NEW]` `A2UiBlazorCatalogBuilderExtensions` in `Blazejewicz.A2Ui.Blazor.Catalog` (`Register<TComponent>`, `RegisterOrReplace<TComponent>`, `Register(string, RenderFragment<A2UiComponentContext>)` on `CatalogRegistryBuilder<A2UiBlazorCatalogEntry>`) so Blazor `options.RegisterCatalog(id, sub => ...)` matches top-level `A2UiBlazorOptions` ergonomics.
  5. **Renderer test driver custom-catalog constructors**:
     - Add optional `Action<A2UiAvaloniaOptions>? configureAvalonia = null` parameter to `AvaloniaHeadlessTestDriver` (`tests/A2Ui.Avalonia.Tests/Contract/AvaloniaHeadlessTestDriver.cs`) and optional `Action<A2UiBlazorOptions>? configureBlazor = null` parameter to `BlazorBunitTestDriver` (`tests/A2Ui.Blazor.Tests/Contract/BlazorBunitTestDriver.cs`).
     - Leave `IA2UiRendererTestDriver` and `PlaywrightRendererTestDriver` unchanged (no interface churn).
- **Rationale**: Every change fixes a verified bug or genuine zero-`InternalsVisibleTo` friction encountered by any real custom-catalog consumer while keeping the diff compact and strictly AOT-safe.
- **Alternatives considered**:
  - Leaving `A2UiComposerHost.SyncSurfaces` ordering untouched — rejected because custom `@catalogId` surfaces crash in Avalonia Composer tests.
  - Adding `RegisterCustomCatalog` to `IA2UiRendererTestDriver` — rejected because `A2Ui.Renderer.ContractTests` has no dependency on Avalonia/Blazor options types and `PlaywrightRendererTestDriver` drives the unchanged Basic Catalog Gallery.
  - Exposing internal `CheckHelper` or `RenderContext.DetachFromParent` — deferred unless concrete dogfooding requires them (YAGNI).
- *Unverified assumption*: Adding default interface implementations on `IRenderContext` and optional constructor parameters on `AvaloniaHeadlessTestDriver` / `BlazorBunitTestDriver` compiles cleanly under C# 14, `TreatWarningsAsErrors=true`, and AOT/trimming analysis.
- *Verification*: Release build of `A2Ui.slnx`, trimmed publish of `A2Ui.Wasm.slnx`, Tier 0/1/2/3 tests via `tools/verify.ps1 -E2E -Wasm`.

## R7 — `0.6.0` Lock-Step Release Metadata & Custom Catalog Guide (`docs/custom-catalogs.md`)

- **Decision**:
  - Bump `<VersionPrefix>` in `Directory.Build.props` from `0.5.0` to `0.6.0` (updating all 5 `lock-step:a2ui` packages: `AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor`).
  - Keep the 3 preview Composer packages (`A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia`) outside `lock-step:a2ui` at `0.2.0-preview.1` (the `A2UiComposerHost.SyncSurfaces` fix is an internal ordering bugfix with zero public API change).
  - Author `docs/custom-catalogs.md` `[NEW]` with copy-pasteable end-to-end steps matching actual shipped public APIs (schema authoring, `GenericComponent` parsing, Avalonia registration, Blazor strict-CSP registration, Composer merging via `BasicCatalogComposerData.MergeCustomCatalog`, and cross-renderer contract testing), plus a note that external `a2ui` CLI validation is an optional manual check.
  - Update `CHANGELOG.md` with the `0.6.0` section (recording upstream sync SHA or clean no-op, 30/30 conformance closure, `V10VersionAdapter` `strictMode: false`, `DataModel` reactivity & forbidden segments, public multi-catalog ergonomics polish, `A2UiComposerHost` ordering fix, `samples/A2Ui.CustomCatalog.Sample`, and `docs/custom-catalogs.md`).
  - Update `README.md` and `AGENTS.md` §3–4 to link `docs/custom-catalogs.md`, note core conformance suite coverage (`30/30` or synced total), and treat `A2Ui.slnx` and `A2Ui.Wasm.slnx` (plain XML solution files) as the authoritative source of truth for live project counts and inventories rather than duplicating hardcoded counts (`21`/`23`) in prose.
- **Rationale**: Maintains exact package-train discipline (Constitution Principle V), keeps documentation truthful to `A2Ui.slnx` and shipped public APIs, and avoids any premature `1.0.0` freeze or NuGet.org OIDC publishing changes.
- **Alternatives considered**:
  - Bumping `A2Ui.Composer*` to `0.2.0-preview.2` — unnecessary unless implementation introduces a public API change in a Composer package.
  - Adding mandatory external `a2ui` CLI execution to `tools/verify.*` — explicitly out of scope per `spec.md` (`FR-012`).
- *Unverified assumption*: None.
- *Verification*: `tools/pack.sh` inspection (verifying `0.6.0` on `lock-step:a2ui` packages and zero sample types inside packed `.nupkg`), `ArchitectureInvariantTests`, and `tools/verify.ps1 -E2E -Wasm`.
