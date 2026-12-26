using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Validates media URLs against the A2UI protocol security policy.
/// Allows <c>http:</c>, <c>https:</c>, validated raster/audio/video <c>data:</c> URLs,
/// and relative URLs without host or drive prefixes.
/// </summary>
/// <param name="allowedSchemes">
/// Optional set of allowed absolute URI schemes. When <see langword="null"/>,
/// <see cref="DefaultAllowedSchemes"/> is used.
/// </param>
/// <param name="allowedDataMediaTypes">
/// Optional set of allowed <c>data:</c> image media types. When <see langword="null"/>,
/// <see cref="DefaultAllowedDataMediaTypes"/> is used. Validated <c>audio/*</c> and
/// <c>video/*</c> subtypes remain allowed when <c>data</c> is in <see cref="AllowedSchemes"/>;
/// <c>image/svg+xml</c> and <c>text/html</c> are always rejected.
/// </param>
public sealed class MediaUrlPolicy(
    IReadOnlySet<string>? allowedSchemes = null,
    IReadOnlySet<string>? allowedDataMediaTypes = null
)
{
    /// <summary>
    /// Gets the default set of allowed absolute URI schemes (<c>http</c>, <c>https</c>, <c>data</c>).
    /// </summary>
    public static FrozenSet<string> DefaultAllowedSchemes { get; } = FrozenSet.ToFrozenSet(
        ["http", "https", "data"],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>
    /// Gets the default set of allowed <c>data:</c> raster image media types.
    /// </summary>
    public static FrozenSet<string> DefaultAllowedDataMediaTypes { get; } = FrozenSet.ToFrozenSet(
        ["image/png", "image/jpeg", "image/gif", "image/webp", "image/avif", "image/bmp"],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>
    /// Gets the default <see cref="MediaUrlPolicy"/> instance.
    /// </summary>
    public static MediaUrlPolicy Default { get; } = new();

    /// <summary>
    /// Gets the case-insensitive set of allowed absolute URI schemes for this policy.
    /// </summary>
    public IReadOnlySet<string> AllowedSchemes { get; } =
        allowedSchemes is null ? DefaultAllowedSchemes : NormalizeSet(allowedSchemes);

    /// <summary>
    /// Gets the case-insensitive set of allowed <c>data:</c> media types for this policy.
    /// </summary>
    public IReadOnlySet<string> AllowedDataMediaTypes { get; } =
        allowedDataMediaTypes is null ? DefaultAllowedDataMediaTypes : NormalizeSet(allowedDataMediaTypes);

    /// <summary>
    /// Validates whether <paramref name="rawUrl"/> is allowed by this policy and returns the parsed <see cref="Uri"/>.
    /// </summary>
    /// <param name="rawUrl">The raw URL string to evaluate.</param>
    /// <param name="safeUri">
    /// When this method returns <see langword="true"/>, the validated absolute or relative <see cref="Uri"/>;
    /// otherwise, <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if the URL is allowed; otherwise, <see langword="false"/>.</returns>
    public bool IsAllowed(string? rawUrl, [NotNullWhen(true)] out Uri? safeUri)
    {
        safeUri = null;
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return false;
        }

        // Reject leading or trailing whitespace without trimming (prevents pre-trim scheme bypasses).
        if (char.IsWhiteSpace(rawUrl[0]) || char.IsWhiteSpace(rawUrl[^1]))
        {
            return false;
        }

        // Reject strings containing any control character.
        foreach (char c in rawUrl)
        {
            if (char.IsControl(c))
            {
                return false;
            }
        }

        // Reject backslash-prefixed paths (e.g., \\evil.com\x.png or \file).
        if (rawUrl.StartsWith('\\'))
        {
            return false;
        }

        // Reject protocol-relative URLs (e.g., //evil.com/x.png).
        if (rawUrl.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        // Reject drive-letter colon patterns (e.g., /C:/ or /c:).
        if (rawUrl.StartsWith('/') && rawUrl.Length >= 3 && char.IsLetter(rawUrl[1]) && rawUrl[2] == ':')
        {
            return false;
        }

        // If it parses as an absolute URI, validate against the allowed scheme list.
        if (Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? absoluteUri))
        {
            if (!this.AllowedSchemes.Contains(absoluteUri.Scheme))
            {
                return false;
            }

            if (string.Equals(absoluteUri.Scheme, "data", StringComparison.OrdinalIgnoreCase))
            {
                if (!this.IsSafeDataUrl(rawUrl))
                {
                    return false;
                }

                safeUri = absoluteUri;
                return true;
            }

            if (HasUserInfo(rawUrl, absoluteUri))
            {
                return false;
            }

            safeUri = absoluteUri;
            return true;
        }

        // Reject scheme-like prefixes (colon before first slash/backslash/query) that did not parse as absolute.
        int colonIdx = rawUrl.IndexOf(':');
        int slashIdx = rawUrl.IndexOfAny(['/', '\\', '?']);
        if (colonIdx >= 0 && (slashIdx < 0 || colonIdx < slashIdx))
        {
            return false;
        }

        // Allow valid relative URIs.
        if (Uri.TryCreate(rawUrl, UriKind.Relative, out Uri? relativeUri))
        {
            safeUri = relativeUri;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Validates whether <paramref name="rawUrl"/> is allowed by this policy.
    /// </summary>
    /// <param name="rawUrl">The raw URL string to evaluate.</param>
    /// <returns><see langword="true"/> if the URL is allowed; otherwise, <see langword="false"/>.</returns>
    public bool IsAllowed(string? rawUrl) => this.IsAllowed(rawUrl, out _);

    /// <summary>
    /// Formats a URL for display, returning <c>"no url"</c> if <see langword="null"/>,
    /// the raw URL if allowed, or <c>"blocked unsafe url"</c> otherwise.
    /// </summary>
    /// <param name="rawUrl">The raw URL string to format.</param>
    /// <returns>A safe display string for the URL.</returns>
    public string FormatSafeUrl(string? rawUrl)
    {
        if (rawUrl is null)
        {
            return "no url";
        }

        return this.IsAllowed(rawUrl) ? rawUrl : "blocked unsafe url";
    }

    private static FrozenSet<string> NormalizeSet(IReadOnlySet<string> source)
    {
        if (source is FrozenSet<string> frozen && Equals(frozen.Comparer, StringComparer.OrdinalIgnoreCase))
        {
            return frozen;
        }

        return FrozenSet.ToFrozenSet(source, StringComparer.OrdinalIgnoreCase);
    }

    private bool IsSafeDataUrl(string url)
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

        if (
            mime.Equals("image/svg+xml", StringComparison.OrdinalIgnoreCase)
            || mime.Equals("text/html", StringComparison.OrdinalIgnoreCase)
        )
        {
            return false;
        }

        if (this.AllowedDataMediaTypes.Contains(mime.ToString()))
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
}
