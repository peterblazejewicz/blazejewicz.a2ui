# Phase 0 Research: Core Component Codec Consolidation and Schema Guards

**Feature**: `specs/006-core-component-codec-and-schema-guards`  
**Date**: 2026-12-28  
**Status**: Complete (all unknowns resolved; zero `NEEDS CLARIFICATION` markers)

## Design Decisions

### D1 — Collocated `ComponentCodec` Descriptors and Single `ComponentCodecRegistry`

- **Decision**: Introduce three `internal` types inside `src/A2Ui.Core/Components/`:
  - `ComponentCodec` (sealed class holding `ComponentType`, `ClrType`, `ConsumedProperties`, `Read`, and `Write`).
  - `ComponentCodecHelpers` (static helper class hosting shared `GetOptionalString`, `GetOptionalDouble`, `GetOptionalBoolean`, `ReadOptional<T>`, `WriteOptionalString`, `WriteOptionalBoolean`, and `WriteOptional<T>`, all calling `A2UiJsonUtilities.GetTypeInfo<T>(options)` with zero reflection).
  - `ComponentCodecRegistry` (static class exposing `FrozenDictionary<string, ComponentCodec> ByWireName` with `StringComparer.Ordinal` containing all 19 concrete non-generic components: 18 Basic Catalog `v1` + `TableComponent`).
  - Each concrete component record declares `internal static ComponentCodec Codec { get; }` in its own `.cs` file.
  - `A2UiComponentConverter.Read` parses the 11 common fields once, invokes `codec.Read(root, id, options)` (or falls back to constructing `GenericComponent` on a miss), filters unknown properties against `commonProps.Contains(prop.Name) || (codec?.ConsumedProperties.Contains(prop.Name) ?? false)` (eliminating the per-component `new HashSet<string>` allocation), validates `v1.0` extension keys via `ValidateV10PropertyName`, and applies the common fields (plus `ExtensionData` for non-generic components) once via `record with`.
  - `A2UiComponentConverter.Write` checks `if (value is GenericComponent gc)` first (safe even when a manually constructed `GenericComponent` carries a known wire name in `ComponentType`), otherwise looks up `ComponentCodecRegistry.ByWireName.TryGetValue(value.Component, out ComponentCodec? codec)` and calls `codec.Write(writer, value, options)`.
- **Rationale**: Eliminates the 3-way drift between `A2UiComponentConverter.cs` (`GetConsumedProperties`), `A2UiComponentConverter.Read.cs`, and `A2UiComponentConverter.Write.cs` while keeping `ComponentCodec` / `ComponentCodecRegistry` `internal` (accessible to `A2Ui.Core.Tests` via the existing `<InternalsVisibleTo Include="A2Ui.Core.Tests" />` in `src/A2Ui.Core/A2Ui.Core.csproj`). Zero runtime reflection keeps `<IsAotCompatible>true</IsAotCompatible>` and `<SupportedPlatform Include="browser" />` clean.
- **Alternatives considered**:
  - *Roslyn incremental source generator*: rejected (out of scope; adds a `netstandard2.0` project, build-time complexity, and IDE caching friction when 19 collocated descriptors solve the problem directly inside `src/A2Ui.Core/`).
  - *Public `ComponentCodec` plugin API for custom catalogs*: rejected under Constitution Principle V (YAGNI); custom `@catalogId` components already deserialize safely into `GenericComponent` with AOT-safe `TryGet*` helpers.

### D2 — Remove All 10 Unparsed Stale Consumed-Property Entries (Clarification Q3 / Option B)

- **Decision**: Remove all 10 unparsed stale entries from `GetConsumedProperties` so every `ComponentCodec.ConsumedProperties` matches the exact declared `[JsonPropertyName]` properties read by its `Read` delegate:
  - `Video`: `description`
  - `ChoicePicker`: `choices`, `selectedId`, `multiSelect`
  - `List`: `justify`
  - `Tabs`: `activeTab`
  - `Modal`: `isOpen`
  - `TextField`: `action`, `description`
  - `DateTimeInput`: `variant`
