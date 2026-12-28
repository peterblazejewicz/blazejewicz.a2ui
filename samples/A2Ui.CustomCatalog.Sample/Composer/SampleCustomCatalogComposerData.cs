using System.Text.Json;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.CustomCatalog.Sample.Composer;

/// <summary>
/// Provides Composer preview metadata (schema, curated demo, and component usages)
/// for the sample metrics custom catalog and merges it additively alongside Basic Catalog v1.
/// </summary>
public static class SampleCustomCatalogComposerData
{
    /// <summary>Creates the curated demo mixing Basic Catalog v1 with <c>MetricCard</c> and <c>RatingBar</c>.</summary>
    public static IReadOnlyList<ComposerDemo> CreateDemos()
    {
        string createJson = $$$"""
            {"version":"1.0","createSurface":{"surfaceId":"sample-metrics","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}
            """;
        const string DataJson = """
            {"version":"1.0","updateDataModel":{"surfaceId":"sample-metrics","path":"/","value":{"latency":"42","rating":3}}}
            """;
        string componentsJson = $$$$$$"""
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "sample-metrics",
                "components": [
                  {"id":"root","component":"Column","children":["card","rating"]},
                  {"id":"card","component":"MetricCard","@catalogId":"{{{{{{SampleCustomCatalog.CatalogId}}}}}}","title":"Latency","value":{"@path":"/latency"},"unit":"ms","trend":"down"},
                  {"id":"rating","component":"RatingBar","@catalogId":"{{{{{{SampleCustomCatalog.CatalogId}}}}}}","label":"Satisfaction","value":{"@path":"/rating"},"max":5,"action":{"event":{"name":"rate_demo","context":{"rating":{"@path":"/rating"}}}}}
                ]
              }
            }
            """;
        return
        [
            new ComposerDemo(
                "sample-custom-metrics",
                "Custom Metrics Catalog",
                "Mixed Basic Catalog v1 and custom @catalogId MetricCard + RatingBar demo.",
                [ParseElement(createJson), ParseElement(DataJson), ParseElement(componentsJson)]
            ),
        ];
    }

    /// <summary>Creates Composer component usage snippets for <c>MetricCard</c> and <c>RatingBar</c>.</summary>
    public static IReadOnlyDictionary<string, ComposerComponentUsage> CreateComponentUsages() =>
        new Dictionary<string, ComposerComponentUsage>(StringComparer.Ordinal)
        {
            [SampleCustomCatalog.MetricCardType] = new(
                [
                    ParseElement(
                        $$$"""{"id":"mc1","component":"MetricCard","@catalogId":"{{{SampleCustomCatalog.CatalogId}}}","title":"Requests","value":{"@path":"/requests"},"unit":"/s","trend":"up"}"""
                    ),
                ],
                ParseElement("""{"requests":"128"}""")
            ),
            [SampleCustomCatalog.RatingBarType] = new(
                [
                    ParseElement(
                        $$$"""{"id":"rb1","component":"RatingBar","@catalogId":"{{{SampleCustomCatalog.CatalogId}}}","label":"Score","value":{"@path":"/score"},"max":5}"""
                    ),
                ],
                ParseElement("""{"score":4}""")
            ),
        };

    /// <summary>
    /// Additively merges the sample custom catalog schema, demo, and component usages into
    /// <paramref name="options"/> without disturbing the 18 Basic Catalog v1 entries.
    /// </summary>
    public static A2UiComposerOptions MergeSampleCustomCatalog(this A2UiComposerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.MergeCustomCatalog(
            catalogSchema: SampleCustomCatalog.LoadCatalogSchema(),
            demos: CreateDemos(),
            componentUsages: CreateComponentUsages()
        );
    }

    private static JsonElement ParseElement(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
