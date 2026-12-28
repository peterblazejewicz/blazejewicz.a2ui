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

    /// <summary>Query string parameter name enabling this opt-in sample catalog.</summary>
    public const string CatalogQueryParam = "catalog";

    /// <summary>Query string parameter value selecting this sample catalog.</summary>
    public const string CatalogQueryValue = "sample";

    private const string SchemaResourceName = "Blazejewicz.A2Ui.CustomCatalog.Sample.Catalog.catalog.json";

    /// <summary>
    /// Returns <see langword="true"/> when the first <c>catalog</c> query parameter matches
    /// <c>sample</c> (case-insensitive after trimming whitespace and decoding <c>+</c> as space).
    /// Matches browser <c>URLSearchParams.get("catalog")</c> semantics.
    /// </summary>
    public static bool IsSampleCatalogRequested(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed))
        {
            return false;
        }

        ReadOnlySpan<char> query = parsed.Query.AsSpan();
        if (query.StartsWith('?'))
        {
            query = query[1..];
        }

        foreach (Range partRange in query.Split('&'))
        {
            ReadOnlySpan<char> part = query[partRange];
            int eq = part.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            if (!TryDecodeQueryComponent(part[..eq], out string key)
                || !string.Equals(key, CatalogQueryParam, StringComparison.Ordinal))
            {
                continue;
            }

            return TryDecodeQueryComponent(part[(eq + 1)..], out string value)
                && string.Equals(value.Trim(), CatalogQueryValue, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static bool TryDecodeQueryComponent(ReadOnlySpan<char> component, out string decoded)
    {
        string normalized = component.Contains('+')
            ? component.ToString().Replace('+', ' ')
            : component.ToString();
        try
        {
            decoded = Uri.UnescapeDataString(normalized);
            return true;
        }
        catch (UriFormatException)
        {
            decoded = string.Empty;
            return false;
        }
    }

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
