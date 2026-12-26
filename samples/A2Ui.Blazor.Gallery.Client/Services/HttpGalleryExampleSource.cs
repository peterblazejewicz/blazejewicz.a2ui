using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;

/// <summary>
/// Fetches the normalized golden example catalog from the host's <c>/api/examples</c> endpoint.
/// </summary>
public sealed class HttpGalleryExampleSource(HttpClient httpClient) : IGalleryExampleSource
{
    private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));

    /// <inheritdoc />
    public async Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default)
    {
        GalleryExampleItem[]? items = await this._httpClient
            .GetFromJsonAsync("/api/examples", GalleryJsonContext.Default.GalleryExampleItemArray, ct)
            .ConfigureAwait(false);
        return items ?? [];
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(GalleryExampleItem[]))]
[JsonSerializable(typeof(IReadOnlyList<GalleryExampleItem>))]
internal sealed partial class GalleryJsonContext : JsonSerializerContext;
