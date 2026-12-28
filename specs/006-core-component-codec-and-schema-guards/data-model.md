# Data Model: Core Component Codec Consolidation and Schema Guards

**Feature**: `specs/006-core-component-codec-and-schema-guards`  
**Date**: 2026-12-28

## Entities

### 1. `ComponentCodec` (`internal sealed class`, `src/A2Ui.Core/Components/ComponentCodec.cs`)

Collocated serialization descriptor for one concrete non-generic `A2UiComponent` subtype.

| Field | Type | Constraints / Notes |
|-------|------|---------------------|
| `ComponentType` | `string` | Wire discriminator (exact match with `A2UiComponent.Component` and `catalogs/basic/v1/catalog.json` key for Basic Catalog components). Non-empty, ordinal comparison. |
| `ClrType` | `Type` | Concrete `sealed record` subtype deriving from `A2UiComponent` (never `GenericComponent`). |
| `ConsumedProperties` | `FrozenSet<string>` | Ordinal set of **component-specific** JSON property names actually read by `Read` (excludes the 12 common keys — `component` discriminator + 11 common fields — managed by `A2UiComponentConverter`, and excludes all 10 removed stale keys). |
| `Read` | `Func<JsonElement, string, JsonSerializerOptions, A2UiComponent>` | Reads only component-specific properties from `root`, using `id` for error messages and `options` for version-scoped `A2UiJsonUtilities.GetTypeInfo<T>(options)`. Returns concrete instance with placeholder common fields (`Id = id`) before `A2UiComponentConverter.Read` applies common fields + `ExtensionData` via `with`. |
| `Write` | `Action<Utf8JsonWriter, A2UiComponent, JsonSerializerOptions>` | Casts `value` to its concrete subtype and writes only component-specific non-null/non-empty properties using `A2UiJsonUtilities.GetTypeInfo<T>(options)`. |

### 2. `ComponentCodecRegistry` (`internal static class`, `src/A2Ui.Core/Components/ComponentCodecRegistry.cs`)

Central lookup registry mapping wire discriminator strings to `ComponentCodec` descriptors.

| Member | Type | Constraints / Notes |
|--------|------|---------------------|
| `ByWireName` | `FrozenDictionary<string, ComponentCodec>` | `StringComparer.Ordinal`; contains all 19 concrete non-generic descriptors (18 Basic Catalog `v1` + extension `Table`). |

### 3. `AdditionalChildReference` (`internal readonly record struct`, `src/A2Ui.Core/Components/A2UiComponent.cs`)

Represents a component-specific child reference outside the standard `child` and `children` properties.

| Field | Type | Constraints / Notes |
|-------|------|---------------------|
| `ChildId` | `string` | Non-empty referenced component ID. |
| `RelativePointerSegment` | `string` | RFC 6901 segment relative to `/components/{parentIndex}/` (e.g., `"trigger"`, `"content"`, `"tabs/0/child"`). |

### 4. `A2UiComponent` Polymorphic Hooks (`src/A2Ui.Core/Components/A2UiComponent.cs`)

| Member | Accessibility | Behavior |
|--------|---------------|----------|
| `EnumerateDynamicValues()` | `internal` | Non-virtual; yields `Text`, `Label`, each `Checks[i].Condition`, non-null `Accessibility.Label`/`Description`/`Hidden`, then delegates to `EnumerateComponentDynamicValues()`. |
| `EnumerateComponentDynamicValues()` | `private protected virtual` | Default returns `[]`; overridden by concrete subtypes holding dynamic values (including `TableComponent.Rows`). |
| `EnumerateAdditionalChildIds()` | `internal virtual` | Default returns `[]`; overridden by `ModalComponent` and `TabsComponent`. |

### 5. `BasicCatalogSchemaLoader` (`public static class`, `tests/A2Ui.TestHelpers/BasicCatalogSchemaLoader.cs`)

Shared test helper reading the single upstream schema authority (`catalogs/basic/v1/catalog.json`).

| Member | Type | Constraints / Notes |
|--------|------|---------------------|
| `ComponentNames` | `IReadOnlyList<string>` | Cached, ordinal-sorted list of keys under `"components"` in `catalogs/basic/v1/catalog.json` (18 at baseline). |
| `ComponentNameSet` | `IReadOnlySet<string>` | Cached ordinal `FrozenSet<string>` / `HashSet<string>` matching `ComponentNames`. |
| `CatalogJsonPath` | `string` | Resolved absolute path to `catalogs/basic/v1/catalog.json` found by walking up from `AppContext.BaseDirectory` to `A2Ui.slnx`. |

## Relationships

