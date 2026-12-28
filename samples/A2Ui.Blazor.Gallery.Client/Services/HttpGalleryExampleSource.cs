using System.Net.Http.Json;
using Blazejewicz.A2Ui.Gallery.Shared.Corpus;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;

/// <summary>
/// Fetches the normalized golden example catalog from relative <c>examples.json</c> in
/// standalone static Playground mode or from <c>/api/examples</c> on server-hosted routes.
/// </summary>
public sealed class HttpGalleryExampleSource(HttpClient httpClient, IWebAssemblyHostEnvironment hostEnvironment) : IGalleryExampleSource
{
    private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    private readonly string _endpoint = string.Equals(hostEnvironment.Environment, "StandalonePlayground", StringComparison.Ordinal)
        ? "examples.json"
        : "/api/examples";

    /// <inheritdoc />
    public async Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default)
    {
        GalleryExampleItem[]? items = await this._httpClient
            .GetFromJsonAsync(this._endpoint, GalleryJsonContext.Default.GalleryExampleItemArray, ct)
            .ConfigureAwait(false);
        return items ?? [];
    }
}
