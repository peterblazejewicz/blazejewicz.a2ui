# Contract: Core Component Codec, Polymorphic Hooks, and Schema Guards

**Feature**: `specs/006-core-component-codec-and-schema-guards`  
**Date**: 2026-12-28

## 1. Internal Core Codec Contracts (`src/A2Ui.Core/Components/`)

Accessible to `tests/A2Ui.Core.Tests/` via existing `<InternalsVisibleTo Include="A2Ui.Core.Tests" />` in `src/A2Ui.Core/A2Ui.Core.csproj`. Zero new public types are introduced in `Blazejewicz.A2Ui.Core`.

```csharp
internal sealed class ComponentCodec
{
    public required string ComponentType { get; init; }
    public required Type ClrType { get; init; }
    public required FrozenSet<string> ConsumedProperties { get; init; }
    public required Func<JsonElement, string, JsonSerializerOptions, A2UiComponent> Read { get; init; }
    public required Action<Utf8JsonWriter, A2UiComponent, JsonSerializerOptions> Write { get; init; }
}

internal static class ComponentCodecRegistry
{
    public static FrozenDictionary<string, ComponentCodec> ByWireName { get; }
}

internal static class ComponentCodecHelpers
{
    public static string? GetOptionalString(JsonElement root, string propertyName, string componentId);
    public static double? GetOptionalDouble(JsonElement root, string propertyName, string componentId);
    public static bool? GetOptionalBoolean(JsonElement root, string propertyName, string componentId);
    public static T? ReadOptional<T>(JsonElement root, string propertyName, JsonSerializerOptions options);
    public static void WriteOptionalString(Utf8JsonWriter writer, string propertyName, string? value);
    public static void WriteOptionalBoolean(Utf8JsonWriter writer, string propertyName, bool? value);
    public static void WriteOptional<T>(Utf8JsonWriter writer, string propertyName, T? value, JsonSerializerOptions options);
}
```

Each concrete non-generic subtype declares:

```csharp
internal static ComponentCodec Codec { get; }
```

### Invariants
- Zero runtime reflection inside `ComponentCodec`, `ComponentCodecHelpers`, `ComponentCodecRegistry`, and `A2UiComponentConverter`.
- `ReadOptional<T>` and `WriteOptional<T>` resolve metadata strictly via `A2UiJsonUtilities.GetTypeInfo<T>(options)`.
- `ComponentCodec.ConsumedProperties` contains **only** the component-specific JSON property names parsed by `ComponentCodec.Read` (exact equality with `[JsonPropertyName]` properties declared directly on `ClrType`, excluding `[JsonIgnore]`).
- `ComponentCodecRegistry.ByWireName` uses `StringComparer.Ordinal` and maps every `codec.ComponentType` to its `ComponentCodec` (19 entries at baseline: 18 Basic Catalog `v1` + `TableComponent`).

## 2. Internal Base Component Hooks (`src/A2Ui.Core/Components/A2UiComponent.cs`)

```csharp
internal readonly record struct AdditionalChildReference(string ChildId, string RelativePointerSegment);

public abstract record A2UiComponent
{
    internal IEnumerable<DynamicValue> EnumerateDynamicValues();
    private protected virtual IEnumerable<DynamicValue> EnumerateComponentDynamicValues() => [];
    internal virtual IEnumerable<AdditionalChildReference> EnumerateAdditionalChildIds() => [];
}
```

### Behavioral Guarantees
- `EnumerateDynamicValues()` yields (when non-null):
  1. `this.Text`
  2. `this.Label`
  3. Each `check.Condition` from `this.Checks`
  4. `this.Accessibility.Label`, `this.Accessibility.Description`, `this.Accessibility.Hidden`
  5. Every value yielded by `this.EnumerateComponentDynamicValues()`
- `ButtonComponent.EnumerateComponentDynamicValues()` yields `new DynamicValue.FunctionValue(action.FunctionCall)` when `Action?.FunctionCall` is non-null, `action.Event.UserMessage` when non-null, and every entry of `action.Event.Context.Values`.
- `TableComponent.EnumerateComponentDynamicValues()` yields `this.Rows` when non-null (fixes the missing binding-validation defect).
- `ModalComponent.EnumerateAdditionalChildIds()` yields `(Trigger, "trigger")` when `!string.IsNullOrEmpty(Trigger)` and `(Content, "content")` when `!string.IsNullOrEmpty(Content)`.
- `TabsComponent.EnumerateAdditionalChildIds()` yields `(tabs[i].Child, $"tabs/{i}/child")` for each tab where `!string.IsNullOrEmpty(tabs[i].Child)`.

## 3. Consumer Behavior Contracts

