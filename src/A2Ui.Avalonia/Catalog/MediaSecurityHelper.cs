using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Avalonia.Catalog;

/// <summary>
/// Validates media URLs against the A2UI protocol security specification.
/// Allows http:, https:, safe raster/audio/video data: URLs, and relative URLs without host prefix (not // or \).
/// Rejects javascript:, vbscript:, file:, blob:, content:, SVG/HTML data: URLs, userinfo, null/leading/trailing whitespace, or control chars.
/// </summary>
public static class MediaSecurityHelper
{
    /// <summary>
    /// Validates whether a media URL is safe according to the default A2UI security policy.
    /// </summary>
    /// <param name="url">The URL string to evaluate.</param>
    /// <returns><c>true</c> if the URL is safe to load; otherwise <c>false</c>.</returns>
    public static bool IsSafeMediaUrl(string? url) => MediaUrlPolicy.Default.IsAllowed(url);

    /// <summary>
    /// Validates whether a media URL is safe according to the specified allowed URI schemes.
    /// </summary>
    /// <param name="url">The URL string to evaluate.</param>
    /// <param name="allowedSchemes">Optional set of allowed URI schemes. When <see langword="null"/>, uses the default schemes (<c>http</c>, <c>https</c>, <c>data</c>).</param>
    /// <returns><c>true</c> if the URL is safe to load; otherwise <c>false</c>.</returns>
    public static bool IsSafeMediaUrl(string? url, IReadOnlySet<string>? allowedSchemes) =>
        ResolvePolicy(allowedSchemes).IsAllowed(url);

    /// <summary>
    /// Alias for <see cref="IsSafeMediaUrl(string?)"/>.
    /// </summary>
    public static bool IsAllowedMediaUrl(string? url) => IsSafeMediaUrl(url);

    /// <summary>
    /// Formats a URL for display, returning "no url" if null or "blocked unsafe url" if unsafe.
    /// </summary>
    public static string FormatSafeUrl(string? rawUrl) => MediaUrlPolicy.Default.FormatSafeUrl(rawUrl);

    /// <summary>
    /// Formats a URL for display using the specified allowed URI schemes, returning "no url" if null or "blocked unsafe url" if unsafe.
    /// </summary>
    public static string FormatSafeUrl(string? rawUrl, IReadOnlySet<string>? allowedSchemes) =>
        ResolvePolicy(allowedSchemes).FormatSafeUrl(rawUrl);

    private static MediaUrlPolicy ResolvePolicy(IReadOnlySet<string>? allowedSchemes) =>
        allowedSchemes is null ? MediaUrlPolicy.Default : new MediaUrlPolicy(allowedSchemes);
}
