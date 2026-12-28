# Contract: Custom @catalogId Sample, Public Multi-Catalog Ergonomics & Authoring Guide

**Feature**: `005-conformance-30-and-custom-catalog-dx` | **Date**: 2026-12-28 | **Spec**: [spec.md](../spec.md)

## 1. Public Multi-Catalog API Ergonomics (`src/`)

All additions are strictly AOT-compatible, browser-portable, warning-free, free of `#if BROWSER` divergence in shared rendering, and free of `AgUi.Protocol` references in renderers.

### `src/A2Ui.Core/Components/GenericComponent.cs` & `src/A2Ui.Core/Bindings/DynamicValue.cs`

- `[NEW]` on `GenericComponent`:
  - `public bool TryGetDynamicValue(string name, A2UiProtocolVersion version, out DynamicValue? value)` — uses `A2UiJsonUtilities.V10Context` for `V10` and `V09Context` otherwise (zero reflection; prevents the `A2UiJsonSerializerContext.Default` v0.9-fallback footgun).
  - `public bool TryGetAction(string name, A2UiProtocolVersion version, out ComponentAction? action)`
  - `public bool TryGetString(string name, out string? value)`
  - `public bool TryGetDouble(string name, out double value)`
  - `public bool TryGetInt32(string name, out int value)`
  - `public bool TryGetBoolean(string name, out bool value)`
- `[NEW]` on `DynamicValue`:
  - `public string? BindingPath => this is PathValue p ? p.DataPath : null;`

### `src/A2Ui.Core/Rendering/CatalogRegistryBuilder.cs`, `A2UiAvaloniaOptions.cs`, `A2UiBlazorOptions.cs`

- `[NEW]` `CatalogRegistryBuilder<TEntry>.Register(string catalogId, TEntry entry, string? protocolVersion = null)` — creates the sub-catalog if absent and registers `entry` under `catalogId`.
- Repeated `RegisterCatalog(catalogId, ...)` calls on `CatalogRegistryBuilder<TEntry>`, `A2UiAvaloniaOptions`, and `A2UiBlazorOptions` MUST merge entries additively into the existing sub-catalog rather than silently overwriting it (throwing on protocol-version mismatch or duplicate component type in the same sub-catalog).

### `src/A2Ui.Avalonia/Catalog/IRenderContext.cs`, `RenderContext.cs`, `A2UiRenderer.cs`

- `[NEW]` default-implemented members on `IRenderContext`:
  - `A2UiProtocolVersion ProtocolVersion => A2UiProtocolVersion.V10;`
  - `IA2UiEvaluationContext? EvaluationContext => null;`
  - `void DispatchAction(A2UiComponent component, ComponentAction action)`
- Internal `RenderContext` MUST override all three members so external zero-`InternalsVisibleTo` catalog entries can:
  - read `context.ProtocolVersion` when calling `GenericComponent.TryGetDynamicValue` / `TryGetAction`,
  - evaluate `@checks` and `AccessibilityProjection` via `context.EvaluationContext`, and
  - dispatch actions preserving `component.CatalogId` on `UserActionEventArgs.CatalogId` (via `ActionDispatcher.Dispatch`).

### `src/A2Ui.Blazor/Catalog/A2UiBlazorCatalogBuilderExtensions.cs` `[NEW]`

- Extension methods on `CatalogRegistryBuilder<A2UiBlazorCatalogEntry>`:
  - `Register<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(this CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder, string componentType) where TComponent : IComponent, IA2UiComponent`
  - `RegisterOrReplace<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(this CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder, string componentType) where TComponent : IComponent, IA2UiComponent`
  - `Register(this CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder, string componentType, RenderFragment<A2UiComponentContext> render)`

### `src/A2Ui.Composer.Avalonia/Controls/A2UiComposerHost.cs` (Bug Fix)

