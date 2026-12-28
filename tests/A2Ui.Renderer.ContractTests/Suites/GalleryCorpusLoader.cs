using SharedCorpusLoader = Blazejewicz.A2Ui.Gallery.Shared.Corpus.GalleryCorpusLoader;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Normalized golden gallery specification example loaded from <c>Specs/</c>.
/// </summary>
public sealed record GalleryCorpusEntry(
    string Id,
    string Name,
    string ProtocolVersion,
    bool IsBasic,
    string Filename,
    IReadOnlyList<string> RawJsonMessages
);

/// <summary>
/// Delegates golden A2UI gallery discovery and normalization to <see cref="SharedCorpusLoader"/>.
/// </summary>
public static class GalleryCorpusLoader
{
    /// <summary>Loads all golden gallery examples from the output <c>Specs/</c> directory.</summary>
    public static IReadOnlyList<GalleryCorpusEntry> LoadAll() =>
        Map(SharedCorpusLoader.LoadAll());

    /// <summary>Loads all golden gallery examples from <paramref name="specsDirectory"/>.</summary>
    public static IReadOnlyList<GalleryCorpusEntry> LoadAll(string specsDirectory) =>
        Map(SharedCorpusLoader.LoadAll(specsDirectory));

    private static List<GalleryCorpusEntry> Map(
        IReadOnlyList<Gallery.Shared.Corpus.GalleryExampleItem> items
    ) =>
    [
        .. items.Select(static i => new GalleryCorpusEntry(
            Id: i.Id,
            Name: i.Name,
            ProtocolVersion: i.ProtocolVersion,
            IsBasic: i.IsBasic,
            Filename: i.Filename,
            RawJsonMessages: i.RawJsonMessages
        )),
    ];
}
