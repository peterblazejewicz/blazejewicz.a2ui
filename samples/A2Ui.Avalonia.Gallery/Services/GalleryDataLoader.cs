using Blazejewicz.A2Ui.Avalonia.Gallery.Models;
using Blazejewicz.A2Ui.Gallery.Shared.Corpus;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia.Gallery.Services;

/// <summary>
/// Loads A2UI spec examples by delegating to the shared <see cref="GalleryCorpusLoader"/>.
/// </summary>
public sealed class GalleryDataLoader(ILogger<GalleryDataLoader> logger)
{
    private readonly ILogger<GalleryDataLoader> _logger = logger;

    public Task<IReadOnlyList<DemoItem>> LoadAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<GalleryExampleItem> shared = GalleryCorpusLoader.LoadAll();
        if (shared.Count == 0)
        {
            GalleryDataLoaderLog.SpecsDirectoryEmpty(this._logger, Path.Combine(AppContext.BaseDirectory, "Specs"));
        }

        IReadOnlyList<DemoItem> items =
        [
            .. shared.Select(static item => new DemoItem(
                Id: item.Id,
                Title: item.Title,
                Filename: item.Filename,
                Description: item.Description,
                Messages: [],
                IsBasic: item.IsBasic,
                ProtocolVersion: item.ProtocolVersion,
                RawJsonMessages: item.RawJsonMessages
            )),
        ];
        return Task.FromResult(items);
    }
}

internal static partial class GalleryDataLoaderLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "No golden spec examples found in: {Directory}")]
    public static partial void SpecsDirectoryEmpty(ILogger logger, string directory);
}
