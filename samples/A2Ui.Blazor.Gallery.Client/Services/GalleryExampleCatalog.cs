using Blazejewicz.A2Ui.Gallery.Shared.Corpus;

namespace Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;

/// <summary>
/// Abstracts loading the A2UI golden example corpus across Static SSR, Interactive Server, WebAssembly, Auto, and standalone Playground modes.
/// </summary>
public interface IGalleryExampleSource
{
    /// <summary>Loads all available golden A2UI specification examples.</summary>
    /// <param name="ct">Optional cancellation token.</param>
    /// <returns>An ordered list of normalized <see cref="GalleryExampleItem"/> entries.</returns>
    Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default);
}