| Existing Member | File | Contract |
|-----------------|------|----------|
| `A2UiComponentConverter.Read` | `src/A2Ui.Core/Components/A2UiComponentConverter.Read.cs` | Parses common fields once, looks up `ComponentCodecRegistry.ByWireName`, calls `codec.Read` (or builds `GenericComponent` on miss), filters properties using `commonProps` + `codec.ConsumedProperties`, validates `v1.0` extension keys via `ValidateV10PropertyName`, and attaches common fields + `ExtensionData` (non-generic only) via `record with`. Preserves all 10 removed stale keys in `ExtensionData` rather than dropping them. |
| `A2UiComponentConverter.Write` | `src/A2Ui.Core/Components/A2UiComponentConverter.Write.cs` | Writes common fields once; checks `if (value is GenericComponent gc)` **before** registry lookup (protects manually created `GenericComponent` instances with a known wire name); otherwise invokes `codec.Write`; then writes `value.ExtensionData`. |
| `RpcHandler.ValidateComponentBindings` | `src/A2Ui.Core/Rpc/RpcHandler.cs` | Iterates `c.EnumerateDynamicValues()`, calling `this.InspectDynamicValue(dv)`; inspects `GenericComponent.Properties.Values` and `c.ExtensionData.Values` via `this.InspectJsonElement(el)`. Removes the 13-branch `switch (c)`. Rejects `AllowedCallers.AgentOnly` inside `TableComponent.Rows` with `A2UiMessageValidationException`. |
| `Surface.GetRootComponents` | `src/A2Ui.Core/Surfaces/Surface.cs` | Collects `c.Child`, `c.Children.Ids`, `c.Children.Template.ComponentId`, and `c.EnumerateAdditionalChildIds()` (`.ChildId`). Removes `ModalComponent`/`TabsComponent` type checks. |
| `CompositionValidator.ExtractChildEdges` | `src/A2Ui.Core/Validation/CompositionValidator.cs` | Emits `ChildEdge` entries for `parent.Child`, `parent.Children.Ids`, `parent.Children.Template`, and `parent.EnumerateAdditionalChildIds()` with path `$"/components/{parentIndex}/{additional.RelativePointerSegment}"`. Removes `ModalComponent`/`TabsComponent` type checks. |
| `V10VersionAdapter.ValidateComponentsV10` | `src/A2Ui.Core/Versioning/V10VersionAdapter.cs` | Unchanged (Clarification Q2). Continues rejecting non-empty `ExtensionData` on concrete non-generic components in `v1.0`. |
| `A2UiJsonSerializerContext` | `src/A2Ui.Core/A2UiJsonSerializerContext.cs` | Unchanged (Clarification Q1). Retains all 19 concrete component `[JsonSerializable(typeof(...))]` entries. |

## 4. Test Helper Contract (`tests/A2Ui.TestHelpers/BasicCatalogSchemaLoader.cs`)

```csharp
namespace Blazejewicz.A2Ui.TestHelpers;

public static class BasicCatalogSchemaLoader
{
    public static string CatalogJsonPath { get; }
    public static IReadOnlyList<string> ComponentNames { get; }
    public static IReadOnlySet<string> ComponentNameSet { get; }
}
```

- Walks upward from `AppContext.BaseDirectory` looking for `A2Ui.slnx`; throws `InvalidOperationException` if not found or if `catalogs/basic/v1/catalog.json` lacks a `"components"` object.
- Returns deterministic ordinal-sorted names (`18` at baseline).
- Referenced by `A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Composer.Tests`, and `A2Ui.Wasm.E2E.Tests` (with `A2Ui.TestHelpers.csproj` added to `A2Ui.Wasm.slnx`).

## 5. Completeness Guard Contracts (Tier 0 & Tier 3)

| Test Project / File | Assertions |
|---------------------|------------|
| `tests/A2Ui.Core.Tests/ComponentCodecAndSchemaGuardTests.cs` | (1) Every concrete non-generic `A2UiComponent` subtype is registered in `ComponentCodecRegistry.ByWireName`; (2) `BasicCatalogSchemaLoader.ComponentNames` is a subset of `ComponentCodecRegistry.ByWireName.Keys`; (3) each codec's `ConsumedProperties` equals declared `[JsonPropertyName]` properties on `codec.ClrType` (excluding `[JsonIgnore]`); (4) every concrete non-generic subtype has a generated `JsonTypeInfo<T>` property on `A2UiJsonSerializerContext` (and `A2UiJsonSerializerContext.Default.GetTypeInfo(typeof(A2UiComponent)) is not null`); (5) every `DynamicValue` property (plus nested `ChoiceOption.Label`, `TabDefinition.Title`, `ComponentAction`, and common `Text`/`Label`/`Checks`/`Accessibility`) is caught by `RpcHandler.ValidateComponentBindings` against an `AllowedCallers.AgentOnly` sentinel; (6) `TableComponent.Rows` regression test; (7) all 10 removed stale properties preserve in `ExtensionData` on `v0.9`/`v0.9.1` and trigger `v1.0` validation; (8) `Surface.GetRootComponents()` and `CompositionValidator.Validate()` parity for `Modal` and `Tabs`. |
| `tests/A2Ui.Avalonia.Tests/Catalog/CatalogRegistryTests.cs` | `CatalogRegistry.CreateDefault().RegisteredTypes` matches `BasicCatalogSchemaLoader.ComponentNames` (no hardcoded `18` or inline list). |
| `tests/A2Ui.Blazor.Tests/BlazorCatalogCompletenessTests.cs` | `A2UiBlazorCatalog.CreateDefault().RegisteredTypes` matches `BasicCatalogSchemaLoader.ComponentNames`. |
| `tests/A2Ui.Composer.Tests/BasicCatalogComposerDataTests.cs` | `BasicCatalogComposerData.CreateDefaultComponentUsages().Keys` matches `BasicCatalogSchemaLoader.ComponentNames`; custom-merge count uses `BasicCatalogSchemaLoader.ComponentNames.Count + 1`. |
| `tests/A2Ui.Wasm.E2E.Tests/Suites/{AvaloniaWasmComposerHostE2eTests,BlazorWasmComposerHostE2eTests,GitHubPagesStaticSiteE2eTests}.cs` | `COMPONENT_USAGES` count and key checks derive from `BasicCatalogSchemaLoader.ComponentNames` (zero hardcoded `18`). |
