using System;
using System.Collections.Generic;
using System.IO;
using Blazejewicz.A2Ui.TokenGen;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class DesignTokenContrastTests
{
    private const string Fluent2Theme = "Fluent 2";
    private const string ComposerTheme = "Composer";
    private const string LightMode = "light";
    private const string DarkMode = "dark";
    private const double TextMinimumRatio = 4.5;
    private const double NonTextMinimumRatio = 3.0;

    private static readonly (Dictionary<string, ResolvedToken> Fluent2, Dictionary<string, ResolvedToken> Composer) s_themeTokens = LoadThemeTokens();

    private static readonly string[] s_themes = [Fluent2Theme, ComposerTheme];

    private static readonly ContrastPair[] s_contrastPairTemplates =
    [
        // Light (19 pairs)
        new(LightMode, "color.fg.default", "color.bg.canvas", TextMinimumRatio),
        new(LightMode, "color.fg.default", "color.bg.surface", TextMinimumRatio),
        new(LightMode, "color.fg.default", "color.bg.surface-nested", TextMinimumRatio),
        new(LightMode, "color.fg.secondary", "color.bg.surface-nested", TextMinimumRatio),
        new(LightMode, "color.fg.muted", "color.bg.surface", TextMinimumRatio),
        new(LightMode, "color.fg.muted", "color.bg.canvas", TextMinimumRatio),
        new(LightMode, "color.fg.muted", "color.bg.surface-nested", TextMinimumRatio),
        new(LightMode, "color.brand.fg", "color.brand.bg", TextMinimumRatio),
        new(LightMode, "color.brand.fg", "color.brand.bg-hover", TextMinimumRatio),
        new(LightMode, "color.brand.text", "color.bg.surface", TextMinimumRatio),
        new(LightMode, "color.brand.text", "color.bg.canvas", TextMinimumRatio),
        new(LightMode, "color.brand.text", "color.bg.surface-nested", TextMinimumRatio),
        new(LightMode, "color.brand.text", "color.bg.subtle", TextMinimumRatio),
        new(LightMode, "color.brand.text-hover", "color.bg.subtle", TextMinimumRatio),
        new(LightMode, "color.stroke.input", "color.bg.input", NonTextMinimumRatio),
        new(LightMode, "color.danger.fg", "color.danger.bg", TextMinimumRatio),
        new(LightMode, "color.danger.text", "color.danger.surface", TextMinimumRatio),
        new(LightMode, "color.warning.text", "color.warning.surface", TextMinimumRatio),
        new(LightMode, "color.info.text", "color.info.surface", TextMinimumRatio),

        // Dark (21 pairs)
        new(DarkMode, "color.fg.default", "color.bg.canvas", TextMinimumRatio),
        new(DarkMode, "color.fg.default", "color.bg.surface", TextMinimumRatio),
        new(DarkMode, "color.fg.default", "color.bg.surface-nested", TextMinimumRatio),
        new(DarkMode, "color.fg.secondary", "color.bg.surface-nested", TextMinimumRatio),
        new(DarkMode, "color.fg.muted", "color.bg.canvas", TextMinimumRatio),
        new(DarkMode, "color.fg.muted", "color.bg.surface", TextMinimumRatio),
        new(DarkMode, "color.fg.muted", "color.bg.surface-nested", TextMinimumRatio),
        new(DarkMode, "color.fg.muted", "color.bg.subtle", TextMinimumRatio),
        new(DarkMode, "color.brand.fg", "color.brand.bg", TextMinimumRatio),
        new(DarkMode, "color.brand.fg", "color.brand.bg-hover", TextMinimumRatio),
        new(DarkMode, "color.brand.text", "color.bg.canvas", TextMinimumRatio),
        new(DarkMode, "color.brand.text", "color.bg.surface", TextMinimumRatio),
        new(DarkMode, "color.brand.text", "color.bg.surface-nested", TextMinimumRatio),
        new(DarkMode, "color.brand.text", "color.bg.subtle", TextMinimumRatio),
        new(DarkMode, "color.brand.text-hover", "color.bg.subtle", TextMinimumRatio),
        new(DarkMode, "color.stroke.input", "color.bg.input", NonTextMinimumRatio),
        new(DarkMode, "color.danger.fg", "color.danger.bg", TextMinimumRatio),
        new(DarkMode, "color.danger.text", "color.danger.surface", TextMinimumRatio),
        new(DarkMode, "color.danger.border", "color.bg.surface", TextMinimumRatio),
        new(DarkMode, "color.warning.text", "color.warning.surface", TextMinimumRatio),
        new(DarkMode, "color.info.text", "color.info.surface", TextMinimumRatio),
    ];

    public static TheoryData<string, string, string, string, double> GetContrastPairs()
    {
        TheoryData<string, string, string, string, double> data = new();
        foreach (string theme in s_themes)
        {
            foreach (ContrastPair pair in s_contrastPairTemplates)
            {
                data.Add(theme, pair.Mode, pair.ForegroundToken, pair.BackgroundToken, pair.MinimumRatio);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(GetContrastPairs))]
    public void ColorPair_MeetsWcag22AaContrast(
        string theme,
        string mode,
        string foregroundToken,
        string backgroundToken,
        double minimumRatio
    )
    {
        ColorValue foreground = GetColor(theme, mode, foregroundToken);
        ColorValue background = GetColor(theme, mode, backgroundToken);

        Assert.Equal(byte.MaxValue, foreground.Alpha);
        Assert.Equal(byte.MaxValue, background.Alpha);

        double ratio = ComputeContrastRatio(foreground, background);
        Assert.True(
            ratio >= minimumRatio,
            $"WCAG 2.2 AA contrast failure for theme '{theme}' ({mode}): '{foregroundToken}' on '{backgroundToken}' has ratio {ratio:F2}:1, required >= {minimumRatio:F1}:1.");
    }

    [Fact]
    public void ContrastMatrix_ContainsAllExpectedPairs()
    {
        Assert.Equal(40, s_contrastPairTemplates.Length);
        Assert.Equal(80, s_themes.Length * s_contrastPairTemplates.Length);
    }

    private static (Dictionary<string, ResolvedToken> Fluent2, Dictionary<string, ResolvedToken> Composer) LoadThemeTokens()
    {
        string repoRoot = Program.FindRepoRoot()
            ?? throw new InvalidOperationException("Could not locate repository root containing A2Ui.slnx.");
        string fluent2Path = Path.Combine(repoRoot, "tokens", "fluent2.tokens.json");
        string composerPath = Path.Combine(repoRoot, "tokens", "composer.tokens.json");

        DesignTokenDocument fluent2Doc = TokenParser.ParseFile(fluent2Path, TokenDocumentRole.Base, "tokens/fluent2.tokens.json");
        DesignTokenDocument composerDoc = TokenParser.ParseFile(composerPath, TokenDocumentRole.Overlay, "tokens/composer.tokens.json");

        IReadOnlyList<ResolvedToken> fluent2Resolved = TokenParser.Resolve(fluent2Doc, baseDocument: null);
        IReadOnlyList<ResolvedToken> composerResolved = TokenParser.Resolve(composerDoc, fluent2Doc);

        Dictionary<string, ResolvedToken> fluent2Map = new(fluent2Resolved.Count, StringComparer.Ordinal);
        foreach (ResolvedToken token in fluent2Resolved)
        {
            fluent2Map[token.Path] = token;
        }

        // Start from the base theme map so unoverridden tokens fall back to Fluent 2.
        Dictionary<string, ResolvedToken> composerMap = new(fluent2Map, StringComparer.Ordinal);
        foreach (ResolvedToken token in composerResolved)
        {
            composerMap[token.Path] = token;
        }

        return (fluent2Map, composerMap);
    }

    private static ColorValue GetColor(string theme, string mode, string tokenPath)
    {
        Dictionary<string, ResolvedToken> tokens = theme switch
        {
            Fluent2Theme => s_themeTokens.Fluent2,
            ComposerTheme => s_themeTokens.Composer,
            _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, "Unknown token theme."),
        };

        if (!tokens.TryGetValue(tokenPath, out ResolvedToken? token))
        {
            throw new InvalidOperationException($"Token '{tokenPath}' was not found in theme '{theme}'.");
        }

        return Assert.IsType<ColorValue>(mode switch
        {
            LightMode => token.LightValue,
            DarkMode => token.DarkValue,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown color mode."),
        });
    }

    private static double ComputeContrastRatio(ColorValue foreground, ColorValue background)
    {
        double foregroundLuminance = ComputeRelativeLuminance(foreground);
        double backgroundLuminance = ComputeRelativeLuminance(background);
        double lighter = Math.Max(foregroundLuminance, backgroundLuminance);
        double darker = Math.Min(foregroundLuminance, backgroundLuminance);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double ComputeRelativeLuminance(ColorValue color)
    {
        double red = LinearizeChannel(color.Red);
        double green = LinearizeChannel(color.Green);
        double blue = LinearizeChannel(color.Blue);
        return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
    }

    private static double LinearizeChannel(byte channel)
    {
        double c = channel / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private sealed record ContrastPair(
        string Mode,
        string ForegroundToken,
        string BackgroundToken,
        double MinimumRatio
    );
}
