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
/// <see cref="DefaultAllowedDataMediaTypes"/> is used. Explicit safe <c>audio/*</c> and
/// <c>video/*</c> subtypes remain allowed when <c>data</c> is in <see cref="AllowedSchemes"/>;
/// <c>image/svg+xml</c>, <c>text/html</c>, and SVG-based media subtypes are always rejected.
/// </param>
/// <param name="maxDataUrlLength">
/// Optional maximum allowed character length for <c>data:</c> URLs.
/// Defaults to <see cref="DefaultMaxDataUrlLength"/>.
/// </param>
public sealed class MediaUrlPolicy(
    IReadOnlySet<string>? allowedSchemes = null,
    IReadOnlySet<string>? allowedDataMediaTypes = null,
    int maxDataUrlLength = MediaUrlPolicy.DefaultMaxDataUrlLength
)
{
    /// <summary>
    /// Gets the default maximum allowed character length for <c>data:</c> URLs (2,097,152 characters).
    /// </summary>
    public const int DefaultMaxDataUrlLength = 2 * 1024 * 1024;

    private static readonly FrozenSet<string> s_safeAudioVideoDataMediaTypes = FrozenSet.ToFrozenSet(
        [
            "audio/mpeg",
            "audio/mp3",
            "audio/mp4",
            "audio/ogg",
            "audio/wav",
            "audio/x-wav",
            "audio/webm",
            "audio/aac",
            "audio/flac",
            "video/mp4",
            "video/webm",
            "video/ogg",
        ],
        StringComparer.OrdinalIgnoreCase
    );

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
    /// Gets the maximum allowed character length for <c>data:</c> URLs.
    /// </summary>
    public int MaxDataUrlLength { get; } = maxDataUrlLength > 0
        ? maxDataUrlLength
        : throw new ArgumentOutOfRangeException(nameof(maxDataUrlLength), "Maximum data URL length must be positive.");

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
        if (ContainsControlCharacters(rawUrl))
        {
            return false;
        }

        // Reject backslash-prefixed paths (e.g., \\evil.com\x.png or \file).
        if (rawUrl.StartsWith('\\'))
        {
            return false;
        }

        // Reject protocol-relative and WHATWG backslash-normalized URLs (e.g., //evil.com/x.png, /\evil.com/x.png).
        if (
            rawUrl.StartsWith("//", StringComparison.Ordinal)
            || rawUrl.StartsWith("/\\", StringComparison.Ordinal)
        )
        {
            return false;
        }

        // Reject drive-letter colon patterns (e.g., /C:/ or /c:).
        if (rawUrl.StartsWith('/') && rawUrl.Length >= 3 && char.IsLetter(rawUrl[1]) && rawUrl[2] == ':')
        {
            return false;
        }

        // RFC 3986 absolute URIs always start with a scheme letter, never '/'.
        // Guarding !StartsWith('/') prevents Unix/macOS/WASM System.Uri from treating '/images/logo.png' as file:///.
        if (!rawUrl.StartsWith('/') && Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? absoluteUri))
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

            if (HasUserInfo(absoluteUri))
            {
                return false;
            }

            safeUri = absoluteUri;
            return true;
        }

        // Reject backslashes in relative URLs (invalid per RFC 3986 and normalized to '/' by WHATWG browsers).
        if (rawUrl.Contains('\\'))
        {
            return false;
        }

        // Reject scheme-like prefixes (colon before first delimiter) that did not parse as absolute.
        int colonIdx = rawUrl.IndexOf(':');
        int delimIdx = rawUrl.IndexOfAny(['/', '?', '#']);
        if (colonIdx >= 0 && (delimIdx < 0 || colonIdx < delimIdx))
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
    /// <c>"data:&lt;mime&gt; (inline)"</c> for allowed <c>data:</c> URLs,
    /// the raw URL for other allowed URLs, or <c>"blocked unsafe url"</c> otherwise.
    /// </summary>
    /// <param name="rawUrl">The raw URL string to format.</param>
    /// <returns>A safe display string for the URL.</returns>
    public string FormatSafeUrl(string? rawUrl)
    {
        if (rawUrl is null)
        {
            return "no url";
        }

        if (!this.IsAllowed(rawUrl, out Uri? safeUri))
        {
            return "blocked unsafe url";
        }

        if (
            safeUri.IsAbsoluteUri
            && string.Equals(safeUri.Scheme, "data", StringComparison.OrdinalIgnoreCase)
            && TryExtractDataMediaType(rawUrl, out ReadOnlySpan<char> mime)
        )
        {
            return $"data:{mime} (inline)";
        }

        return rawUrl;
    }

    private static FrozenSet<string> NormalizeSet(IReadOnlySet<string> source)
    {
        if (source is FrozenSet<string> frozen && Equals(frozen.Comparer, StringComparer.OrdinalIgnoreCase))
        {
            return frozen;
        }

        return FrozenSet.ToFrozenSet(source, StringComparer.OrdinalIgnoreCase);
    }

    private static bool TryExtractDataMediaType(string url, out ReadOnlySpan<char> mime)
    {
        mime = default;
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
        ReadOnlySpan<char> candidate = semiIdx >= 0 ? header[..semiIdx] : header;
        if (candidate.IsEmpty)
        {
            return false;
        }

        mime = candidate;
        return true;
    }

    private bool IsSafeDataUrl(string url)
    {
        if (url.Length > this.MaxDataUrlLength || !TryExtractDataMediaType(url, out ReadOnlySpan<char> mime))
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

        string mimeString = mime.ToString();
        return this.AllowedDataMediaTypes.Contains(mimeString)
            || s_safeAudioVideoDataMediaTypes.Contains(mimeString);
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="value"/> contains any Unicode control character.
    /// </summary>
    /// <param name="value">The string to inspect.</param>
    /// <returns><see langword="true"/> when at least one control character is present; otherwise, <see langword="false"/>.</returns>
    public static bool ContainsControlCharacters(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        foreach (char c in value)
        {
            if (char.IsControl(c))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns <see langword="true"/> if an absolute <see cref="Uri"/> carries userinfo (including empty-userinfo
    /// forms such as <c>https://@example.com/</c>). Trims leading whitespace before inspecting the authority segment.
    /// </summary>
    /// <param name="uri">The absolute URI to inspect.</param>
    /// <returns><see langword="true"/> when userinfo or an <c>@</c> delimiter is present in the authority; otherwise, <see langword="false"/>.</returns>
    public static bool HasUserInfo(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return true;
        }

        ReadOnlySpan<char> trimmed = uri.OriginalString.AsSpan().TrimStart();
        if (trimmed.Length <= uri.Scheme.Length)
        {
            return false;
        }

        ReadOnlySpan<char> afterScheme = trimmed[uri.Scheme.Length..];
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
