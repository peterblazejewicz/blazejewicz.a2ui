# Phase 1 Data Model: Upstream Conformance 30/30 Closure and Custom @catalogId Authoring DX

**Feature**: `005-conformance-30-and-custom-catalog-dx` | **Date**: 2026-12-28 | **Spec**: [spec.md](spec.md)

## 1. `DataModel` Path Subscription & Change Notification

Extends `Blazejewicz.A2Ui.Core.Surfaces.DataModel` (`src/A2Ui.Core/Surfaces/DataModel.cs`):

| Concept | Type / Field | Validation / Rules |
|---------|-------------|--------------------|
| Normalized Pointer | Canonical RFC 6901 pointer string | Collapses leading/trailing/consecutive slashes (`""` and `"///"` normalize to `"/"`, `"/foo/"` → `"/foo"`, `"//a///b//"` → `"/a/b"`). |
| Forbidden Segments | `{"__proto__", "constructor", "prototype"}` | Rejected on `Apply`, `Delete`, `TryGetValue`, `ResolvePath`, and `Subscribe` with `JsonException` containing `"Forbidden path segment"`. |
| Subscription Entry `[NEW]` | `(string NormalizedPath, Action<JsonElement?> Listener)` | Preserves duplicates (two subscriptions on the same path each fire once). Returns an `IDisposable` handle removing only that entry. |
| Raw Lookup `[NEW]` | `TryGetValue(string path, out JsonElement value)` | Returns `false` when path is absent; returns `true` with cloned/immutable `JsonElement` when present (distinguishing absent from explicit value). |
| Disposal Lifecycle `[NEW]` | `DataModel.Dispose()` (`IDisposable`) | Clears all active subscriptions so subsequent mutations emit zero notifications. |

**Notification state transitions**:
- `Absent → Present` (via `Apply` / `SetSnapshot`): fires exact, ancestor (including `/`), and affected descendant observers (segment-boundary matched only: `/foo` never notifies `/foobar`).
- `Present → Same Value` (`JsonNode.DeepEquals`): suppresses notifications for all observers.
- `Present → Different Value`: fires exact, ancestor, and descendant observers whose own resolved value changed or transitioned presence.
- `Present → Absent` (`Delete` / root replacement): fires deleted path, ancestors, and descendants that were previously present; descendants that were absent both before and after do not fire.
- `Absent → Absent` (`Delete` on absent deep path or out-of-range array index): no-op, zero notifications.

## 2. `V10VersionAdapter` & `SurfaceManagerOptions` Strict/Permissive Mode

| Entity / Property | Type | Default | Behavior |
|-------------------|------|---------|----------|
| `V10VersionAdapter.StrictMode` `[NEW]` | `bool` | `true` | `true`: unconditionally throws `A2UiMessageValidationException` on `createSurface.theme` (`VALIDATION_FAILED`). `false`: permits `"theme"` in raw property allowlist and drops it (`Theme = null`). |
| `SurfaceManagerOptions.StrictMode` `[NEW]` | `bool` | `true` | Orthogonal to `ErrorHandlingMode`. Passed by instance `SurfaceManager.Process` / `TryProcess` to `VersionAdapterFactory.GetAdapter(..., strictMode)`. |

## 3. `CheckEvaluationResult` & `AccessibilityProjectionResult` Refinements

| Entity | Fields | Rules |
|--------|--------|-------|
| `CheckEvaluationResult` | `bool IsValid`, `string? Message`, `string Severity`, `string? Code = null` `[NEW]` | Preserves `"code"` from `ValidationResult` JSON objects in `CheckEvaluator.ParseCheckResult`. Retains compatibility with 3-arg callers. |
| `AccessibilityProjectionResult` | `string? Label`, `string? Description`, `string? Live`, `bool IsHidden` | Explicit `Accessibility.Label` wins. When absent, `AccessibilityProjection.Project` falls back to implicit single-child `TextComponent.Text` (e.g., `Button` → `child` → `Text`), alongside existing `ImageComponent.Description` fallback. |

## 4. Custom Catalog Sample (`https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json`)

Lives strictly inside `samples/A2Ui.CustomCatalog.Sample/` (`<IsPackable>false</IsPackable>`, zero footprint in shipped NuGet libraries).

### `MetricCard`

