using System.Globalization;
using System.Text;

namespace Blazejewicz.A2Ui.TokenGen;

/// <summary>
/// Emits deterministic UTF-8 (no BOM) LF-terminated Blazor CSS and Avalonia AXAML token artifacts.
/// </summary>
public static class TokenEmitters
{
    private const string BlazorLayerOrder = "@layer a2ui.base, a2ui.composer;";
    private const string BlazorTokensPath = "src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css";
    private const string BlazorComposerPath = "src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css";
    private const string AvaloniaTokensPath = "src/A2Ui.Avalonia/Themes/A2UiTokens.axaml";
    private const string AvaloniaComposerPath = "src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml";

    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    // Unitless CSS line-height multipliers are unsafe as Avalonia DIPs; Avalonia relies on native NaN (Auto).
    private static readonly HashSet<string> s_avaloniaOmittedPaths = new(StringComparer.Ordinal)
    {
        "font.lineHeight.heading",
        "font.lineHeight.body",
    };

    private static readonly (string Prefix, string CompositeKey)[] s_compositePaddingPairs =
    [
        ("control.button", "A2UiControlButtonPadding"),
        ("control.input", "A2UiControlInputPadding"),
    ];

    /// <summary>Generates all four theme token artifacts in memory.</summary>
    /// <param name="baseTokens">Resolved Fluent 2 base tokens.</param>
    /// <param name="overlayTokens">Resolved Composer overlay tokens.</param>
    /// <returns>The four generated artifacts in deterministic order.</returns>
    public static IReadOnlyList<GeneratedArtifact> EmitAll(
        IReadOnlyList<ResolvedToken> baseTokens,
        IReadOnlyList<ResolvedToken> overlayTokens
    )
    {
        ArgumentNullException.ThrowIfNull(baseTokens);
        ArgumentNullException.ThrowIfNull(overlayTokens);

        return
        [
            new GeneratedArtifact(
                BlazorTokensPath,
                Encode(EmitCss(baseTokens, "a2ui.base", "tokens/fluent2.tokens.json"))
            ),
            new GeneratedArtifact(
                BlazorComposerPath,
                Encode(EmitCss(overlayTokens, "a2ui.composer", "tokens/composer.tokens.json"))
            ),
            new GeneratedArtifact(
                AvaloniaTokensPath,
                Encode(EmitAvalonia(baseTokens, baseTokens, "Blazejewicz.A2Ui.Avalonia.Themes.A2UiTokens", "tokens/fluent2.tokens.json"))
            ),
            new GeneratedArtifact(
                AvaloniaComposerPath,
                Encode(EmitAvalonia(overlayTokens, baseTokens, "Blazejewicz.A2Ui.Avalonia.Themes.A2UiComposerTokens", "tokens/composer.tokens.json"))
            ),
        ];
    }

    private static string EmitCss(
        IReadOnlyList<ResolvedToken> tokens,
        string layerName,
        string sourcePath
    )
    {
        StringBuilder sb = new();
        sb.Append("/* Generated from ").Append(sourcePath).Append(" by tools/A2Ui.TokenGen. Do not edit manually. */\n\n");
        sb.Append(BlazorLayerOrder).Append("\n\n");
        sb.Append("@layer ").Append(layerName).Append(" {\n");
        sb.Append("  :root,\n");
        sb.Append("  :root[data-a2ui-theme=\"light\"],\n");
        sb.Append("  :root[data-theme=\"light\"],\n");
        sb.Append("  :root.a2ui-light {\n");
        sb.Append("    color-scheme: light;\n");

        foreach (ResolvedToken token in tokens)
        {
            sb.Append("    ").Append(token.CssName).Append(": ").Append(FormatCssValue(token.LightValue)).Append(";\n");
        }

        sb.Append("  }\n");

        List<ResolvedToken> modeAware = [.. tokens.Where(t => t.IsModeAware)];
        if (modeAware.Count > 0)
        {
            sb.Append('\n');
            sb.Append("  @media (prefers-color-scheme: dark) {\n");
            sb.Append("    :root:not([data-a2ui-theme=\"light\"]):not([data-theme=\"light\"]):not(.a2ui-light) {\n");
            sb.Append("      color-scheme: dark;\n");

            foreach (ResolvedToken token in modeAware)
            {
                sb.Append("      ").Append(token.CssName).Append(": ").Append(FormatCssValue(token.DarkValue)).Append(";\n");
            }

            sb.Append("    }\n");
            sb.Append("  }\n\n");

            sb.Append("  :root[data-a2ui-theme=\"dark\"],\n");
            sb.Append("  :root[data-theme=\"dark\"],\n");
            sb.Append("  :root.dark-theme,\n");
            sb.Append("  :root.a2ui-dark {\n");
            sb.Append("    color-scheme: dark;\n");

            foreach (ResolvedToken token in modeAware)
            {
                sb.Append("    ").Append(token.CssName).Append(": ").Append(FormatCssValue(token.DarkValue)).Append(";\n");
            }

            sb.Append("  }\n");
        }

        sb.Append("}\n");
        return sb.ToString();
    }

