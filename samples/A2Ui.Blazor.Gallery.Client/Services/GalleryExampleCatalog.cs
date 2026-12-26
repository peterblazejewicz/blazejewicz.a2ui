namespace Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;

/// <summary>
/// Immutable DTO representing a normalized A2UI golden specification example for the Blazor Gallery.
/// </summary>
/// <param name="Id">Unique surface/example identifier.</param>
/// <param name="Title">Human-readable display title derived from the filename.</param>
/// <param name="Filename">Original JSON filename.</param>
/// <param name="Description">Example description from the spec envelope or source fallback.</param>
/// <param name="ProtocolVersion">Protocol label (<c>"v0.9.1"</c> or <c>"v1.0"</c>).</param>
/// <param name="IsBasic">Whether the example targets the Basic Catalog.</param>
/// <param name="RawJsonMessages">Normalized sequence of single-message JSON envelopes ready for <c>SurfaceManager.Process</c>.</param>
public sealed record GalleryExampleItem(
    string Id,
    string Title,
    string Filename,
    string Description,
    string ProtocolVersion,
    bool IsBasic,
    IReadOnlyList<string> RawJsonMessages
);

/// <summary>
/// Abstracts loading the A2UI golden example corpus across Static SSR, Interactive Server, WebAssembly, and Auto render modes.
/// </summary>
public interface IGalleryExampleSource
{
    /// <summary>Loads all available golden A2UI specification examples.</summary>
    /// <param name="ct">Optional cancellation token.</param>
    /// <returns>An ordered list of normalized <see cref="GalleryExampleItem"/> entries.</returns>
    Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default);
}
