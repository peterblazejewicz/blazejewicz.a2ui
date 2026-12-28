using Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;
using Blazejewicz.A2Ui.Gallery.Shared.Corpus;

namespace Blazejewicz.A2Ui.Blazor.Gallery.Services;

/// <summary>
/// Loads normalized A2UI golden specification examples from the shared <see cref="GalleryCorpusLoader"/>.
/// </summary>
public sealed class FileGalleryExampleSource : IGalleryExampleSource
{
    /// <inheritdoc />
    public Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(GalleryCorpusLoader.LoadAll());
    }
}
