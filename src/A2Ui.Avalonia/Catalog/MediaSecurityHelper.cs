using System.Collections.Frozen;

namespace Blazejewicz.A2Ui.Avalonia.Catalog;

/// <summary>
/// Validates media URLs against the A2UI protocol security specification.
/// Allows http:, https:, safe raster/audio/video data: URLs, and relative URLs without host prefix (not // or \).
/// Rejects javascript:, vbscript:, file:, blob:, content:, SVG/HTML data: URLs, userinfo, null/leading/trailing whitespace, or control chars.
/// </summary>
public static class MediaSecurityHelper
{
    private static readonly FrozenSet<string> s_defaultAllowedSchemes = FrozenSet.ToFrozenSet(
        ["http", "https", "data"],
        StringComparer.OrdinalIgnoreCase
    );

    private static readonly FrozenSet<string> s_allowedDataImageMimeTypes = FrozenSet.ToFrozenSet(
        ["image/png", "image/jpeg", "image/gif", "image/webp", "image/avif", "image/bmp"],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>
    /// Validates whether a media URL is safe according to the default A2UI security policy.
    /// </summary>
    /// <param name="url">The URL string to evaluate.</param>
    /// <returns><c>true</c> if the URL is safe to load; otherwise <c>false</c>.</returns>
    public static bool IsSafeMediaUrl(string? url) => IsSafeMediaUrl(url, s_defaultAllowedSchemes);

    /// <summary>
    /// Validates whether a media URL is safe according to the specified allowed URI schemes.
    /// </summary>
    /// <param name="url">The URL string to evaluate.</param>
    /// <param name="allowedSchemes">Optional set of allowed URI schemes. When <see langword="null"/>, uses the default schemes (<c>http</c>, <c>https</c>, <c>data</c>).</param>
    /// <returns><c>true</c> if the URL is safe to load; otherwise <c>false</c>.</returns>
    public static bool IsSafeMediaUrl(string? url, IReadOnlySet<string>? allowedSchemes)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        // Reject leading or trailing whitespace without trimming (prevents pre-trim scheme bypasses)
        if (char.IsWhiteSpace(url[0]) || char.IsWhiteSpace(url[^1]))
        {
            return false;
        }

        // Reject if string contains any control characters
        foreach (char c in url)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        // Reject backslash-prefixed paths (e.g., \\evil.com\x.png or \file)
        if (url.StartsWith('\\'))
        {
            return false;
        }

        // Reject protocol-relative URLs (e.g., //evil.com/x.png)
        if (url.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        // Reject drive-letter colon patterns (e.g., /C:/ or /c:)
        if (url.StartsWith('/') && url.Length >= 3 && char.IsLetter(url[1]) && url[2] == ':')
        {
            return false;
        }

        var schemes = allowedSchemes ?? s_defaultAllowedSchemes;

        // If it parses as an absolute URI, check against the allowed scheme list
        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            if (!schemes.Contains(uri.Scheme))
            {
                return false;
            }

            if (string.Equals(uri.Scheme, "data", StringComparison.OrdinalIgnoreCase))
            {
                return IsSafeDataUrl(url);
            }

            return !HasUserInfo(url, uri);
        }

        // Reject scheme-like prefixes (colon before first slash/backslash/query) that did not parse as absolute
        int colonIdx = url.IndexOf(':');
        int slashIdx = url.IndexOfAny(['/', '\\', '?']);
        if (colonIdx >= 0 && (slashIdx < 0 || colonIdx < slashIdx))
        {
            return false;
        }

        // If it parses as a relative URI, allow it
        return Uri.TryCreate(url, UriKind.Relative, out _);
    }

    private static bool IsSafeDataUrl(string url)
    {
        if (!url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        ReadOnlySpan<char> rest = url.AsSpan(5);
        int commaIdx = rest.IndexOf(',');
        if (commaIdx < 0)
        {
            return false;
        }

        ReadOnlySpan<char> header = rest[..commaIdx];
        if (header.Contains('#'))
        {
            return false;
        }

        int semiIdx = header.IndexOf(';');
        ReadOnlySpan<char> mime = semiIdx >= 0 ? header[..semiIdx] : header;
        if (mime.IsEmpty)
        {
            return false;
        }

        if (s_allowedDataImageMimeTypes.Contains(mime.ToString()))
        {
            return true;
        }

        if (
            !mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
            && !mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        ReadOnlySpan<char> subtype = mime[6..];
        if (subtype.IsEmpty)
        {
            return false;
        }

        foreach (char c in subtype)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('-' or '.' or '+' or '_'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasUserInfo(string url, Uri uri)
    {
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return true;
        }

        ReadOnlySpan<char> afterScheme = url.AsSpan(uri.Scheme.Length);
        if (!afterScheme.StartsWith("://", StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> rest = afterScheme[3..];
        int endIdx = rest.IndexOfAny('/', '?', '#');
        ReadOnlySpan<char> authority = endIdx >= 0 ? rest[..endIdx] : rest;
        return authority.Contains('@');
    }

    /// <summary>
    /// Alias for <see cref="IsSafeMediaUrl(string?)"/>.
    /// </summary>
    public static bool IsAllowedMediaUrl(string? url) => IsSafeMediaUrl(url);

    /// <summary>
    /// Formats a URL for display, returning "no url" if null or "blocked unsafe url" if unsafe.
    /// </summary>
    public static string FormatSafeUrl(string? rawUrl) => FormatSafeUrl(rawUrl, s_defaultAllowedSchemes);

    /// <summary>
    /// Formats a URL for display using the specified allowed URI schemes, returning "no url" if null or "blocked unsafe url" if unsafe.
    /// </summary>
    public static string FormatSafeUrl(string? rawUrl, IReadOnlySet<string>? allowedSchemes)
    {
        if (rawUrl is null)
        {
            return "no url";
        }

        return IsSafeMediaUrl(rawUrl, allowedSchemes) ? rawUrl : "blocked unsafe url";
    }
}
