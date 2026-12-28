using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample;

/// <summary>
/// Shared constants, schema loader, typed models, and AOT-safe parsing helpers for the
/// 2-component sample custom catalog (<c>MetricCard</c> and <c>RatingBar</c>).
/// </summary>
public static class SampleCustomCatalog
{
    /// <summary>Canonical catalog identifier URI for the sample metrics catalog.</summary>
    public const string CatalogId = "https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json";

    /// <summary>Component type name for <c>MetricCard</c>.</summary>
    public const string MetricCardType = "MetricCard";

    /// <summary>Component type name for <c>RatingBar</c>.</summary>
    public const string RatingBarType = "RatingBar";

    private const string SchemaResourceName = "Blazejewicz.A2Ui.CustomCatalog.Sample.Catalog.catalog.json";

    /// <summary>Loads the embedded <c>catalog.json</c> schema as a cloned <see cref="JsonElement"/>.</summary>
    public static JsonElement LoadCatalogSchema()
    {
        using Stream stream = typeof(SampleCustomCatalog).Assembly.GetManifestResourceStream(SchemaResourceName)
            ?? throw new InvalidOperationException($"Embedded catalog schema resource '{SchemaResourceName}' not found.");
        using JsonDocument doc = JsonDocument.Parse(stream);
        return doc.RootElement.Clone();
    }

    /// <summary>Parses a <c>MetricCard</c> <see cref="GenericComponent"/> using AOT-safe typed property getters.</summary>
    public static MetricCardModel ParseMetricCard(GenericComponent component, A2UiProtocolVersion version)
    {
        ArgumentNullException.ThrowIfNull(component);
        component.TryGetDynamicValue("title", version, out DynamicValue? title);
        component.TryGetDynamicValue("value", version, out DynamicValue? value);
        component.TryGetDynamicValue("unit", version, out DynamicValue? unit);
        component.TryGetString("trend", out string? trend);
        component.TryGetString("child", out string? childId);
        return new MetricCardModel(title, value, unit, trend ?? "neutral", childId ?? component.Child);
    }

    /// <summary>Parses a <c>RatingBar</c> <see cref="GenericComponent"/> using AOT-safe typed property getters.</summary>
    public static RatingBarModel ParseRatingBar(GenericComponent component, A2UiProtocolVersion version)
    {
        ArgumentNullException.ThrowIfNull(component);
        component.TryGetDynamicValue("label", version, out DynamicValue? label);
        component.TryGetDynamicValue("value", version, out DynamicValue? value);
        int max = component.TryGetInt32("max", out int parsedMax) ? Math.Clamp(parsedMax, 1, 10) : 5;
        component.TryGetAction("action", version, out ComponentAction? action);
        return new RatingBarModel(label, value, max, action);
    }
}

/// <summary>Parsed model for the <c>MetricCard</c> custom component.</summary>
public sealed record MetricCardModel(
    DynamicValue? Title,
    DynamicValue? Value,
    DynamicValue? Unit,
    string Trend,
    string? ChildId
);

/// <summary>Parsed model for the <c>RatingBar</c> custom component.</summary>
public sealed record RatingBarModel(
    DynamicValue? Label,
    DynamicValue? Value,
    int Max,
    ComponentAction? Action
);