    private static string EmitAvalonia(
        IReadOnlyList<ResolvedToken> tokens,
        IReadOnlyList<ResolvedToken> baseTokens,
        string xClass,
        string sourcePath
    )
    {
        Dictionary<string, ResolvedToken> tokenMap = tokens.ToDictionary(t => t.Path, StringComparer.Ordinal);
        Dictionary<string, ResolvedToken> baseMap = ReferenceEquals(tokens, baseTokens)
            ? tokenMap
            : baseTokens.ToDictionary(t => t.Path, StringComparer.Ordinal);
        HashSet<string> compositeAxes = new(StringComparer.Ordinal);
        foreach ((string prefix, _) in s_compositePaddingPairs)
        {
            compositeAxes.Add($"{prefix}.padding-x");
            compositeAxes.Add($"{prefix}.padding-y");
        }

        StringBuilder sb = new();
        sb.Append("<!-- Generated from ").Append(sourcePath).Append(" by tools/A2Ui.TokenGen. Do not edit manually. -->\n");
        sb.Append("<ResourceDictionary xmlns=\"https://github.com/avaloniaui\"\n");
        sb.Append("                    xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"\n");
        sb.Append("                    x:Class=\"").Append(xClass).Append("\">\n");

        List<ResolvedToken> modeAware = [.. tokens.Where(t => t.IsModeAware && !s_avaloniaOmittedPaths.Contains(t.Path))];
        if (modeAware.Count > 0)
        {
            sb.Append("  <ResourceDictionary.ThemeDictionaries>\n");
            sb.Append("    <ResourceDictionary x:Key=\"Light\">\n");
            foreach (ResolvedToken token in modeAware)
            {
                sb.Append("      ").Append(FormatAvaloniaEntry(token.AvaloniaKey, token.Path, token.LightValue)).Append('\n');
            }

            sb.Append("    </ResourceDictionary>\n");
            sb.Append("    <ResourceDictionary x:Key=\"Dark\">\n");
            foreach (ResolvedToken token in modeAware)
            {
                sb.Append("      ").Append(FormatAvaloniaEntry(token.AvaloniaKey, token.Path, token.DarkValue)).Append('\n');
            }

            sb.Append("    </ResourceDictionary>\n");
            sb.Append("  </ResourceDictionary.ThemeDictionaries>\n");
        }

        List<ResolvedToken> invariants = [.. tokens.Where(t => !t.IsModeAware && !compositeAxes.Contains(t.Path) && !s_avaloniaOmittedPaths.Contains(t.Path))];
        List<(string CompositeKey, string Value)> composites = [];
        foreach ((string prefix, string compositeKey) in s_compositePaddingPairs)
        {
            string xPath = $"{prefix}.padding-x";
            string yPath = $"{prefix}.padding-y";
            bool hasOverride = tokenMap.ContainsKey(xPath) || tokenMap.ContainsKey(yPath);
            if (!hasOverride)
            {
                continue;
            }

            if (!tokenMap.TryGetValue(xPath, out ResolvedToken? tx) && !baseMap.TryGetValue(xPath, out tx))
            {
                throw new InvalidOperationException($"Composite padding '{compositeKey}' is missing base token '{xPath}'.");
            }

            if (!tokenMap.TryGetValue(yPath, out ResolvedToken? ty) && !baseMap.TryGetValue(yPath, out ty))
            {
                throw new InvalidOperationException($"Composite padding '{compositeKey}' is missing base token '{yPath}'.");
            }

            double x = ToDip((DimensionValue)tx.LightValue);
            double y = ToDip((DimensionValue)ty.LightValue);
            string formatted = x.Equals(y)
                ? FormatDouble(x)
                : $"{FormatDouble(x)},{FormatDouble(y)}";
            composites.Add((compositeKey, formatted));
        }

        if (invariants.Count > 0 || composites.Count > 0)
        {
            sb.Append('\n');
            foreach (ResolvedToken token in invariants)
            {
                sb.Append("  ").Append(FormatAvaloniaEntry(token.AvaloniaKey, token.Path, token.LightValue)).Append('\n');
            }

            foreach ((string compositeKey, string value) in composites)
            {
                sb.Append("  <Thickness x:Key=\"").Append(compositeKey).Append("\">").Append(value).Append("</Thickness>\n");
            }
        }

        sb.Append("</ResourceDictionary>\n");
        return sb.ToString();
    }

    private static string FormatCssValue(ResolvedValue value) =>
        value switch
        {
            ColorValue c when c.Alpha == 0 => "transparent",
            ColorValue c when c.Alpha == 255 => $"#{c.Red:x2}{c.Green:x2}{c.Blue:x2}",
            ColorValue c => $"rgb({c.Red} {c.Green} {c.Blue} / {FormatAlpha(c.Alpha)})",
            DimensionValue d => $"{FormatDouble(d.Value)}{d.Unit}",
            FontFamilyValue f => string.Join(", ", f.Families.Select(name => name.Contains(' ', StringComparison.Ordinal) ? $"\"{name}\"" : name)),
            FontWeightValue w => w.Weight.ToString(CultureInfo.InvariantCulture),
            NumberValue n => FormatDouble(n.Value),
            _ => throw new InvalidOperationException($"Unsupported value type '{value.GetType().Name}'."),
        };

    private static string FormatAvaloniaEntry(string key, string path, ResolvedValue value) =>
        value switch
        {
            ColorValue c when c.Alpha == 0 => $"<SolidColorBrush x:Key=\"{key}\" Color=\"Transparent\" />",
            ColorValue c when c.Alpha == 255 => $"<SolidColorBrush x:Key=\"{key}\" Color=\"#{c.Red:X2}{c.Green:X2}{c.Blue:X2}\" />",
            ColorValue c => $"<SolidColorBrush x:Key=\"{key}\" Color=\"#{c.Alpha:X2}{c.Red:X2}{c.Green:X2}{c.Blue:X2}\" />",
            DimensionValue d when string.Equals(path, "radius.pill", StringComparison.Ordinal) => $"<CornerRadius x:Key=\"{key}\">{FormatDouble(Math.Min(ToDip(d), 18))}</CornerRadius>",
            DimensionValue d when path.StartsWith("radius.", StringComparison.Ordinal) => $"<CornerRadius x:Key=\"{key}\">{FormatDouble(ToDip(d))}</CornerRadius>",
            DimensionValue d when path.StartsWith("stroke.width", StringComparison.Ordinal)
                || path.EndsWith(".padding", StringComparison.Ordinal) => $"<Thickness x:Key=\"{key}\">{FormatDouble(ToDip(d))}</Thickness>",
            DimensionValue d => $"<x:Double x:Key=\"{key}\">{FormatDouble(ToDip(d))}</x:Double>",
            FontFamilyValue f => $"<FontFamily x:Key=\"{key}\">{EscapeXml(string.Join(", ", f.Families))}</FontFamily>",
            FontWeightValue w => $"<FontWeight x:Key=\"{key}\">{ToAvaloniaFontWeight(w.Weight)}</FontWeight>",
            NumberValue n => $"<x:Double x:Key=\"{key}\">{FormatDouble(n.Value)}</x:Double>",
            _ => throw new InvalidOperationException($"Unsupported value type '{value.GetType().Name}'."),
        };

    private static double ToDip(DimensionValue dimension) =>
        string.Equals(dimension.Unit, "rem", StringComparison.Ordinal)
            ? dimension.Value * 16.0
            : dimension.Value;

    private static string FormatAlpha(byte alpha) =>
        Math.Round(alpha / 255.0, 3, MidpointRounding.AwayFromZero).ToString("0.###", CultureInfo.InvariantCulture);

    private static string FormatDouble(double value) =>
        (value == 0 ? 0 : value).ToString("0.####", CultureInfo.InvariantCulture);

    private static string ToAvaloniaFontWeight(int weight) =>
        weight switch
        {
            100 => "Thin",
            200 => "ExtraLight",
            300 => "Light",
            400 => "Normal",
            500 => "Medium",
            600 => "SemiBold",
            700 => "Bold",
            800 => "ExtraBold",
            900 => "Black",
            _ => throw new InvalidOperationException($"Unsupported font weight '{weight}'."),
        };

    private static string EscapeXml(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal);

    private static byte[] Encode(string text) => s_utf8NoBom.GetBytes(text);
}
