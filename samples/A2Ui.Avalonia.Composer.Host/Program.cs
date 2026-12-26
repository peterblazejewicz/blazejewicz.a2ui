using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Browser;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Blazejewicz.A2Ui.Avalonia.Composer.Host;

internal sealed class ComposerHostConfig
{
    [JsonPropertyName("allowedOrigins")]
    public string[] AllowedOrigins { get; set; } = [];
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ComposerHostConfig))]
internal sealed partial class HostConfigJsonContext : JsonSerializerContext;

internal static class Program
{
    [SupportedOSPlatform("browser")]
    public static async Task Main(string[] args)
    {
        Uri? baseUri = ResolveBaseUri(args);
        using var http = baseUri is not null ? new HttpClient { BaseAddress = baseUri } : new HttpClient();

        string[] allowedOrigins = await LoadAllowedOriginsAsync(http).ConfigureAwait(false);
        JsonElement? catalogSchema = await LoadCatalogSchemaAsync(http).ConfigureAwait(false);

        var services = new ServiceCollection();
        services.AddA2UiComposerAvalonia(
            configure: options =>
            {
                foreach (string origin in allowedOrigins)
                {
                    options.AllowedOrigins.Add(origin);
                }

                if (catalogSchema is { } schema)
                {
                    options.Catalogs.Add(schema);
                }

                options.Demos.Add(BuildInteractiveButtonDemo());
            },
            configureAvalonia: avaloniaOptions =>
            {
                if (baseUri is not null && baseUri.Scheme is "http" or "https")
                {
                    avaloniaOptions.ImageBaseUri = baseUri;
                }
            }
        );

        ServiceProvider sp = services.BuildServiceProvider();
        await AppBuilder
            .Configure(() => new App(sp))
            .WithInterFont()
            .StartBrowserAppAsync("out")
            .ConfigureAwait(false);
    }

    private static Uri? ResolveBaseUri(string[] args)
    {
        if (args.Length == 0 || !Uri.TryCreate(args[0], UriKind.Absolute, out Uri? pageUri))
        {
            return null;
        }

        string path = pageUri.AbsolutePath;
        int lastSlash = path.LastIndexOf('/');
        string directoryPath = lastSlash >= 0 ? path[..(lastSlash + 1)] : "/";
        return new Uri($"{pageUri.Scheme}://{pageUri.Authority}{directoryPath}");
    }

    private static async Task<string[]> LoadAllowedOriginsAsync(HttpClient httpClient)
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

    private static async Task<JsonElement?> LoadCatalogSchemaAsync(HttpClient httpClient)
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

    private static ComposerDemo BuildInteractiveButtonDemo()
    {
        string createJson = $$"""{"version":"1.0","createSurface":{"surfaceId":"interactive-btn","catalogId":"{{A2UiProtocol.BasicCatalogIdV10}}"} }""";
        string componentsJson = """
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
        using var createDoc = JsonDocument.Parse(createJson);
        using var componentsDoc = JsonDocument.Parse(componentsJson);
        return new ComposerDemo(
            "interactive-button",
            "Interactive Button",
            "Simple card with a clickable action button.",
            [createDoc.RootElement.Clone(), componentsDoc.RootElement.Clone()]
        );
    }
}