- In `SyncSurfaces()`, newly created `A2UiSurface` controls MUST be added to `this._surfacePanel.Children` **before** `host.Surface = surface` is assigned, ensuring `A2UiSurface.HostServicesProperty` is inherited before `EnsureRenderer()` runs.
- Zero public API change in `A2Ui.Composer*`; preview Composer packages remain at `0.2.0-preview.1` outside `lock-step:a2ui`.

## 2. Dedicated Sample Project (`samples/A2Ui.CustomCatalog.Sample/`)

- Project: `samples/A2Ui.CustomCatalog.Sample/A2Ui.CustomCatalog.Sample.csproj` (`Microsoft.NET.Sdk.Razor`, `net10.0`, `<IsPackable>false</IsPackable>`, CPM, zero `InternalsVisibleTo` access from any `src/` assembly).
- Registered in `A2Ui.slnx` under `/samples/` (`22 → 23` projects). `A2Ui.Wasm.slnx` remains unchanged (`9` projects).
- Zero changes to `samples/A2Ui.Avalonia.Gallery`, `samples/A2Ui.Blazor.Gallery`, `samples/A2Ui.Blazor.Composer.Host`, or `samples/A2Ui.Avalonia.Composer.Host` (pure Basic Catalog `v1`).
- Files:
  - `Catalog/catalog.json` — valid `v1.0` schema for `https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json` (`MetricCard`, `RatingBar`).
  - `SampleCustomCatalog.cs` — constants, schema loader, typed models, AOT-safe `GenericComponent` parsing.
  - `Avalonia/MetricCardCatalogEntry.cs`, `RatingBarCatalogEntry.cs`, `SampleCustomCatalogAvaloniaExtensions.cs`.
  - `Blazor/MetricCard.razor(.cs)`, `RatingBar.razor(.cs)`, `SampleCustomCatalogBlazorExtensions.cs` (strict CSP: zero `MarkupString`, zero inline `style="..."`, zero inline scripts).
  - `wwwroot/css/sample-custom-catalog.css` — optional sample stylesheet at project root for `Microsoft.NET.Sdk.Razor` static web asset discovery.
  - `Composer/SampleCustomCatalogComposerData.cs` — merges schema, demos, and usages via `BasicCatalogComposerData.MergeCustomCatalog(...)`.

## 3. Automated Verification & Authoring Guide

- `tests/A2Ui.Avalonia.Tests/Contract/AvaloniaHeadlessTestDriver.cs` & `tests/A2Ui.Blazor.Tests/Contract/BlazorBunitTestDriver.cs`: accept optional `Action<A2UiAvaloniaOptions>? configureAvalonia = null` / `Action<A2UiBlazorOptions>? configureBlazor = null` constructor parameters. `IA2UiRendererTestDriver` and `PlaywrightRendererTestDriver` remain unchanged.
- `tests/A2Ui.Renderer.ContractTests/Suites/CustomCatalogContractSuite.cs` `[NEW]`: verifies mixed Basic + `MetricCard` + `RatingBar` rendering, dynamic binding updates, interactive `RatingBar` two-way write & action dispatch, accessibility attributes, and negative rejection (unregistered `@catalogId`, unknown component in registered custom catalog, protocol version mismatch — zero silent fallback to Basic Catalog).
- `tests/A2Ui.Composer.Tests/CustomCatalogComposerTests.cs` `[NEW]`: verifies `SampleCustomCatalogComposerData.MergeSampleCustomCatalog` keeps all 18 Basic Catalog usages intact, discloses the custom schema in `GET_CATALOG`, and renders a mixed Basic + custom `v1.0` surface in BOTH Blazor (`bUnit`) and Avalonia (`Headless`) `A2UiComposerHost` controls (plus bUnit CSP assertions: zero inline `style="..."` and zero `MarkupString`).
- `docs/custom-catalogs.md` `[NEW]` (linked from `README.md`): concise copy-paste end-to-end guide covering schema authoring, `GenericComponent` parsing, Avalonia registration, Blazor strict-CSP registration, Composer merging, cross-renderer contract testing, and optional manual external `a2ui` CLI validation.