- **Rationale**: None of these 10 keys exist in `catalogs/basic/v1/catalog.json`, on the C# component records, or in `A2UiComponentConverter.Read.cs`. Leaving them in `ConsumedProperties` silently swallows unparsed fields in `v0.9`/`v0.9.1` and masks invalid properties from `V10VersionAdapter` in `v1.0`.
- **Alternatives considered**:
  - *Remove only the 4 originally cited keys (`Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`) and defer the other 6*: rejected by Clarification Q3 (Option B) because leaving stale keys behind would immediately violate the new Tier 0 `ConsumedProperties` parity invariant.

### D3 — Polymorphic Dynamic-Value and Additional-Child-Reference Hooks on `A2UiComponent`

- **Decision**:
  - On `A2UiComponent`, add:
    - `internal IEnumerable<DynamicValue> EnumerateDynamicValues()` yielding common `Text`, `Label`, each `Checks[i].Condition`, and non-null `Accessibility.Label`/`Description`/`Hidden`, followed by `foreach (var v in this.EnumerateComponentDynamicValues()) yield return v;`.
    - `private protected virtual IEnumerable<DynamicValue> EnumerateComponentDynamicValues() => [];` overridden by every concrete component holding dynamic values: `TextComponent`, `ButtonComponent` (wrapping `Action.FunctionCall` in `new DynamicValue.FunctionValue(fc)` plus `Action.Event.UserMessage` and `Action.Event.Context.Values`), `TextFieldComponent`, `ImageComponent`, `VideoComponent`, `AudioPlayerComponent`, `IconComponent`, `SliderComponent`, `ChoicePickerComponent`, `TabsComponent`, `CheckBoxComponent`, `DateTimeInputComponent`, and `TableComponent` (`Rows` — closing the live drift bug).
    - Simplify `RpcHandler.ValidateComponentBindings(IEnumerable<A2UiComponent>)` to iterate `c.EnumerateDynamicValues()`, then inspect `GenericComponent.Properties.Values` and `c.ExtensionData.Values` (removing the 13-branch `switch (c)`).
  - Add `internal readonly record struct AdditionalChildReference(string ChildId, string RelativePointerSegment)` and `internal virtual IEnumerable<AdditionalChildReference> EnumerateAdditionalChildIds() => [];` on `A2UiComponent`, overridden by `ModalComponent` (`(Trigger, "trigger")`, `(Content, "content")`) and `TabsComponent` (`(tabs[i].Child, $"tabs/{i}/child")`).
  - Update both `Surface.GetRootComponents()` and `CompositionValidator.ExtractChildEdges(A2UiComponent, int)` to consume `EnumerateAdditionalChildIds()`, preserving exact JSON Pointer paths (`/components/{parentIndex}/{additional.RelativePointerSegment}`).
- **Rationale**: Eliminates three parallel type switches (`RpcHandler.ValidateComponentBindings`, `Surface.GetRootComponents`, and `CompositionValidator.ExtractChildEdges`). Note that inspecting `Accessibility.Label`/`Description`/`Hidden` in `EnumerateDynamicValues()` closes any blind spot for agent-only calls inside accessibility expressions as well.
- **Alternatives considered**:
  - *Keep `switch (c)` in `RpcHandler.cs` and only add `case TableComponent:`*: rejected because parallel switches silently miss future component additions (the exact root cause of the `TableComponent.Rows` bug).
  - *Expose these hooks as `public` virtual members*: rejected under Constitution Principle V (no external callers exist outside `A2Ui.Core` and `A2Ui.Core.Tests`).

### D4 — Keep `[JsonSerializable]` Per-Subtype Metadata and Localized `V10VersionAdapter` Checks (Clarifications Q1–Q2)

- **Decision**:
  - Retain all 19 concrete component `[JsonSerializable(typeof(...))]` attributes on `A2UiJsonSerializerContext`.
  - Retain targeted `v1.0` wire checks in `V10VersionAdapter.ValidateComponentsV10` for the 6 components with custom `v1.0` rules (`List`, `Text`, `Tabs`, `Slider`, `Icon`, `TextField`).
