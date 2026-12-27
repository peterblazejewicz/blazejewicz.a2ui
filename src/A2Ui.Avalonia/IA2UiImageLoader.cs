using Avalonia.Media.Imaging;

namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Loads and decodes validated media URIs into Avalonia <see cref="Bitmap"/> instances
/// for the <c>Image</c> catalog entry.
/// </summary>
public interface IA2UiImageLoader
{
    /// <summary>
    /// Loads a bitmap from a validated <paramref name="uri"/> (absolute <c>http</c>, <c>https</c>, <c>data</c>,
    /// or relative when supported by the loader), enforcing <paramref name="maxBytes"/>.
    /// Returns <see langword="null"/> if the payload exceeds <paramref name="maxBytes"/> or cannot be decoded.
    /// </summary>
    /// <param name="uri">The validated image URI to load.</param>
    /// <param name="maxBytes">The maximum allowed payload size in bytes.</param>
    /// <param name="cancellationToken">Cancellation token tied to the active surface lifetime.</param>
    /// <returns>The decoded <see cref="Bitmap"/>, or <see langword="null"/> if unavailable or rejected.</returns>
    ValueTask<Bitmap?> LoadAsync(Uri uri, int maxBytes, CancellationToken cancellationToken = default);
}
