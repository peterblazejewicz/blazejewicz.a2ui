using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;
using Blazejewicz.A2Ui.Core.Bindings;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Validates and extracts SVG icon paths and maps Basic Catalog icon names to Unicode glyphs.
/// </summary>
public static partial class IconResolver
{
    /// <summary>
    /// Maximum allowed length for an SVG path data string.
    /// </summary>
    public const int MaxSvgPathLength = 8192;

    /// <summary>
    /// Validates whether <paramref name="svgPath"/> contains only allowed SVG path commands,
    /// numeric tokens, punctuation, and ASCII whitespace, starts with <c>M</c> or <c>m</c>,
    /// and does not exceed <see cref="MaxSvgPathLength"/>.
    /// </summary>
    /// <param name="svgPath">The SVG path data string to validate.</param>
    /// <returns><see langword="true"/> if the path is valid; otherwise, <see langword="false"/>.</returns>
    public static bool IsValidSvgPath([NotNullWhen(true)] string? svgPath)
    {
        if (string.IsNullOrEmpty(svgPath) || svgPath.Length > MaxSvgPathLength)
        {
            return false;
        }

        return SvgPathRegex().IsMatch(svgPath);
    }

    /// <summary>
    /// Attempts to extract and validate an <c>svgPath</c> property from either a
    /// <see cref="DynamicValue.ObjectValue"/> or a resolved JSON object string.
    /// </summary>
    /// <param name="nameValue">The icon name <see cref="DynamicValue"/>.</param>
    /// <param name="resolvedString">The resolved string representation of <paramref name="nameValue"/>.</param>
    /// <param name="svgPath">
    /// When this method returns <see langword="true"/>, the validated SVG path string;
    /// otherwise, <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if a valid SVG path was extracted; otherwise, <see langword="false"/>.</returns>
    public static bool TryExtractSvgPath(
        DynamicValue? nameValue,
        string? resolvedString,
        [NotNullWhen(true)] out string? svgPath
    )
    {
        svgPath = null;

        if (nameValue is DynamicValue.ObjectValue obj && obj.Value.TryGetValue("svgPath", out object? svgObj))
        {
            string? candidate = svgObj switch
            {
                string s => s,
                JsonElement { ValueKind: JsonValueKind.String } el => el.GetString(),
                _ => null,
            };

            if (IsValidSvgPath(candidate))
            {
                svgPath = candidate;
                return true;
            }

            return false;
        }

        if (!string.IsNullOrEmpty(resolvedString) && resolvedString.TrimStart().StartsWith('{'))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(resolvedString);
                if (
                    doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("svgPath", out JsonElement prop)
                    && prop.ValueKind == JsonValueKind.String
                )
                {
                    string? candidate = prop.GetString();
                    if (IsValidSvgPath(candidate))
                    {
                        svgPath = candidate;
                        return true;
                    }
                }
            }
            catch (JsonException)
            {
                // Not a valid JSON object with svgPath; fall back to icon glyph lookup.
            }
        }

        return false;
    }

    /// <summary>
    /// Maps a Basic Catalog icon name to its Unicode glyph fallback.
    /// </summary>
    /// <param name="iconName">The Basic Catalog icon name.</param>
    /// <returns>The matching Unicode glyph, or a filled square (<c>\u25A0</c>) for unknown names.</returns>
    public static string ResolveGlyph(string? iconName) =>
        iconName switch
        {
            "add" => "\u2795",
            "check" => "\u2714",
            "close" => "\u2716",
            "delete" => "\uD83D\uDDD1",
            "edit" => "\u270F",
            "error" => "\u26A0",
            "favorite" => "\u2764",
            "home" => "\uD83C\uDFE0",
            "info" => "\u2139",
            "mail" => "\u2709",
            "menu" => "\u2630",
            "pause" => "\u23F8",
            "play" => "\u25B6",
            "search" => "\uD83D\uDD0D",
            "send" => "\u27A4",
            "settings" => "\u2699",
            "star" => "\u2B50",
            "warning" => "\u26A0",
            "arrowBack" => "\u2190",
            "arrowForward" => "\u2192",
            "refresh" => "\u21BB",
            "download" => "\u2B07",
            "upload" => "\u2B06",
            "visibility" => "\uD83D\uDC41",
            "visibilityOff" => "\uD83D\uDE48",
            "lock" => "\uD83D\uDD12",
            "lockOpen" => "\uD83D\uDD13",
            "person" => "\uD83D\uDC64",
            "notifications" => "\uD83D\uDD14",
            _ => "\u25A0",
        };

    [GeneratedRegex(
        @"^[ \t\r\n\f]*[Mm][MmLlHhVvCcSsQqTtAaZz0-9.,+\-eE \t\r\n\f]*\z",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex SvgPathRegex();
}
