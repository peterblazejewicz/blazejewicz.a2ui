using System.Text.Json;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.Blazor.Composer.Host;

internal sealed class ComposerHostConfig
{
    [JsonPropertyName("allowedOrigins")]
    public string[] AllowedOrigins { get; set; } = [];
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ComposerHostConfig))]
internal sealed partial class HostConfigJsonContext : JsonSerializerContext;

internal static class ComposerHostCatalogData
{
    private const string BasicCatalogId = A2UiProtocol.BasicCatalogIdV10;

    public static async Task<string[]> LoadAllowedOriginsAsync(HttpClient httpClient)
    {
        try
        {
            using Stream stream = await httpClient.GetStreamAsync("composer-config.json").ConfigureAwait(false);
            ComposerHostConfig? config = await JsonSerializer
                .DeserializeAsync(stream, HostConfigJsonContext.Default.ComposerHostConfig)
                .ConfigureAwait(false);
            if (config?.AllowedOrigins is { Length: > 0 } origins)
            {
                return origins;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            // Fall back to the official Composer origin when config is absent.
        }

        return ["https://a2ui-project.github.io"];
    }

    public static async Task<JsonElement?> LoadCatalogSchemaAsync(HttpClient httpClient)
    {
        try
        {
            string json = await httpClient.GetStringAsync("catalog/v1_0.json").ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            return null;
        }
    }

    public static void PopulateDefaults(A2UiComposerOptions options, IReadOnlyList<string> allowedOrigins, JsonElement? catalog)
    {
        foreach (string origin in allowedOrigins)
        {
            options.AllowedOrigins.Add(origin);
        }

        if (catalog is { } schema)
        {
            options.Catalogs.Add(schema);
        }

        options.Demos.Add(BuildInteractiveButtonDemo());
        options.Demos.Add(BuildProfileFormDemo());

        options.ComponentUsages["Text"] = new ComposerComponentUsage(
            [ParseElement("""{"id":"t1","component":"Text","text":"Hello from A2UI!"}""")]
        );
        options.ComponentUsages["Button"] = new ComposerComponentUsage(
            [
                ParseElement("""{"id":"b1","component":"Button","child":"bl1","action":{"event":{"name":"demo_click"}}}"""),
                ParseElement("""{"id":"bl1","component":"Text","text":"Click me"}"""),
            ]
        );
    }

    private static ComposerDemo BuildInteractiveButtonDemo()
    {
        string createJson = $$"""{"version":"1.0","createSurface":{"surfaceId":"interactive-btn","catalogId":"{{BasicCatalogId}}"} }""";
        const string ComponentsJson = """
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "interactive-btn",
                "components": [
                  {"id":"root","component":"Card","child":"col"},
                  {"id":"col","component":"Column","children":["title","actionBtn"]},
                  {"id":"title","component":"Text","text":"Interactive Button Demo"},
                  {"id":"actionBtn","component":"Button","child":"btnLabel","action":{"event":{"name":"button_clicked"}}},
                  {"id":"btnLabel","component":"Text","text":"Click Me"}
                ]
              }
            }
            """;
        return new ComposerDemo(
            "interactive-button",
            "Interactive Button",
            "Simple card with a clickable action button.",
            [ParseElement(createJson), ParseElement(ComponentsJson)]
        );
    }

    private static ComposerDemo BuildProfileFormDemo()
    {
        string createJson = $$"""{"version":"1.0","createSurface":{"surfaceId":"profile-form","catalogId":"{{BasicCatalogId}}"} }""";
        const string DataJson = """{"version":"1.0","updateDataModel":{"surfaceId":"profile-form","path":"/","value":{"name":"Ada Lovelace","newsletter":true}}}""";
        const string ComponentsJson = """
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "profile-form",
                "components": [
                  {"id":"root","component":"Column","children":["nameField","newsCheck","saveBtn"]},
                  {"id":"nameField","component":"TextField","label":"Full Name","value":{"@path":"/name"}},
                  {"id":"newsCheck","component":"CheckBox","label":"Subscribe","value":{"@path":"/newsletter"}},
                  {"id":"saveBtn","component":"Button","child":"saveLabel","action":{"event":{"name":"save_profile","context":{"name":{"@path":"/name"},"newsletter":{"@path":"/newsletter"}}}}},
                  {"id":"saveLabel","component":"Text","text":"Save"}
                ]
              }
            }
            """;
        return new ComposerDemo(
            "profile-form",
            "Profile Form",
            "Two-way bound form with action context.",
            [ParseElement(createJson), ParseElement(DataJson), ParseElement(ComponentsJson)]
        );
    }

    private static JsonElement ParseElement(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
