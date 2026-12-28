namespace Blazejewicz.A2Ui.Gallery.Shared.Corpus;

/// <summary>
/// Normalized golden A2UI specification example record shared across desktop gallery,
/// web gallery, static playground, and renderer contract tests.
/// </summary>
public sealed record GalleryExampleItem(
    string Id,
    string Name,
    string Title,
    string Filename,
    string Description,
    string ProtocolVersion,
    bool IsBasic,
    IReadOnlyList<string> RawJsonMessages
);
