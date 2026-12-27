using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Composer.Tests;

public sealed class BasicCatalogComposerDataTests
{
    private static readonly string[] s_expectedBasicCatalogComponents =
    [
        "AudioPlayer",
        "Button",
        "Card",
        "CheckBox",
        "ChoicePicker",
        "Column",
        "DateTimeInput",
        "Divider",
        "Icon",
        "Image",
        "List",
        "Modal",
        "Row",
        "Slider",
        "Tabs",
        "Text",
        "TextField",
        "Video",
    ];

    private static readonly (string Id, string Name)[] s_expectedDemos =
    [
        ("interactive-button", "Interactive Button"),
        ("profile-form", "Profile Form"),
        ("validated-signup", "Validated Signup Form"),
        ("workspace-tabs-and-modal", "Tabs, List & Modal"),
        ("media-showcase", "Media & Icons Showcase"),
    ];

    [Fact]
    public void CreateDefaultComponentUsages_ContainsExact18BasicCatalogComponents_AndAllProcessCleanly()
    {
        IReadOnlyDictionary<string, ComposerComponentUsage> usages = BasicCatalogComposerData.CreateDefaultComponentUsages();

        Assert.Equal(s_expectedBasicCatalogComponents.Length, usages.Count);
        Assert.Equal(s_expectedBasicCatalogComponents, usages.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

        foreach ((string componentKey, ComposerComponentUsage usage) in usages)
        {
            Assert.NotEmpty(usage.Usage);
            Assert.Contains(
                usage.Usage,
                el => el.TryGetProperty("component", out JsonElement c)
                    && string.Equals(c.GetString(), componentKey, StringComparison.Ordinal)
            );

            AssertMediaUrlsCompliant(usage.Usage, $"usage:{componentKey}");
            if (usage.Data is { } seedData)
            {
                AssertMediaUrlsCompliant([seedData], $"usage-data:{componentKey}");
            }

            var manager = new SurfaceManager();
            string surfaceId = $"usage-{componentKey}";
            using JsonDocument createDoc = JsonDocument.Parse(
                $$$"""{"version":"1.0","createSurface":{"surfaceId":"{{{surfaceId}}}","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}"""
            );
            A2UiProcessResult createResult = manager.TryProcess(createDoc.RootElement);
            Assert.True(createResult.Succeeded, $"createSurface failed for {componentKey}: {FormatDiagnostics(createResult)}");

            if (usage.Data is { } data)
            {
                using JsonDocument dataDoc = JsonDocument.Parse(
                    $$$"""{"version":"1.0","updateDataModel":{"surfaceId":"{{{surfaceId}}}","path":"/","value":{{{data.GetRawText()}}}}}"""
                );
                A2UiProcessResult dataResult = manager.TryProcess(dataDoc.RootElement);
                Assert.True(dataResult.Succeeded, $"updateDataModel failed for {componentKey}: {FormatDiagnostics(dataResult)}");
            }

            string firstId = usage.Usage[0].GetProperty("id").GetString()!;
            List<JsonElement> wrappedComponents = [.. usage.Usage];
            using JsonDocument rootWrapper = JsonDocument.Parse(
                $$$"""{"id":"root","component":"Column","children":["{{{firstId}}}"]}"""
            );
            wrappedComponents.Insert(0, rootWrapper.RootElement);
            string componentsJson = JsonSerializer.Serialize(wrappedComponents);
            using JsonDocument compDoc = JsonDocument.Parse(
                $$$"""{"version":"1.0","updateComponents":{"surfaceId":"{{{surfaceId}}}","components":{{{componentsJson}}}}}"""
            );
            A2UiProcessResult compResult = manager.TryProcess(compDoc.RootElement);
            Assert.True(compResult.Succeeded, $"updateComponents failed for {componentKey}: {FormatDiagnostics(compResult)}");
        }
    }

    [Fact]
    public void CreateDefaultDemos_ContainsFiveCuratedDemos_AndAllProcessCleanly()
    {
        IReadOnlyList<ComposerDemo> demos = BasicCatalogComposerData.CreateDefaultDemos();

        Assert.Equal(s_expectedDemos.Length, demos.Count);
        for (int i = 0; i < s_expectedDemos.Length; i++)
        {
            Assert.Equal(s_expectedDemos[i].Id, demos[i].Id);
            Assert.Equal(s_expectedDemos[i].Name, demos[i].Name);
            Assert.False(string.IsNullOrWhiteSpace(demos[i].Description));
            Assert.NotEmpty(demos[i].A2Ui);

            JsonElement first = demos[i].A2Ui[0];
            Assert.Equal("1.0", first.GetProperty("version").GetString());
            Assert.Equal(
                A2UiProtocol.BasicCatalogIdV10,
                first.GetProperty("createSurface").GetProperty("catalogId").GetString()
            );

            AssertMediaUrlsCompliant(demos[i].A2Ui, $"demo:{demos[i].Id}");

            var manager = new SurfaceManager();
            foreach (JsonElement envelope in demos[i].A2Ui)
            {
                A2UiProcessResult result = manager.TryProcess(envelope);
                Assert.True(result.Succeeded, $"Demo '{demos[i].Id}' failed: {FormatDiagnostics(result)}");
            }
        }
    }

    [Fact]
    public void PopulateBasicCatalogDefaults_PopulatesSchemaDemosAndUsages_AndThrowsOnNullOptions()
    {
        Assert.Throws<ArgumentNullException>(() => BasicCatalogComposerData.PopulateBasicCatalogDefaults(null!));

        A2UiComposerOptions options;
        using (JsonDocument schemaDoc = JsonDocument.Parse("""{"catalogId":"urn:basic","components":{}}"""))
        {
            options = new A2UiComposerOptions();
            A2UiComposerOptions returned = options.PopulateBasicCatalogDefaults(schemaDoc.RootElement);
            Assert.Same(options, returned);
        }

        // Source JsonDocument is disposed; cloned schema must still be readable.
        Assert.Single(options.Catalogs);
        Assert.Equal("urn:basic", options.Catalogs[0].GetProperty("catalogId").GetString());
        Assert.Equal(5, options.Demos.Count);
        Assert.Equal(18, options.ComponentUsages.Count);

        // Mutating caller options must not leak into subsequent calls.
        options.Demos.Clear();
        options.ComponentUsages.Remove("Text");
        var other = new A2UiComposerOptions().PopulateBasicCatalogDefaults();
        Assert.Empty(other.Catalogs);
        Assert.Equal(5, other.Demos.Count);
        Assert.Equal(18, other.ComponentUsages.Count);
    }

    [Fact]
    public void MergeCustomCatalog_AddsAndOverridesWithoutMutatingDefaults_AndThrowsOnNullOptions()
    {
        Assert.Throws<ArgumentNullException>(() => BasicCatalogComposerData.MergeCustomCatalog(null!));

        A2UiComposerOptions options;
        using (JsonDocument basicSchemaDoc = JsonDocument.Parse("""{"catalogId":"urn:basic","components":{}}"""))
        {
            options = new A2UiComposerOptions().PopulateBasicCatalogDefaults(basicSchemaDoc.RootElement);
            // Re-adding the exact same schema must not duplicate it.
            options.MergeCustomCatalog(basicSchemaDoc.RootElement);
            Assert.Single(options.Catalogs);
        }

        // Calling MergeCustomCatalog with all optional arguments omitted is a no-op.
        options.MergeCustomCatalog();
        Assert.Single(options.Catalogs);
        Assert.Equal(5, options.Demos.Count);
        Assert.Equal(18, options.ComponentUsages.Count);

        using (JsonDocument customSchemaDoc = JsonDocument.Parse("""{"catalogId":"urn:custom","components":{"Badge":{}}}"""))
        using (JsonDocument customDemoEnv = JsonDocument.Parse(
            """{"version":"1.0","createSurface":{"surfaceId":"custom-s1","catalogId":"urn:custom"}}"""
        ))
        using (JsonDocument customUsageEnv = JsonDocument.Parse("""{"id":"b1","component":"Badge","label":"New"}"""))
        using (JsonDocument customUsageData = JsonDocument.Parse("""{"badge":"Beta"}"""))
        {
            var customDemoReplacement = new ComposerDemo("interactive-button", "Custom Interactive Button", "Overridden demo.", [customDemoEnv.RootElement]);
            var customDemoAddition = new ComposerDemo("Interactive-Button", "Case Variant Demo", "Ordinal check demo.", [customDemoEnv.RootElement]);
            var customUsages = new Dictionary<string, ComposerComponentUsage>(StringComparer.Ordinal)
            {
                ["Badge"] = new ComposerComponentUsage([customUsageEnv.RootElement], customUsageData.RootElement),
                ["Text"] = new ComposerComponentUsage([customUsageEnv.RootElement]),
            };

            options.MergeCustomCatalog(customSchemaDoc.RootElement, [customDemoReplacement, customDemoAddition], customUsages);
        }

        // All source JsonDocuments are disposed; cloned values must remain valid.
        Assert.Equal(2, options.Catalogs.Count);
        Assert.Equal("urn:custom", options.Catalogs[1].GetProperty("catalogId").GetString());
        Assert.Equal(6, options.Demos.Count);
        Assert.Equal("interactive-button", options.Demos[0].Id);
        Assert.Equal("Custom Interactive Button", options.Demos[0].Name);
        Assert.Equal("urn:custom", options.Demos[0].A2Ui[0].GetProperty("createSurface").GetProperty("catalogId").GetString());
        Assert.Equal("Interactive-Button", options.Demos[5].Id);
        Assert.Equal(19, options.ComponentUsages.Count);
        Assert.Equal("Badge", options.ComponentUsages["Badge"].Usage[0].GetProperty("component").GetString());
        Assert.Equal("Beta", options.ComponentUsages["Badge"].Data!.Value.GetProperty("badge").GetString());
        Assert.Equal("Badge", options.ComponentUsages["Text"].Usage[0].GetProperty("component").GetString());

        // Shared defaults must remain unmutated.
        IReadOnlyList<ComposerDemo> freshDemos = BasicCatalogComposerData.CreateDefaultDemos();
        IReadOnlyDictionary<string, ComposerComponentUsage> freshUsages = BasicCatalogComposerData.CreateDefaultComponentUsages();
        Assert.Equal(5, freshDemos.Count);
        Assert.Equal("Interactive Button", freshDemos.Single(d => d.Id == "interactive-button").Name);
        Assert.Equal(18, freshUsages.Count);
        Assert.False(freshUsages.ContainsKey("Badge"));
        Assert.Equal("Text", freshUsages["Text"].Usage[0].GetProperty("component").GetString());
    }

    private static void AssertMediaUrlsCompliant(IEnumerable<JsonElement> elements, string context)
    {
        foreach (JsonElement element in elements)
        {
            AssertMediaUrlsRecursive(element, context);
        }
    }

    private static void AssertMediaUrlsRecursive(JsonElement element, string context)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty prop in element.EnumerateObject())
                {
                    if (prop.Name is "url" or "posterUrl" && prop.Value.ValueKind == JsonValueKind.String)
                    {
                        string? url = prop.Value.GetString();
                        Assert.DoesNotContain("image/svg+xml", url ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                        Assert.True(
                            MediaUrlPolicy.Default.IsAllowed(url),
                            $"Disallowed media URL in {context} ({prop.Name}): '{url}'"
                        );
                    }
                    else
                    {
                        AssertMediaUrlsRecursive(prop.Value, context);
                    }
                }
                break;

            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    AssertMediaUrlsRecursive(item, context);
                }
                break;
        }
    }

    private static string FormatDiagnostics(A2UiProcessResult result) =>
        string.Join("; ", result.Diagnostics.Select(d => d.Message));
}
