namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Visual theme preset applied by a Composer preview host independently of light/dark brightness mode.
/// </summary>
public enum ComposerThemePreset
{
    /// <summary>Default Fluent 2 semantic theme tokens.</summary>
    Fluent2 = 0,

    /// <summary>A2UI Composer parity token overlay layered over Fluent 2 defaults.</summary>
    Composer = 1,
}

/// <summary>
/// Pure-BCL parser for selecting a <see cref="ComposerThemePreset"/> from a host page URI or raw query value.
/// </summary>
public static class ComposerThemePresetParser
{
    /// <summary>
    /// Parses the first <c>preset</c> query parameter from <paramref name="uri"/> without modifying unrelated parameters.
    /// Returns <see cref="ComposerThemePreset.Fluent2"/> when the URI is invalid, absent, or unrecognized.
    /// </summary>
    /// <param name="uri">Absolute page URI string (for example, <c>location.href</c>).</param>
    /// <returns>The resolved <see cref="ComposerThemePreset"/>.</returns>
    public static ComposerThemePreset ParseFromUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed))
        {
            return ComposerThemePreset.Fluent2;
        }

        string query = parsed.Query;
        if (string.IsNullOrEmpty(query))
        {
            return ComposerThemePreset.Fluent2;
        }

        ReadOnlySpan<char> span = query.AsSpan();
        if (span[0] == '?')
        {
            span = span[1..];
        }

        while (!span.IsEmpty)
        {
            int ampIndex = span.IndexOf('&');
            ReadOnlySpan<char> pair = ampIndex >= 0 ? span[..ampIndex] : span;
            span = ampIndex >= 0 ? span[(ampIndex + 1)..] : [];

            int eqIndex = pair.IndexOf('=');
            ReadOnlySpan<char> rawKey = eqIndex >= 0 ? pair[..eqIndex] : pair;
            string key = DecodeQueryComponent(rawKey);
            if (!string.Equals(key, "preset", StringComparison.Ordinal))
            {
                continue;
            }

            string value = eqIndex >= 0 ? DecodeQueryComponent(pair[(eqIndex + 1)..]) : string.Empty;
            return ParsePresetValue(value);
        }

        return ComposerThemePreset.Fluent2;
    }

    /// <summary>
    /// Parses a raw <c>preset</c> query value case-insensitively.
    /// Returns <see cref="ComposerThemePreset.Composer"/> for <c>"composer"</c>, and
    /// <see cref="ComposerThemePreset.Fluent2"/> for all other values.
    /// </summary>
    /// <param name="value">Raw query parameter value.</param>
    /// <returns>The resolved <see cref="ComposerThemePreset"/>.</returns>
    public static ComposerThemePreset ParsePresetValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ComposerThemePreset.Fluent2;
        }

        return string.Equals(value.Trim(), "composer", StringComparison.OrdinalIgnoreCase)
            ? ComposerThemePreset.Composer
            : ComposerThemePreset.Fluent2;
    }

    private static string DecodeQueryComponent(ReadOnlySpan<char> component)
    {
        if (component.IsEmpty)
        {
            return string.Empty;
        }

        string text = component.Contains('+')
            ? component.ToString().Replace('+', ' ')
            : component.ToString();

        return Uri.UnescapeDataString(text);
    }
}
