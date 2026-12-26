using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Blazor.Security;

/// <summary>
/// Blazor-specific security guards complementing <see cref="MediaUrlPolicy"/> and <see cref="IconResolver"/>.
/// </summary>
public static partial class BlazorSecurityGuards
{
    /// <summary>Validates an SVG path data string using <see cref="IconResolver.IsValidSvgPath(string?)"/>.</summary>
    /// <param name="svgPath">The candidate SVG path string.</param>
    /// <returns><see langword="true"/> if safe and well-formed; otherwise, <see langword="false"/>.</returns>
    public static bool IsSafeSvgPath([NotNullWhen(true)] string? svgPath) => IconResolver.IsValidSvgPath(svgPath);

    /// <summary>Validates a media URL against the provided <paramref name="policy"/> (or <see cref="MediaUrlPolicy.Default"/>).</summary>
    /// <param name="rawUrl">The raw URL string to validate.</param>
    /// <param name="policy">Optional media URL policy override.</param>
    /// <returns>The validated URL string when allowed; otherwise, <see langword="null"/>.</returns>
    public static string? GetSafeMediaUrl(string? rawUrl, MediaUrlPolicy? policy = null)
    {
        MediaUrlPolicy effective = policy ?? MediaUrlPolicy.Default;
        return effective.IsAllowed(rawUrl, out _) ? rawUrl : null;
    }

    /// <summary>
    /// Validates a CSS color token against a strict allowlist (hex, <c>rgb()</c>/<c>rgba()</c>/<c>hsl()</c>/<c>hsla()</c>,
    /// simple named colors, or <c>var(--token)</c>) to block CSS injection such as semicolons or <c>url()</c>.
    /// </summary>
    /// <param name="value">The candidate CSS color string.</param>
    /// <returns><see langword="true"/> if the value is a safe CSS color token; otherwise, <see langword="false"/>.</returns>
    public static bool IsSafeCssColor([NotNullWhen(true)] string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            return false;
        }

        return SafeCssColorRegex().IsMatch(value);
    }

    [GeneratedRegex(
        @"^(#[0-9a-fA-F]{3,8}|[a-zA-Z]{3,20}|var\(--[a-zA-Z0-9\-_]{1,40}\)|(rgb|rgba|hsl|hsla)\([0-9.,%\s/\-]{1,40}\))$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex SafeCssColorRegex();
}