- **Rationale**: Confirmed by Clarification Q1 (removing per-subtype `[JsonSerializable]` entries would be a breaking removal of public generated `JsonTypeInfo<T>` properties) and Clarification Q2 (keeping targeted `v1.0` checks localized in `V10VersionAdapter` avoids speculative cross-version validation abstractions, especially since `TextField` checks also inspect raw JSON and `GenericComponent`).
- **Alternatives considered**:
  - *Remove per-subtype `[JsonSerializable]` attributes*: rejected by Clarification Q1.
  - *Add a virtual `ValidateV10(...)` hook onto `ComponentCodec` / `A2UiComponent`*: rejected by Clarification Q2.

### D5 — Single Shared `BasicCatalogSchemaLoader` in `tests/A2Ui.TestHelpers/`

- **Decision**:
  - Add `BasicCatalogSchemaLoader` in `tests/A2Ui.TestHelpers/BasicCatalogSchemaLoader.cs` that walks upward from `AppContext.BaseDirectory` to locate `A2Ui.slnx`, parses read-only `catalogs/basic/v1/catalog.json` `"components"`, and caches the sorted `IReadOnlyList<string> ComponentNames` and `IReadOnlySet<string> ComponentNameSet` (`StringComparer.Ordinal`).
  - Add `<ProjectReference Include="../A2Ui.TestHelpers/A2Ui.TestHelpers.csproj" />` to `tests/A2Ui.Composer.Tests/A2Ui.Composer.Tests.csproj` and `tests/A2Ui.Wasm.E2E.Tests/A2Ui.Wasm.E2E.Tests.csproj`.
  - Add `tests/A2Ui.TestHelpers/A2Ui.TestHelpers.csproj` to `A2Ui.Wasm.slnx` (9 → 10 projects in `A2Ui.Wasm.slnx`; `A2Ui.slnx` remains 23 projects).
  - Replace hardcoded `18`-component counts and component-name arrays across all 5 test files (`CatalogRegistryTests`, `BasicCatalogComposerDataTests` including `19 → expected.Count + 1`, `AvaloniaWasmComposerHostE2eTests`, `BlazorWasmComposerHostE2eTests`, `GitHubPagesStaticSiteE2eTests`).
- **Rationale**: `tests/A2Ui.TestHelpers/` is already a non-test shared library (`IsTestProject=false`, zero dependencies beyond `Microsoft.Extensions.Logging.Abstractions`) referenced by 6 of the 8 existing test projects plus `A2Ui.Renderer.ContractTests` (7 of the 9 other projects under `tests/`); adding the remaining 2 avoids duplicating JSON schema loading helpers across test assemblies.
- **Alternatives considered**:
  - *Duplicate a small `LoadBasicCatalogComponents()` helper in each of the 5 test projects*: rejected (5× duplication and drift risk).
  - *Embed `catalogs/basic/v1/catalog.json` into `src/A2Ui.Core`*: rejected (unnecessary shipped binary bloat when only tests need schema-derived counts).

### D6 — Boundary-Scoped Tier 0 Completeness Guards

- **Decision**: Add deterministic browser-free Tier 0 completeness guards respecting project dependency boundaries:
  - `tests/A2Ui.Core.Tests/ComponentCodecAndSchemaGuardTests.cs`:
    1. Every concrete non-generic `A2UiComponent` subtype in `Blazejewicz.A2Ui.Core` is registered in `ComponentCodecRegistry.ByWireName`.
    2. Every component declared in `BasicCatalogSchemaLoader.ComponentNames` is registered in `ComponentCodecRegistry.ByWireName`.
    3. Every registered codec's `ConsumedProperties` equals the exact set of declared `[JsonPropertyName]` properties on `codec.ClrType` (excluding `[JsonIgnore]`).
    4. Every concrete non-generic `A2UiComponent` subtype has non-null `JsonTypeInfo` via `A2UiJsonSerializerContext.Default.GetTypeInfo(type)`.
    5. Every `DynamicValue` property (plus nested `ChoiceOption.Label`, `TabDefinition.Title`, `ComponentAction.FunctionCall`/event fields, and common `Text`/`Label`/`Checks`/`Accessibility`) across all 19 concrete non-generic subtypes is validated by `RpcHandler.ValidateComponentBindings` against an `AllowedCallers.AgentOnly` sentinel.
    6. Explicit regression test for `TableComponent.Rows` containing an `AgentOnly` function call throwing `A2UiMessageValidationException`.
    7. Explicit tests for all 10 removed stale consumed-property entries confirming they are preserved in `ExtensionData` on `v0.9`/`v0.9.1` deserialization (and validated as extension properties in `v1.0`).
    8. Explicit tests confirming `Surface.GetRootComponents()` and `CompositionValidator.Validate(...)` preserve exact root discovery and JSON Pointer error paths for `Modal` (`trigger`, `content`) and `Tabs` (`tabs/{i}/child`).
  - `tests/A2Ui.Avalonia.Tests/Catalog/CatalogRegistryTests.cs`: assert `CatalogRegistry.CreateDefault().RegisteredTypes` matches `BasicCatalogSchemaLoader.ComponentNames` 1:1.
  - `tests/A2Ui.Blazor.Tests/BlazorCatalogCompletenessTests.cs`: assert `A2UiBlazorCatalog.CreateDefault().RegisteredTypes` matches `BasicCatalogSchemaLoader.ComponentNames` 1:1.
  - `tests/A2Ui.Composer.Tests/BasicCatalogComposerDataTests.cs`: assert `BasicCatalogComposerData.CreateDefaultComponentUsages().Keys` matches `BasicCatalogSchemaLoader.ComponentNames` 1:1.
