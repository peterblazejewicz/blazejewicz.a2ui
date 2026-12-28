# Contract: Core Conformance 30/30 & Core API Refinements

**Feature**: `005-conformance-30-and-custom-catalog-dx` | **Date**: 2026-12-28 | **Spec**: [spec.md](../spec.md)

All additions below are strictly AOT-compatible (`<IsAotCompatible>true</IsAotCompatible>`), browser-portable (`<SupportedPlatform Include="browser" />`), and warning-free under `TreatWarningsAsErrors=true`.

## 1. `DataModel` Contract (`src/A2Ui.Core/Surfaces/DataModel.cs`)

- `DataModel` MUST implement `IDisposable`.
- `[NEW]` `public bool TryGetValue(string path, out JsonElement value)`:
  - MUST reject forbidden path segments (`"__proto__"`, `"constructor"`, `"prototype"`) by throwing `JsonException` with message containing `"Forbidden path segment"`.
  - MUST return `false` when the path does not exist; MUST return `true` with an immutable value when present.
- `[NEW]` `public IDisposable Subscribe(string path, Action<JsonElement?> listener)`:
  - MUST reject `null` `listener` (`ArgumentNullException`) and forbidden path segments (`JsonException` containing `"Forbidden path segment"`).
  - MUST normalize `path` (collapse leading/trailing/consecutive slashes; empty/`///` → `/`).
  - MUST allow multiple observers on the same path, invoking each matching observer once per changing mutation.
  - MUST route notifications to exact, ancestor (including `/`), and descendant paths using strict segment-boundary matching (`/foo` MUST NOT notify `/foobar`).
  - MUST suppress notifications when the observed value is unchanged before vs. after (including absent→absent descendants and same-value rewrites).
  - Returned `IDisposable` MUST detach only that subscription.
- `Dispose()` MUST detach all active subscriptions so subsequent mutations emit zero notifications.
- `Apply`, `Delete`, and `ResolvePath` MUST reject all 3 forbidden segments (`"__proto__"`, `"constructor"`, `"prototype"`) with `JsonException` containing `"Forbidden path segment"`.

## 2. `V10VersionAdapter`, `VersionAdapterFactory`, and `SurfaceManagerOptions`

- `[NEW]` `public V10VersionAdapter(bool strictMode)` (default parameterless constructor `public V10VersionAdapter() : this(strictMode: true)` remains strict).
- `[NEW]` `public bool StrictMode { get; }` on `V10VersionAdapter`.
  - When `StrictMode == true`: `createSurface.theme` (non-null) MUST throw `A2UiMessageValidationException` (`VALIDATION_FAILED`), preserving existing strict behavior.
  - When `StrictMode == false`: `createSurface.theme` MUST be accepted in the raw property allowlist and dropped (`Theme = null` on `A2UiOperation.CreateSurface`) with zero errors.
- `[NEW]` `VersionAdapterFactory.GetAdapter(string? version, bool strictMode)` and `VersionAdapterFactory.GetAdapter(JsonElement root, bool strictMode)`:
  - Existing 1-arg overloads MUST remain strict (`strictMode: true`).
- `[NEW]` `public bool StrictMode { get; set; } = true;` on `SurfaceManagerOptions`.
  - Instance `SurfaceManager.Process(AgentToRendererMessage)`, `Process(JsonElement)`, `TryProcess(string)`, and `TryProcess(JsonElement)` MUST honor `this._options.StrictMode`.
  - `StrictMode` MUST remain orthogonal to `ErrorHandlingMode`.

## 3. Core Rendering & Validation Refinements

- `src/A2Ui.Core/A2UiErrorCodes.cs`:
  - `[NEW]` `public const string UnknownComponentType = "UNKNOWN_COMPONENT_TYPE";`
  - `[NEW]` `public const string CyclicReference = "CYCLIC_REFERENCE";`
- `src/A2Ui.Core/Functions/BuiltInFunctions.cs`:
  - `OpenUrl` user-activation failure MUST throw `A2UiEvaluationException` with `ErrorCode = A2UiErrorCodes.ExpressionError`.
- `src/A2Ui.Core/Rendering/ActionDispatcher.cs`, `IA2UiEvaluationContext.cs`, `SurfaceEvaluationSession.cs`:
  - `ActionDispatcher.Dispatch` and `InvokeActionFunction` MUST accept `[NEW]` `bool userActivation = true` (via optional parameter or overload preserving existing call sites). When `userActivation == false`, user-activation-gated functions MUST fail with `EXPRESSION_ERROR`.
- `src/A2Ui.Core/Rendering/CheckEvaluator.cs`:
  - `CheckEvaluationResult` MUST expose `[NEW]` `string? Code = null`, populated from `"code"` when present in a `ValidationResult` JSON object. Existing 3-argument construction MUST remain compatible.
- `src/A2Ui.Core/Rendering/AccessibilityProjection.cs`:
  - When explicit `Accessibility.Label` is null/empty, `AccessibilityProjection.Project` MUST fall back to child `TextComponent.Text` (e.g., `ButtonComponent.Child` referencing a `TextComponent`) before returning `null`. Explicit `Accessibility.Label` MUST always override the implicit label.

## 4. Conformance Runners & Completeness Guard (`tests/A2Ui.Core.Tests/`)

- `[NEW]` `ConformanceYamlLoader`: shared `YamlDotNet` (`18.1.2`) representation loader with `MaxDepth = 128` used by the new YAML runners.
- `[NEW]` `ConformanceDataModelTests.cs`: loads and executes 100% of `conformance/core/data_model.yaml` (52 cases at baseline), supporting ops `get`, `set`, `delete`, `dispose`, and `mutate_input`.
- `[NEW]` `ConformanceAdapterTests.cs`: loads and executes 100% of `conformance/core/adapter_conformance.yaml` (22 cases at baseline) via a deterministic headless adapter harness supporting all 5 ops (`process_messages`, `user_input`, `user_gesture`, `programmatic_invoke`, `unmount_surface`) and all 12 `expect*` assertion keys. If upstream YAML retains bare draft keys (`catalogId`, `checks`, `accessibility`) in `v1.0` payloads after sync, normalization MUST live exclusively inside the test loader and MUST NOT weaken strict `V10VersionAdapter` validation.
- `[NEW]` `AdapterConformanceParityContractSuite.cs` in `tests/A2Ui.Renderer.ContractTests/Suites/`: pins key cross-renderer adapter parity scenarios executed by both `A2Ui.Avalonia.Tests` and `A2Ui.Blazor.Tests`.
- `[NEW]` `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners()`:
  - MUST enumerate all `*.yaml` files in `conformance/core/`.
  - MUST fail if any `conformance/core/*.yaml` file lacks an active YAML loader call (outside comments) in `tests/A2Ui.Core.Tests/`.
  - MUST fail if any referenced `conformance/core/*.yaml` filename does not exist on disk.
  - Pre-existing `ComplianceGap` and `MissingFixture` buckets in the 28 already-wired suites remain explicitly tracked as-is unless changed by upstream sync.
