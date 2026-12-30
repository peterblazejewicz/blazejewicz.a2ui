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

Complete `MetricCardCatalogEntry.cs` from `samples/A2Ui.CustomCatalog.Sample.Avalonia/Avalonia/`:

```csharp
using Avalonia;
using Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Avalonia;

/// <summary>Avalonia catalog entry rendering the custom <c>MetricCard</c> component via public APIs only.</summary>
public sealed class MetricCardCatalogEntry : ICatalogEntry
{
    /// <inheritdoc />
    public string ComponentType => SampleCustomCatalog.MetricCardType;

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var border = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Classes = { "sample-metric-card" },
        };
        this.Populate(border, component, context);
        return border;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        if (existing is not Border border)
        {
            return false;
        }

        this.Populate(border, component, context);
        return true;
    }

    private void Populate(Border border, A2UiComponent component, IRenderContext context)
    {
        if (component is not GenericComponent gc)
        {
            return;
        }

        MetricCardModel model = SampleCustomCatalog.ParseMetricCard(gc, context.ProtocolVersion);
        string title = context.Resolve(model.Title) ?? string.Empty;
        string value = context.Resolve(model.Value) ?? string.Empty;
        string? unit = model.Unit is not null ? context.Resolve(model.Unit) : null;
        string displayValue = string.IsNullOrEmpty(unit) ? value : $"{value} {unit}";

        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock { Text = title, Classes = { "sample-metric-title" } });
        panel.Children.Add(new TextBlock { Text = displayValue, Classes = { "sample-metric-value" } });
        panel.Children.Add(new TextBlock { Text = model.Trend, Classes = { "sample-metric-trend", model.Trend } });

        if (!string.IsNullOrEmpty(model.ChildId) && context.RenderChild(model.ChildId) is { } child)
        {
            if (child.Parent is Panel previousParent)
            {
                previousParent.Children.Remove(child);
            }

            panel.Children.Add(child);
        }

        border.Child = panel;
    }
}
```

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

Complete `MetricCard.razor` and `MetricCard.razor.cs` from `samples/A2Ui.CustomCatalog.Sample.Blazor/Blazor/`:

```razor
@implements Blazejewicz.A2Ui.Blazor.IA2UiComponent
@using Blazejewicz.A2Ui.Blazor.Components
@using Blazejewicz.A2Ui.Core.Components

@if (this.Model is { } model)
{
    <article class="sample-metric-card" data-trend="@model.Trend">
        <h3 class="sample-metric-title">@(this.Context.Resolve(model.Title) ?? string.Empty)</h3>
        <div class="sample-metric-value-row">
            <span class="sample-metric-value">@(this.Context.Resolve(model.Value) ?? string.Empty)</span>
            @if (model.Unit is not null && this.Context.Resolve(model.Unit) is { Length: > 0 } unit)
            {
                <span class="sample-metric-unit">@unit</span>
            }
        </div>
        <span class="sample-metric-trend sample-metric-trend--@model.Trend">@model.Trend</span>
        @if (!string.IsNullOrEmpty(model.ChildId) && this.Context.TryGetComponent(model.ChildId, out A2UiComponent? child) && child is not null)
        {
            var childCtx = this.Context.WithChild(child);
            <div class="sample-metric-child">
                <A2UiNode @key="childCtx.ScopedComponentId" Context="childCtx" />
            </div>
        }
    </article>
}
```

```csharp
using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Core.Components;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;

/// <summary>Strict-CSP Blazor component rendering the custom <c>MetricCard</c> catalog item.</summary>
public sealed partial class MetricCard : ComponentBase, IA2UiComponent
{
    /// <summary>Gets or sets the per-node A2UI rendering context.</summary>
    [Parameter]
    [EditorRequired]
    public A2UiComponentContext Context { get; set; } = default!;

    private MetricCardModel? Model =>
        this.Context.Component is GenericComponent gc
            ? SampleCustomCatalog.ParseMetricCard(gc, this.Context.Surface.Version)
            : null;
}
```

### Example `@catalogId` Payload

Mix Basic Catalog `v1` and custom components on the same surface by tagging each custom component with `@catalogId`:

```json
[
  {"version":"1.0","createSurface":{"surfaceId":"sample-metrics","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},
  {"version":"1.0","updateDataModel":{"surfaceId":"sample-metrics","path":"/","value":{"latency":"42","rating":3}}},
  {
    "version": "1.0",
    "updateComponents": {
      "surfaceId": "sample-metrics",
      "components": [
        {"id":"root","component":"Column","children":["card","rating"]},
        {"id":"card","component":"MetricCard","@catalogId":"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json","title":"Latency","value":{"@path":"/latency"},"unit":"ms","trend":"down"},
        {"id":"rating","component":"RatingBar","@catalogId":"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json","label":"Satisfaction","value":{"@path":"/rating"},"max":5,"action":{"event":{"name":"rate_demo","context":{"rating":{"@path":"/rating"}}}}}
      ]
    }
  }
]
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
