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

    private static readonly ContrastPair[] s_contrastPairs =
    [
        // Fluent 2 Light (19 pairs)
        new(Fluent2Theme, LightMode, "color.fg.default", "color.bg.canvas", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.fg.default", "color.bg.surface", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.fg.default", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.fg.secondary", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.fg.muted", "color.bg.surface", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.fg.muted", "color.bg.canvas", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.fg.muted", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.brand.fg", "color.brand.bg", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.brand.fg", "color.brand.bg-hover", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.brand.text", "color.bg.surface", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.brand.text", "color.bg.canvas", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.brand.text", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.brand.text", "color.bg.subtle", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.brand.text-hover", "color.bg.subtle", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.stroke.input", "color.bg.input", NonTextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.danger.fg", "color.danger.bg", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.danger.text", "color.danger.surface", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.warning.text", "color.warning.surface", TextMinimumRatio),
        new(Fluent2Theme, LightMode, "color.info.text", "color.info.surface", TextMinimumRatio),

        // Fluent 2 Dark (21 pairs)
        new(Fluent2Theme, DarkMode, "color.fg.default", "color.bg.canvas", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.fg.default", "color.bg.surface", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.fg.default", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.fg.secondary", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.fg.muted", "color.bg.canvas", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.fg.muted", "color.bg.surface", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.fg.muted", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.fg.muted", "color.bg.subtle", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.brand.fg", "color.brand.bg", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.brand.fg", "color.brand.bg-hover", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.brand.text", "color.bg.canvas", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.brand.text", "color.bg.surface", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.brand.text", "color.bg.surface-nested", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.brand.text", "color.bg.subtle", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.brand.text-hover", "color.bg.subtle", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.stroke.input", "color.bg.input", NonTextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.danger.fg", "color.danger.bg", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.danger.text", "color.danger.surface", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.danger.border", "color.bg.surface", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.warning.text", "color.warning.surface", TextMinimumRatio),
        new(Fluent2Theme, DarkMode, "color.info.text", "color.info.surface", TextMinimumRatio),

        // Composer Light (3 pairs)
        new(ComposerTheme, LightMode, "color.fg.default", "color.bg.surface-nested", TextMinimumRatio),
        new(ComposerTheme, LightMode, "color.fg.muted", "color.bg.surface-nested", TextMinimumRatio),
        new(ComposerTheme, LightMode, "color.brand.text", "color.bg.surface-nested", TextMinimumRatio),

        // Composer Dark (3 pairs)
        new(ComposerTheme, DarkMode, "color.fg.default", "color.bg.surface-nested", TextMinimumRatio),
        new(ComposerTheme, DarkMode, "color.fg.muted", "color.bg.surface-nested", TextMinimumRatio),
        new(ComposerTheme, DarkMode, "color.brand.text", "color.bg.surface-nested", TextMinimumRatio),
    ];

    public static TheoryData<string, string, string, string, double> GetContrastPairs()
    {
        TheoryData<string, string, string, string, double> data = new();
        foreach (ContrastPair pair in s_contrastPairs)
        {
            data.Add(pair.Theme, pair.Mode, pair.ForegroundToken, pair.BackgroundToken, pair.MinimumRatio);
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
        Assert.Equal(46, s_contrastPairs.Length);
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
        string Theme,
        string Mode,
        string ForegroundToken,
        string BackgroundToken,
        double MinimumRatio
    );
}
