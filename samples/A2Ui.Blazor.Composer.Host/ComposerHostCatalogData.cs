using System.Text.Json;
using System.Text.Json.Serialization;
using Blazejewicz.A2Ui.Composer;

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

        options.PopulateBasicCatalogDefaults(catalog);
    }
}
