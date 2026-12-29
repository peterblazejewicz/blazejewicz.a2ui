# Authoring Custom `@catalogId` Catalogs

`Blazejewicz.A2Ui` supports extending the 18 Basic Catalog `v1` components with domain-specific custom components on mixed `v1.0` surfaces using strictly public, AOT-compatible APIs (zero `InternalsVisibleTo` shortcuts, zero reflection, zero inline styles or `MarkupString` on Blazor).

See the complete runnable 2-component dogfood sample split by renderer boundary:
- Core schema, models, and Composer metadata: [samples/A2Ui.CustomCatalog.Sample/](../samples/A2Ui.CustomCatalog.Sample/)
- Avalonia adapter: [samples/A2Ui.CustomCatalog.Sample.Avalonia/](../samples/A2Ui.CustomCatalog.Sample.Avalonia/)
- Blazor adapter: [samples/A2Ui.CustomCatalog.Sample.Blazor/](../samples/A2Ui.CustomCatalog.Sample.Blazor/)

## 1. Author `catalog.json`

Define a unique catalog URI (`$id`) and component schemas under `components`:

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "$id": "https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json",
  "protocolVersion": "1.0",
  "components": {
    "MetricCard": {
      "type": "object",
      "properties": {
        "component": { "const": "MetricCard" },
        "title": { "type": ["string", "object"] },
        "value": { "type": ["string", "number", "object"] },
        "unit": { "type": ["string", "object"] },
        "trend": { "type": "string", "enum": ["up", "down", "neutral"] },
        "child": { "type": "string" }
      },
      "required": ["component", "title", "value"]
    },
    "RatingBar": {
      "type": "object",
      "properties": {
        "component": { "const": "RatingBar" },
        "label": { "type": ["string", "object"] },
        "value": { "type": ["number", "object"] },
        "max": { "type": "integer", "minimum": 1, "maximum": 10, "default": 5 },
        "action": { "type": "object" }
      },
      "required": ["component", "label", "value"]
    }
  }
}
```

Embed `catalog.json` as an `<EmbeddedResource>` in your class library so schema loading works independent of working directory.

## 2. Parse `GenericComponent` Without Reflection

Custom components arrive as `GenericComponent`. Use the version-aware AOT-safe helpers (`TryGetDynamicValue`, `TryGetAction`, `TryGetString`, `TryGetDouble`, `TryGetInt32`, `TryGetBoolean`) and `DynamicValue.BindingPath`:

```csharp
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;

public static MetricCardModel ParseMetricCard(GenericComponent component, A2UiProtocolVersion version)
{
    component.TryGetDynamicValue("title", version, out DynamicValue? title);
    component.TryGetDynamicValue("value", version, out DynamicValue? value);
    component.TryGetDynamicValue("unit", version, out DynamicValue? unit);
    component.TryGetString("trend", out string? trend);
    component.TryGetString("child", out string? childId);
    return new MetricCardModel(title, value, unit, trend ?? "neutral", childId ?? component.Child);
}
```

Always pass the active surface's `A2UiProtocolVersion` (never hardcode `v0.9` deserialization) so `@path`/`@call` (`v1.0`) and `path`/`call` (`v0.9`) resolve cleanly.

## 3. Register on Avalonia

Implement `ICatalogEntry` (from `Blazejewicz.A2Ui.Avalonia.Catalog`) and use `context.ProtocolVersion`, `context.EvaluationContext`, and `context.DispatchAction(component, action)` (which preserves `component.CatalogId` on emitted `UserActionEventArgs`). Register via `options.RegisterCatalog(...)`:

```csharp
using Blazejewicz.A2Ui.Avalonia;
using Blazejewicz.A2Ui.Core;

public static A2UiAvaloniaOptions AddSampleCustomCatalog(this A2UiAvaloniaOptions options) =>
    options.RegisterCatalog(
        SampleCustomCatalog.CatalogId,
        static sub => sub
            .Register(new MetricCardCatalogEntry())
            .Register(new RatingBarCatalogEntry()),
        A2UiProtocol.Version10
    );