| Property | JSON Type | Required | Description |
|----------|-----------|----------|-------------|
| `component` | `"MetricCard"` | Yes | Component type discriminator |
| `@catalogId` | `string` | Yes (on mixed `v1.0` surface) | `"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json"` |
| `title` | `DynamicString` | Yes | Heading label (`@path`, `@call`, or literal string) |
| `value` | `DynamicString` | Yes | Primary metric value (`@path`, `@call`, or literal string) |
| `unit` | `DynamicString` | No | Optional unit/suffix label (e.g., `"ms"`, `"%"`) |
| `trend` | `"up" \| "down" \| "neutral"` | No | Optional trend indicator mapped to semantic CSS classes / desktop indicator |
| `child` | `ComponentId` | No | Optional nested child component slot rendered via `RenderChild` / `<A2UiNode>` |
| `@accessibility` | `AccessibilityAttributes` | No | Optional accessibility metadata |

### `RatingBar`

| Property | JSON Type | Required | Description |
|----------|-----------|----------|-------------|
| `component` | `"RatingBar"` | Yes | Component type discriminator |
| `@catalogId` | `string` | Yes (on mixed `v1.0` surface) | `"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json"` |
| `label` | `DynamicString` | Yes | Accessible label / prompt |
| `value` | `DynamicNumber` | Yes | Current rating value; writable `@path` updates `DataModel` via `InputValueCodec.EncodeNumber` |
| `max` | `integer` (`1..10`) | No (default `5`) | Number of interactive rating steps |
| `action` | `Action` | No | Optional event or local function call dispatched on rating selection |
| `@checks` | `CheckRule[]` | No | Optional validation checks evaluated via `CheckEvaluator` |
| `@accessibility` | `AccessibilityAttributes` | No | Optional accessibility metadata |

**Validation & CSP invariants**:
- On Blazor, `MetricCard` and `RatingBar` emit zero `MarkupString`, zero inline `style="..."`, and zero inline scripts. `RatingBar` uses semantic buttons (`type="button"`, `aria-label`, `aria-pressed`) with CSS classes (`sample-rating-star`, `sample-rating-star--active`).
- Unregistered custom `@catalogId`, unknown component type inside the registered custom catalog, or mismatched protocol version (`0.9` vs `1.0`) fails safely with diagnostics via `CatalogRegistry<TEntry>.ResolveEntryCore` — zero silent fallback to Basic Catalog.

## 5. Core Conformance Suite Inventory

| Suite Group | Count (baseline) | Runner (`tests/A2Ui.Core.Tests/`) | Pre-Existing Gap Buckets |
|-------------|-----------------|----------------------------------|--------------------------|
| Already-wired suites | 28 | 6 existing runner classes | Preserved as-is unless affected by upstream sync |
| `data_model.yaml` | 1 (52 cases) | `ConformanceDataModelTests.cs` `[NEW]` | None expected (all 52 active) |
| `adapter_conformance.yaml` | 1 (22 cases) | `ConformanceAdapterTests.cs` `[NEW]` + parity subset in `AdapterConformanceParityContractSuite.cs` `[NEW]` | None expected (`strictMode: false` covers Case 11; bare draft keys in Cases 8–10 handled per research R3) |
| **Total** | **30** (+ any synced additions) | Guarded by `ArchitectureInvariantTests.ConformanceCoreSuites_AllYamlFilesAreWiredToTestRunners()` `[NEW]` | Zero silently skipped suites |

## 6. Package Train Release Metadata

| Train | Packages | Current | Milestone 5 Target | `<LockStepTrain>` |
|-------|----------|---------|--------------------|-------------------|
| Core / Renderers | `AgUi.Protocol`, `A2Ui.Core`, `A2Ui.AgUi`, `A2Ui.Avalonia`, `A2Ui.Blazor` | `0.5.0` | **`0.6.0`** (`Directory.Build.props`) | `a2ui` |
| Preview Composer | `A2Ui.Composer`, `A2Ui.Composer.Blazor`, `A2Ui.Composer.Avalonia` | `0.2.0-preview.1` | **`0.2.0-preview.1`** (unchanged; outside train) | *(omitted)* |
| Sample | `samples/A2Ui.CustomCatalog.Sample` | *(new)* | `<IsPackable>false</IsPackable>` (not published) | *(none)* |