- **Rationale**: Keeps `A2Ui.Core.Tests` free of renderer/Composer references while guaranteeing immediate Tier 0 failure whenever any layer misses a component.
- **Alternatives considered**:
  - *Single cross-layer test project referencing Core + Avalonia + Blazor + Composer*: rejected (violates project dependency boundaries and slows Core feedback).

### D7 — Version Hold and Zero Upstream Edits

- **Decision**: Leave `Directory.Build.props` at `<VersionPrefix>0.6.0</VersionPrefix>` / `<VersionSuffix>dev</VersionSuffix>`, preview Composer packages at `0.2.0-preview.1` (outside `lock-step:a2ui`), and all read-only files under `specification/`, `catalogs/basic/v1/`, and `conformance/` untouched.
- **Rationale**: The `0.7.0` release bump is held until Milestone 8 completes.

## Assumptions and Verification Checks

- **Protocol compatibility assumption (removing 10 stale entries)**: No existing protocol fixture or conformance suite expects `Video.description`, `ChoicePicker.choices`/`selectedId`/`multiSelect`, `List.justify`, `Tabs.activeTab`, `Modal.isOpen`, `TextField.action`, `TextField.description`, or `DateTimeInput.variant` to be silently discarded. *Verification*: `dotnet test tests/A2Ui.Core.Tests/A2Ui.Core.Tests.csproj --configuration Release --no-build -- --filter-not-trait Category=E2E --ignore-exit-code 8` (includes all 30/30 upstream core conformance suites).
- **AOT and trimming assumption (zero-reflection descriptors and hooks)**: `ComponentCodec`, `ComponentCodecRegistry`, `ComponentCodecHelpers`, and `A2UiComponent` hooks use zero reflection (all JSON metadata via `A2UiJsonUtilities.GetTypeInfo<T>(options)`), and `A2UiJsonSerializerContext.Default.GetTypeInfo(type)` is used only inside test-only `ComponentCodecAndSchemaGuardTests`. *Verification*: `dotnet build A2Ui.slnx --configuration Release --tl:off` and trimmed WASM publishes in `tools/verify.ps1 -E2E -Wasm`.
- **Accessibility binding-validation assumption**: Yielding `Accessibility.Label`, `Accessibility.Description`, and `Accessibility.Hidden` in `A2UiComponent.EnumerateDynamicValues()` does not trigger false rejections on any valid existing test or conformance payload. *Verification*: full Core test suite + 30/30 conformance suites + `tools/verify.ps1 -E2E -Wasm`.
- **Schema-driven WASM E2E assumption**: `BasicCatalogSchemaLoader` locates `catalogs/basic/v1/catalog.json` cleanly from `A2Ui.Wasm.E2E.Tests` runtime `AppContext.BaseDirectory` across both Windows and Linux. *Verification*: `tools/verify.ps1 -E2E -Wasm` (including `AvaloniaWasmComposerHostE2eTests`, `BlazorWasmComposerHostE2eTests`, and `GitHubPagesStaticSiteE2eTests`).
