using System.Globalization;
using Blazejewicz.A2Ui.TokenGen;

namespace Blazejewicz.A2Ui.TestHelpers;

/// <summary>
/// Loads canonical W3C DTCG token definitions (<c>tokens/fluent2.tokens.json</c> and
/// <c>tokens/composer.tokens.json</c>) via <see cref="TokenParser"/> and exposes independent
/// primitive formatters for token-driven test assertions.
/// </summary>
public sealed class DesignTokenTestHelper
{
    private const string Fluent2RelativePath = "tokens/fluent2.tokens.json";
    private const string ComposerRelativePath = "tokens/composer.tokens.json";

    private static readonly Lazy<DesignTokenTestHelper> s_default = new(
        static () => new DesignTokenTestHelper(BasicCatalogSchemaLoader.FindRepoRoot())
    );

    private readonly Dictionary<string, ResolvedToken> _baseTokens;
    private readonly Dictionary<string, ResolvedToken> _overlayTokens;

    /// <summary>Initializes a helper backed by the canonical token files under <paramref name="repoRoot"/>.</summary>
    /// <param name="repoRoot">Repository root directory containing <c>tokens/</c>.</param>
    public DesignTokenTestHelper(string repoRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repoRoot);

        string baseFullPath = Path.Combine(repoRoot, Fluent2RelativePath.Replace('/', Path.DirectorySeparatorChar));
        string overlayFullPath = Path.Combine(repoRoot, ComposerRelativePath.Replace('/', Path.DirectorySeparatorChar));

        DesignTokenDocument baseDoc = TokenParser.ParseFile(baseFullPath, TokenDocumentRole.Base, Fluent2RelativePath);
        DesignTokenDocument overlayDoc = TokenParser.ParseFile(overlayFullPath, TokenDocumentRole.Overlay, ComposerRelativePath);

        this._baseTokens = TokenParser.Resolve(baseDoc, baseDocument: null)
            .ToDictionary(static t => t.Path, StringComparer.Ordinal);
        this._overlayTokens = TokenParser.Resolve(overlayDoc, baseDoc)
            .ToDictionary(static t => t.Path, StringComparer.Ordinal);
    }

    /// <summary>Gets the lazily loaded helper for the current repository.</summary>
    public static DesignTokenTestHelper Default => s_default.Value;

    /// <summary>Returns the resolved token for <paramref name="path"/>, preferring Composer overrides when requested.</summary>
    public ResolvedToken GetToken(string path, bool composer = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (composer && this._overlayTokens.TryGetValue(path, out ResolvedToken? overlayToken))
        {
            return overlayToken;
        }

        if (this._baseTokens.TryGetValue(path, out ResolvedToken? baseToken))
        {
            return baseToken;
        }

        throw new KeyNotFoundException($"Design token '{path}' was not found in '{Fluent2RelativePath}'.");
    }

    /// <summary>Formats an opaque color token as uppercase <c>#RRGGBB</c>.</summary>
    public string GetHexRgb(string path, bool dark = false, bool composer = false)
    {
        ColorValue color = this.GetColor(path, dark, composer);
        if (color.Alpha != byte.MaxValue)
        {
            throw new InvalidOperationException($"Token '{path}' has alpha {color.Alpha}; use GetHexArgb instead.");
        }

        return $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}";
    }

    /// <summary>Formats a color token as uppercase <c>#AARRGGBB</c>.</summary>
    public string GetHexArgb(string path, bool dark = false, bool composer = false)
    {
        ColorValue color = this.GetColor(path, dark, composer);
        return $"#{color.Alpha:X2}{color.Red:X2}{color.Green:X2}{color.Blue:X2}";
    }

    /// <summary>Formats a color token as browser computed <c>rgb(r, g, b)</c> or <c>rgba(r, g, b, a)</c>.</summary>
    public string GetCssRgb(string path, bool dark = false, bool composer = false)
    {
        ColorValue color = this.GetColor(path, dark, composer);
        if (color.Alpha == byte.MaxValue)
        {
            return $"rgb({color.Red}, {color.Green}, {color.Blue})";
        }

        return $"rgba({color.Red}, {color.Green}, {color.Blue}, {FormatAlpha(color.Alpha)})";
    }

    /// <summary>Formats a resolved token value using canonical CSS custom property syntax.</summary>
    public string GetCssValue(string path, bool dark = false, bool composer = false)
    {
        ResolvedValue value = this.GetValue(path, dark, composer);
        return value switch
        {
            ColorValue c when c.Alpha == 0 => "transparent",
            ColorValue c when c.Alpha == byte.MaxValue => $"#{c.Red:x2}{c.Green:x2}{c.Blue:x2}",
            ColorValue c => $"rgb({c.Red} {c.Green} {c.Blue} / {FormatAlpha(c.Alpha)})",
            DimensionValue d => $"{FormatDouble(d.Value)}{d.Unit}",
            FontFamilyValue f => string.Join(
                ", ",
                f.Families.Select(static name => name.Contains(' ', StringComparison.Ordinal) ? $"\"{name}\"" : name)
            ),
            FontWeightValue w => w.Weight.ToString(CultureInfo.InvariantCulture),
            NumberValue n => FormatDouble(n.Value),
            _ => throw new InvalidOperationException($"Unsupported value type '{value.GetType().Name}' for token '{path}'."),
        };
    }

    /// <summary>Returns a dimension token converted to pixels/DIPs (<c>rem</c> multiplied by 16).</summary>
    public double GetDimensionPx(string path, bool composer = false)
    {
        ResolvedValue value = this.GetValue(path, dark: false, composer);
        if (value is not DimensionValue dimension)
        {
            throw new InvalidOperationException($"Token '{path}' is '{value.GetType().Name}', expected DimensionValue.");
        }

        return string.Equals(dimension.Unit, "rem", StringComparison.Ordinal)
            ? dimension.Value * 16.0
            : dimension.Value;
    }

    /// <summary>Returns the numeric font weight for a font-weight token.</summary>
    public int GetFontWeight(string path, bool composer = false)
    {
        ResolvedValue value = this.GetValue(path, dark: false, composer);
        if (value is not FontWeightValue fontWeight)
        {
            throw new InvalidOperationException($"Token '{path}' is '{value.GetType().Name}', expected FontWeightValue.");
        }

        return fontWeight.Weight;
    }

    private ColorValue GetColor(string path, bool dark, bool composer)
    {
        ResolvedValue value = this.GetValue(path, dark, composer);
        return value as ColorValue
            ?? throw new InvalidOperationException($"Token '{path}' is '{value.GetType().Name}', expected ColorValue.");
    }

    private ResolvedValue GetValue(string path, bool dark, bool composer)
    {
        ResolvedToken token = this.GetToken(path, composer);
        return dark ? token.DarkValue : token.LightValue;
    }

    private static string FormatAlpha(byte alpha) =>
        Math.Round(alpha / 255.0, 3, MidpointRounding.AwayFromZero).ToString("0.###", CultureInfo.InvariantCulture);

    private static string FormatDouble(double value) =>
        (value == 0 ? 0 : value).ToString("0.####", CultureInfo.InvariantCulture);
}