- `A2UiComponent` (1) ← concrete non-generic subtype (19) ↔ `ComponentCodec` (1, static `Codec` property on the subtype).
- `ComponentCodecRegistry.ByWireName` indexes all 19 `ComponentCodec` instances by `ComponentType`.
- `A2UiComponentConverter.Read` / `Write` consult `ComponentCodecRegistry.ByWireName` (falling back to `GenericComponent` on unknown wire names).
- `RpcHandler.ValidateComponentBindings` consumes `A2UiComponent.EnumerateDynamicValues()`, plus `GenericComponent.Properties.Values` and `A2UiComponent.ExtensionData.Values`.
- `Surface.GetRootComponents` and `CompositionValidator.ExtractChildEdges` both consume `A2UiComponent.EnumerateAdditionalChildIds()`.
- `BasicCatalogSchemaLoader` drives expectations in `A2Ui.Core.Tests`, `A2Ui.Avalonia.Tests`, `A2Ui.Blazor.Tests`, `A2Ui.Composer.Tests`, and `A2Ui.Wasm.E2E.Tests`.

## Complete 19-Component Descriptor Matrix

Common fields handled once by `A2UiComponentConverter` (excluded from per-codec `ConsumedProperties`):
- `v0.9` / `v0.9.1`: `component`, `id`, `catalogId`, `weight`, `parent`, `child`, `children`, `accessibility`, `metadata`, `checks`, `text`, `label`
- `v1.0`: `component`, `id`, `@catalogId`, `weight`, `parent`, `child`, `children`, `@accessibility`, `@metadata`, `@checks`, `text`, `label`

| # | Wire Name | CLR Type | `ConsumedProperties` (exact) | Removed Stale Keys | `EnumerateComponentDynamicValues()` | `EnumerateAdditionalChildIds()` |
|---|-----------|----------|------------------------------|--------------------|-------------------------------------|---------------------------------|
| 1 | `Text` | `TextComponent` | `variant`, `description` | — | `Description` | — |
| 2 | `Button` | `ButtonComponent` | `variant`, `action` | — | `Action.FunctionCall` (wrapped as `DynamicValue.FunctionValue`), `Action.Event.UserMessage`, `Action.Event.Context.Values` | — |
| 3 | `Column` | `ColumnComponent` | `justify`, `align`, `direction` | — | — | — |
| 4 | `Row` | `RowComponent` | `justify`, `align`, `direction` | — | — | — |
| 5 | `Card` | `CardComponent` | *(empty)* | — | — | — |
| 6 | `Icon` | `IconComponent` | `name` | — | `Name` | — |
| 7 | `Divider` | `DividerComponent` | `axis` | — | — | — |
| 8 | `Image` | `ImageComponent` | `url`, `description`, `fit`, `variant` | — | `Url`, `Description` | — |
| 9 | `Video` | `VideoComponent` | `url`, `posterUrl` | **`description`** | `Url`, `PosterUrl` | — |
| 10 | `AudioPlayer` | `AudioPlayerComponent` | `url`, `description` | — | `Url`, `Description` | — |
| 11 | `List` | `ListComponent` | `direction`, `align`, `listStyle` | **`justify`** | — | — |
| 12 | `Tabs` | `TabsComponent` | `tabs` | **`activeTab`** | `Tabs[i].Title` | `(Tabs[i].Child, $"tabs/{i}/child")` |
| 13 | `Modal` | `ModalComponent` | `trigger`, `content` | **`isOpen`** | — | `(Trigger, "trigger")`, `(Content, "content")` |
| 14 | `TextField` | `TextFieldComponent` | `value`, `placeholder`, `validationRegexp`, `variant` | **`action`**, **`description`** | `Value`, `Placeholder` | — |
| 15 | `DateTimeInput` | `DateTimeInputComponent` | `value`, `enableDate`, `enableTime`, `min`, `max` | **`variant`** | `Value`, `Min`, `Max` | — |
| 16 | `ChoicePicker` | `ChoicePickerComponent` | `value`, `options`, `displayStyle`, `filterable`, `variant` | **`choices`**, **`selectedId`**, **`multiSelect`** | `Value`, `Options[i].Label` | — |
| 17 | `CheckBox` | `CheckBoxComponent` | `value` | — | `Value` | — |
| 18 | `Slider` | `SliderComponent` | `value`, `min`, `max`, `steps` | — | `Value`, `Min`, `Max`, `Steps` | — |
| 19 | `Table` *(ext)* | `TableComponent` | `columns`, `rows` | — | **`Rows`** *(bug fix)* | — |

**Total removed stale keys**: **10** across 7 components (`Video`, `List`, `Tabs`, `Modal`, `TextField`, `DateTimeInput`, `ChoicePicker`).  
**Extension note**: `Table` (`Blazejewicz.A2Ui.Core.Components.Extensions.TableComponent`) is covered by Core subtype/codec/AOT/binding guards but is NOT part of `catalogs/basic/v1/catalog.json` (which remains 18 components at baseline).