```

Repeated `RegisterCatalog` calls for the same `catalogId` merge entries additively (throwing on protocol-version mismatch or duplicate component type within that sub-catalog). When reusing a cached child from `context.RenderChild(id)` inside `Update(...)`, detach it from any previous `Panel` parent before re-adding it to a rebuilt container.

## 4. Register on Blazor (Strict CSP)

Keep Razor components strictly CSP-safe:
- Zero `MarkupString`
- Zero inline `style="..."` attributes
- Zero inline `<script>` tags
- Style numeric/stateful visuals (such as active rating stars) with semantic HTML (`<button aria-pressed="...">`) and external CSS classes (`_content/A2Ui.CustomCatalog.Sample.Blazor/css/sample-custom-catalog.css`).

Register using `A2UiBlazorCatalogBuilderExtensions` (`Register<TComponent>`, `RegisterOrReplace<TComponent>`, `Register(string, RenderFragment<A2UiComponentContext>)`):

```csharp
using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Core;

public static A2UiBlazorOptions AddSampleCustomCatalog(this A2UiBlazorOptions options) =>
    options.RegisterCatalog(
        SampleCustomCatalog.CatalogId,
        static sub => sub
            .Register<MetricCard>(SampleCustomCatalog.MetricCardType)
            .Register<RatingBar>(SampleCustomCatalog.RatingBarType),
        A2UiProtocol.Version10
    );
```

## 5. Merge into Composer Previews

Use `BasicCatalogComposerData.MergeCustomCatalog(...)` to append your schema, demos, and component usages additively without altering the 18 Basic Catalog `v1` usages:

```csharp
using Blazejewicz.A2Ui.Composer;

options
    .PopulateBasicCatalogDefaults()
    .MergeCustomCatalog(
        catalogSchema: SampleCustomCatalog.LoadCatalogSchema(),
        demos: SampleCustomCatalogComposerData.CreateDemos(),
        componentUsages: SampleCustomCatalogComposerData.CreateComponentUsages()
    );
```

## 6. Testing Custom Catalogs

Test your custom catalog components directly in your own test project using standard renderer test harnesses and the same public registration extensions your app calls:

- **Blazor (bUnit):** Register `services.AddA2UiBlazor(o => o.AddSampleCustomCatalog())` in a `BunitContext`, process `createSurface` and `updateComponents` JSON payloads on `SurfaceManager`, and render `<A2UiSurface SurfaceId="..." />`.
- **Avalonia (`Avalonia.Headless.XUnit`):** Build a `ServiceCollection().AddA2UiAvalonia(o => o.AddSampleCustomCatalog()).BuildServiceProvider()`, attach `HostServices` to `A2UiSurface`, and assert the rendered visual tree.

Always cover negative cases confirming there is zero silent fallback to Basic Catalog:
1. Unregistered `@catalogId` on a `v1.0` surface.
2. Unknown component type declared under your registered custom `@catalogId`.
3. Protocol version mismatch (for example, registering a custom catalog as `"v0.9"` via `A2UiProtocol.Version09` and rendering it on a `"1.0"` surface).

> **Contributors working inside this repository** can also wire cross-renderer contract tests into `tests/A2Ui.Renderer.ContractTests/` using `AvaloniaHeadlessTestDriver(static o => o.AddSampleCustomCatalog())` and `BlazorBunitTestDriver(static o => o.AddSampleCustomCatalog())`.

## Optional Manual CLI Validation

Repository verification scripts (`tools/verify.ps1`, `tools/verify.sh`) never require external CLI tools. If you have the upstream `a2ui` CLI installed locally, you can optionally run it manually against your `catalog.json` and sample envelopes to double-check JSON Schema conformance before publishing.
