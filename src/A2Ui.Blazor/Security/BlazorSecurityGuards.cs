using System.Diagnostics.CodeAnalysis;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Blazor.Security;

/// <summary>
/// Blazor-specific security guards complementing <see cref="MediaUrlPolicy"/> and <see cref="IconResolver"/>.
/// </summary>
public static class BlazorSecurityGuards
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
}
