using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.TestHelpers;
using Blazejewicz.A2Ui.TokenGen;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class DesignTokenTests
{
    private static readonly string s_repoRoot = Program.FindRepoRoot()
        ?? throw new InvalidOperationException("Could not locate repository root containing A2Ui.slnx.");

    private static readonly string[] s_scannedRoots = ["src", "samples", "tests"];

    private static readonly HashSet<string> s_scannedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs",
        ".razor",
        ".axaml",
        ".xaml",
        ".css",
        ".js",
        ".html",
        ".md",
        ".json",
    };

    private static readonly string[] s_retiredV04TokenKeys =
    [
        // Retired Blazor CSS custom properties
        "--a2ui-color-background",
        "--a2ui-color-on-background",
        "--a2ui-color-surface",
        "--a2ui-color-on-surface",
        "--a2ui-color-primary",
        "--a2ui-color-primary-hover",
        "--a2ui-color-primary-light",
        "--a2ui-color-primary-dark",
        "--a2ui-color-on-primary",
        "--a2ui-color-accent-text",
        "--a2ui-color-accent-text-hover",
        "--a2ui-color-secondary",
        "--a2ui-color-secondary-light",
        "--a2ui-color-secondary-dark",
        "--a2ui-color-secondary-hover",
        "--a2ui-color-on-secondary",
        "--a2ui-color-border",
        "--a2ui-card-border",
        "--a2ui-textfield-border",
        "--a2ui-textfield-color-border-focus",
        "--a2ui-border-width",
        "--a2ui-border-radius",
        "--a2ui-card-border-radius",
        "--a2ui-button-border-radius",
        "--a2ui-textfield-border-radius",
        "--a2ui-modal-border-radius",
        "--a2ui-color-input",
        "--a2ui-color-on-input",
        "--a2ui-color-error",
        "--a2ui-color-error-hover",
        "--a2ui-color-on-error",
        "--a2ui-color-error-bg",
        "--a2ui-color-error-text",
        "--a2ui-color-warning",
        "--a2ui-color-warning-bg",
        "--a2ui-color-info",
        "--a2ui-color-info-bg",
        "--a2ui-text-caption-color",
        "--a2ui-grid-base",
        "--a2ui-spacing-xs",
        "--a2ui-spacing-s",
        "--a2ui-spacing-m",
        "--a2ui-spacing-l",
        "--a2ui-spacing-xl",
        "--a2ui-font-family",
        "--a2ui-font-family-monospace",
        "--a2ui-font-size",
        "--a2ui-line-height-headings",
        "--a2ui-line-height-body",
        "--a2ui-button-font-weight",
        "--a2ui-card-padding",
        "--a2ui-button-padding",
        "--a2ui-textfield-padding",
        "--a2ui-modal-padding",
        "--a2ui-divider-spacing",
        "--a2ui-focus-ring",
        "--a2ui-card-box-shadow",
        "--a2ui-modal-box-shadow",
        "--a2ui-modal-backdrop-bg",

        // Retired Avalonia resource keys
        "A2UiColorBackgroundBrush",
        "A2UiColorOnBackgroundBrush",
        "A2UiColorSurfaceBrush",
        "A2UiColorOnSurfaceBrush",
        "A2UiColorPrimaryBrush",
        "A2UiColorPrimaryHoverBrush",
        "A2UiColorOnPrimaryBrush",
        "A2UiColorAccentTextBrush",
        "A2UiColorSecondaryBrush",
        "A2UiColorSecondaryHoverBrush",
        "A2UiColorOnSecondaryBrush",
        "A2UiColorBorderBrush",
        "A2UiCardBorderBrush",
        "A2UiColorInputBrush",
        "A2UiColorOnInputBrush",
        "A2UiTextFieldBorderBrush",
        "A2UiTextFieldBorderFocusBrush",
        "A2UiColorErrorBrush",
        "A2UiColorErrorHoverBrush",
        "A2UiColorOnErrorBrush",
        "A2UiColorWarningBrush",
        "A2UiColorInfoBrush",
        "A2UiTextCaptionBrush",
        "A2UiMonospaceFontFamily",
        "A2UiBorderRadius",
        "A2UiBorderThickness",
        "A2UiCardCornerRadius",
        "A2UiCardBorderThickness",
        "A2UiCardPadding",
        "A2UiButtonCornerRadius",
        "A2UiButtonPadding",
        "A2UiButtonFontWeight",
        "A2UiTextFieldCornerRadius",
        "A2UiTextFieldPadding",
        "A2UiModalCornerRadius",
        "A2UiModalPadding",
    ];

    [Fact]
    public void ParseAndResolve_CanonicalTokenSources_Produces71BaseTokensAndComposerOverlay()
    {
        // Arrange
        string basePath = Path.Combine(s_repoRoot, "tokens", "fluent2.tokens.json");
        string overlayPath = Path.Combine(s_repoRoot, "tokens", "composer.tokens.json");

        // Act
        DesignTokenDocument baseDoc = TokenParser.ParseFile(basePath, TokenDocumentRole.Base, "tokens/fluent2.tokens.json");
        DesignTokenDocument overlayDoc = TokenParser.ParseFile(overlayPath, TokenDocumentRole.Overlay, "tokens/composer.tokens.json");
        IReadOnlyList<ResolvedToken> baseTokens = TokenParser.Resolve(baseDoc, baseDocument: null);
        IReadOnlyList<ResolvedToken> overlayTokens = TokenParser.Resolve(overlayDoc, baseDoc);

        // Assert
        Assert.Equal(71, baseTokens.Count);
        Assert.Equal(32, baseTokens.Count(t => t.Type == TokenType.Color));
        Assert.Equal(39, baseTokens.Count(t => t.Type != TokenType.Color));
        Assert.NotEmpty(overlayTokens);

        ResolvedToken buttonWeight = Assert.Single(baseTokens, t => t.Path == "font.weight.button");
        Assert.Equal(600, Assert.IsType<FontWeightValue>(buttonWeight.LightValue).Weight);
        Assert.Equal("A2UiFontWeightButton", buttonWeight.AvaloniaKey);
        Assert.Equal("--a2ui-font-weight-button", buttonWeight.CssName);

        ResolvedToken composerButtonWeight = Assert.Single(overlayTokens, t => t.Path == "font.weight.button");
        Assert.Equal(500, Assert.IsType<FontWeightValue>(composerButtonWeight.LightValue).Weight);

        ResolvedToken font2Xl = Assert.Single(baseTokens, t => t.Path == "font.size.2xl");
        Assert.Equal("A2UiFontSize2Xl", font2Xl.AvaloniaKey);
        Assert.Equal("--a2ui-font-size-2xl", font2Xl.CssName);

        ResolvedToken lineHeightHeading = Assert.Single(baseTokens, t => t.Path == "font.lineHeight.heading");
        Assert.Equal("--a2ui-font-line-height-heading", lineHeightHeading.CssName);
        Assert.Equal("A2UiFontLineHeightHeading", lineHeightHeading.AvaloniaKey);
    }

    [Fact]
    public void EmitArtifacts_FormatsHexAlphaSelectorsAndTypedAvaloniaResourcesCorrectly()
    {
        // Arrange
        string basePath = Path.Combine(s_repoRoot, "tokens", "fluent2.tokens.json");
        string overlayPath = Path.Combine(s_repoRoot, "tokens", "composer.tokens.json");
        DesignTokenDocument baseDoc = TokenParser.ParseFile(basePath, TokenDocumentRole.Base, "tokens/fluent2.tokens.json");
        DesignTokenDocument overlayDoc = TokenParser.ParseFile(overlayPath, TokenDocumentRole.Overlay, "tokens/composer.tokens.json");
        IReadOnlyList<ResolvedToken> baseTokens = TokenParser.Resolve(baseDoc, baseDocument: null);
        IReadOnlyList<ResolvedToken> overlayTokens = TokenParser.Resolve(overlayDoc, baseDoc);

        // Act
        IReadOnlyList<GeneratedArtifact> artifacts = TokenEmitters.EmitAll(baseTokens, overlayTokens);

        // Assert
        Assert.Equal(4, artifacts.Count);
        foreach (GeneratedArtifact artifact in artifacts)
        {
            Assert.False(
                artifact.Content.Length >= 3 && artifact.Content[0] == 0xEF && artifact.Content[1] == 0xBB && artifact.Content[2] == 0xBF,
                $"Expected UTF-8 without BOM for '{artifact.RelativePath}'."
            );
            Assert.Equal((byte)'\n', artifact.Content[^1]);
            Assert.DoesNotContain((byte)'\r', artifact.Content);
        }

        DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
        string FormatDip(double value) => (value == 0 ? 0 : value).ToString("0.####", CultureInfo.InvariantCulture);
        string FormatWeightName(int weight) => weight switch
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
            _ => throw new ArgumentOutOfRangeException(nameof(weight), weight, "Unsupported font weight."),
        };
        string FormatThicknessPair(string xPath, string yPath, bool composer = false)
        {
            double x = tokens.GetDimensionPx(xPath, composer);
            double y = tokens.GetDimensionPx(yPath, composer);
            return x.Equals(y) ? FormatDip(x) : $"{FormatDip(x)},{FormatDip(y)}";
        }
        string FormatBrush(string path, bool dark = false, bool composer = false)
        {
            string argb = tokens.GetHexArgb(path, dark, composer);
            return argb.StartsWith("#00", StringComparison.Ordinal)
                ? "Transparent"
                : argb.StartsWith("#FF", StringComparison.Ordinal)
                    ? "#" + argb[3..]
                    : argb;
        }

        string blazorTokensCss = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css").Content);
        Assert.Contains("@layer a2ui.base, a2ui.composer;", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("@layer a2ui.base {", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("color-scheme: light;", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("color-scheme: dark;", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("@media (prefers-color-scheme: dark)", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains(":root:not([data-a2ui-theme=\"light\"]):not([data-theme=\"light\"]):not(.a2ui-light)", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains(":root[data-a2ui-theme=\"dark\"],", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains(":root[data-theme=\"dark\"],", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains(":root.dark-theme,", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains(":root.a2ui-dark", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains($"--a2ui-color-overlay-backdrop: {tokens.GetCssValue("color.overlay.backdrop")};", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains($"--a2ui-color-bg-surface-nested: {tokens.GetCssValue("color.bg.surface-nested")};", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains($"--a2ui-color-bg-surface-nested: {tokens.GetCssValue("color.bg.surface-nested", dark: true)};", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains($"--a2ui-control-divider-spacing: {tokens.GetCssValue("control.divider.spacing")};", blazorTokensCss, StringComparison.Ordinal);

        string composerCss = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css").Content);
        Assert.Contains("@layer a2ui.base, a2ui.composer;", composerCss, StringComparison.Ordinal);
        Assert.Contains("@layer a2ui.composer {", composerCss, StringComparison.Ordinal);
        Assert.Contains($"--a2ui-color-stroke-card: {tokens.GetCssValue("color.stroke.card", composer: true)};", composerCss, StringComparison.Ordinal);
        Assert.Contains($"--a2ui-control-divider-spacing: {tokens.GetCssValue("control.divider.spacing", composer: true)};", composerCss, StringComparison.Ordinal);

        string avaloniaTokens = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Avalonia/Themes/A2UiTokens.axaml").Content);
        int lightStart = avaloniaTokens.IndexOf("x:Key=\"Light\"", StringComparison.Ordinal);
        int darkStart = avaloniaTokens.IndexOf("x:Key=\"Dark\"", StringComparison.Ordinal);
        Assert.True(lightStart > 0 && darkStart > lightStart);
        Assert.Contains($"<SolidColorBrush x:Key=\"A2UiColorOverlayBackdropBrush\" Color=\"{FormatBrush("color.overlay.backdrop")}\" />", avaloniaTokens[lightStart..darkStart], StringComparison.Ordinal);
        Assert.Contains($"<SolidColorBrush x:Key=\"A2UiColorOverlayBackdropBrush\" Color=\"{FormatBrush("color.overlay.backdrop", dark: true)}\" />", avaloniaTokens[darkStart..], StringComparison.Ordinal);
        Assert.Contains($"<x:Double x:Key=\"A2UiFontSize2Xl\">{FormatDip(tokens.GetDimensionPx("font.size.2xl"))}</x:Double>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains($"<CornerRadius x:Key=\"A2UiRadiusCard\">{FormatDip(tokens.GetDimensionPx("radius.card"))}</CornerRadius>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<CornerRadius x:Key=\"A2UiRadiusPill\">16</CornerRadius>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("--a2ui-radius-pill: 999px;", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains($"<Thickness x:Key=\"A2UiStrokeWidthCard\">{FormatDip(tokens.GetDimensionPx("stroke.width-card"))}</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains($"<Thickness x:Key=\"A2UiControlCardPadding\">{FormatDip(tokens.GetDimensionPx("control.card.padding"))}</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains($"<Thickness x:Key=\"A2UiControlButtonPadding\">{FormatThicknessPair("control.button.padding-x", "control.button.padding-y")}</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains($"<Thickness x:Key=\"A2UiControlInputPadding\">{FormatThicknessPair("control.input.padding-x", "control.input.padding-y")}</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains($"<x:Double x:Key=\"A2UiControlDividerSpacing\">{FormatDip(tokens.GetDimensionPx("control.divider.spacing"))}</x:Double>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains($"<FontWeight x:Key=\"A2UiFontWeightButton\">{FormatWeightName(tokens.GetFontWeight("font.weight.button"))}</FontWeight>", avaloniaTokens, StringComparison.Ordinal);

        string avaloniaComposer = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml").Content);
        Assert.Contains($"<SolidColorBrush x:Key=\"A2UiColorStrokeCardBrush\" Color=\"{FormatBrush("color.stroke.card", composer: true)}\" />", avaloniaComposer, StringComparison.Ordinal);
        Assert.Contains($"<Thickness x:Key=\"A2UiControlButtonPadding\">{FormatThicknessPair("control.button.padding-x", "control.button.padding-y", composer: true)}</Thickness>", avaloniaComposer, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiControlInputPadding", avaloniaComposer, StringComparison.Ordinal);
        Assert.Contains($"<x:Double x:Key=\"A2UiControlDividerSpacing\">{FormatDip(tokens.GetDimensionPx("control.divider.spacing", composer: true))}</x:Double>", avaloniaComposer, StringComparison.Ordinal);

        // Unitless CSS line-height multipliers are omitted from Avalonia XAML (CSS-only).
        Assert.DoesNotContain("A2UiFontLineHeightHeading", avaloniaTokens, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiFontLineHeightBody", avaloniaTokens, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiFontLineHeightHeading", avaloniaComposer, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiFontLineHeightBody", avaloniaComposer, StringComparison.Ordinal);
        Assert.Contains("--a2ui-font-line-height-heading:", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-font-line-height-body:", blazorTokensCss, StringComparison.Ordinal);
        var cssPropRegex = new Regex("(--a2ui-[a-z0-9-]+):", RegexOptions.CultureInvariant);
        var avaloniaKeyRegex = new Regex(@"x:Key=""(A2Ui[A-Za-z0-9]+)""", RegexOptions.CultureInvariant);
        Assert.Equal(71, cssPropRegex.Matches(blazorTokensCss).Select(static m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(67, avaloniaKeyRegex.Matches(avaloniaTokens).Select(static m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(41, avaloniaKeyRegex.Matches(avaloniaComposer).Select(static m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void EmitArtifacts_RemConversionAndSingleAxisAndEqualAxisCompositePadding_MatchContract()
    {
        // Arrange
        const string BaseJson = """
            {
              "control": {
                "$type": "dimension",
                "button": {
                  "padding-x": { "$value": { "value": 1, "unit": "rem" } },
                  "padding-y": { "$value": { "value": 8, "unit": "px" } }
                }
              }
            }
            """;
        const string OverlayJson = """
            {
              "control": {
                "$type": "dimension",
                "button": {
                  "padding-y": { "$value": { "value": 16, "unit": "px" } }
                }
              }
            }
            """;
        DesignTokenDocument baseDoc = TokenParser.ParseJson(BaseJson, TokenDocumentRole.Base, "base.json");
        DesignTokenDocument overlayDoc = TokenParser.ParseJson(OverlayJson, TokenDocumentRole.Overlay, "overlay.json");
        IReadOnlyList<ResolvedToken> baseTokens = TokenParser.Resolve(baseDoc, baseDocument: null);
        IReadOnlyList<ResolvedToken> overlayTokens = TokenParser.Resolve(overlayDoc, baseDoc);

        // Act
        IReadOnlyList<GeneratedArtifact> artifacts = TokenEmitters.EmitAll(baseTokens, overlayTokens);

        // Assert
        string baseCss = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css").Content);
        Assert.Contains("--a2ui-control-button-padding-x: 1rem;", baseCss, StringComparison.Ordinal);

        string baseAxaml = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Avalonia/Themes/A2UiTokens.axaml").Content);
        Assert.Contains("<Thickness x:Key=\"A2UiControlButtonPadding\">16,8</Thickness>", baseAxaml, StringComparison.Ordinal);

        string overlayAxaml = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml").Content);
        Assert.Contains("<Thickness x:Key=\"A2UiControlButtonPadding\">16</Thickness>", overlayAxaml, StringComparison.Ordinal);
    }

    [Fact]
    public void GeneratedArtifacts_CheckedInFilesMatchInMemoryGenerationByteForByte()
    {
        // Arrange & Act
        IReadOnlyList<GeneratedArtifact> artifacts = Program.GenerateFromRoot(s_repoRoot);
        List<string> drifted = Program.CheckArtifacts(s_repoRoot, artifacts);

        // Assert
        Assert.Equal(4, artifacts.Count);
        Assert.Empty(drifted);

        foreach (GeneratedArtifact artifact in artifacts)
        {
            string fullPath = Path.Combine(s_repoRoot, artifact.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            byte[] diskBytes = File.ReadAllBytes(fullPath);

            Assert.True(
                artifact.Content.AsSpan().SequenceEqual(diskBytes),
                $"Checked-in file '{artifact.RelativePath}' does not match generated bytes."
            );
            Assert.False(
                diskBytes.Length >= 3 && diskBytes[0] == 0xEF && diskBytes[1] == 0xBB && diskBytes[2] == 0xBF,
                $"Expected UTF-8 without BOM for '{artifact.RelativePath}'."
            );
            Assert.DoesNotContain((byte)'\r', diskBytes);
        }
    }

    [Fact]
    public void GenerateFromRoot_RepeatedRuns_ProduceIdenticalRawBytes()
    {
        // Act
        IReadOnlyList<GeneratedArtifact> first = Program.GenerateFromRoot(s_repoRoot);
        IReadOnlyList<GeneratedArtifact> second = Program.GenerateFromRoot(s_repoRoot);

        // Assert
        Assert.Equal(4, first.Count);
        Assert.Equal(first.Count, second.Count);

        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].RelativePath, second[i].RelativePath);
            Assert.True(
                first[i].Content.AsSpan().SequenceEqual(second[i].Content),
                $"Repeated generation produced different bytes for '{first[i].RelativePath}'."
            );
        }
    }

    [Fact]
    public void CliCheck_MatchingAndDriftedTempRepo_ReturnsExpectedExitCodes()
    {
        // Arrange
        const string TokensCssRelativePath = "src/A2Ui.Blazor/wwwroot/css/a2ui-tokens.css";
        string tempRoot = Path.Combine(Path.GetTempPath(), $"a2ui-tokengen-{Guid.NewGuid():N}");
        string tempTokensDir = Path.Combine(tempRoot, "tokens");

        try
        {
            Directory.CreateDirectory(tempTokensDir);
            File.Copy(
                Path.Combine(s_repoRoot, "tokens", "fluent2.tokens.json"),
                Path.Combine(tempTokensDir, "fluent2.tokens.json")
            );
            File.Copy(
                Path.Combine(s_repoRoot, "tokens", "composer.tokens.json"),
                Path.Combine(tempTokensDir, "composer.tokens.json")
            );

            // Act & Assert - generate and verify clean check
            int generateExit = Program.Main(["--root", tempRoot]);
            Assert.Equal(0, generateExit);

            int cleanCheckExit = Program.Main(["--check", "--root", tempRoot]);
            Assert.Equal(0, cleanCheckExit);

            // Act & Assert - mutate one byte and confirm --check fails without overwriting
            string cssPath = Path.Combine(tempRoot, TokensCssRelativePath.Replace('/', Path.DirectorySeparatorChar));
            byte[] mutatedBytes = File.ReadAllBytes(cssPath);
            Assert.NotEmpty(mutatedBytes);
            mutatedBytes[0] ^= 0x01;
            File.WriteAllBytes(cssPath, mutatedBytes);

            int driftedCheckExit = Program.Main(["--check", "--root", tempRoot]);
            byte[] diskBytesAfterCheck = File.ReadAllBytes(cssPath);

            Assert.Equal(1, driftedCheckExit);
            Assert.True(
                mutatedBytes.AsSpan().SequenceEqual(diskBytesAfterCheck),
                "Expected --check not to overwrite the drifted file on disk."
            );
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }

        // Act & Assert - invalid CLI arguments
        Assert.Equal(1, Program.Main(["--unknown"]));
        Assert.Equal(1, Program.Main(["--root"]));
    }

    [Fact]
    public void Cli_DefaultWriteMode_WritesAllArtifactsAndLeavesNoTempFiles()
    {
        // Arrange
        string tempRoot = Path.Combine(Path.GetTempPath(), $"a2ui-tokengen-atomic-{Guid.NewGuid():N}");
        string tempTokensDir = Path.Combine(tempRoot, "tokens");

        try
        {
            Directory.CreateDirectory(tempTokensDir);
            File.Copy(
                Path.Combine(s_repoRoot, "tokens", "fluent2.tokens.json"),
                Path.Combine(tempTokensDir, "fluent2.tokens.json")
            );
            File.Copy(
                Path.Combine(s_repoRoot, "tokens", "composer.tokens.json"),
                Path.Combine(tempTokensDir, "composer.tokens.json")
            );

            // Act
            int writeExit = Program.Main(["--root", tempRoot]);
            int checkExit = Program.Main(["--check", "--root", tempRoot]);
            string[] tempFiles = Directory.GetFiles(tempRoot, "*.tmp", SearchOption.AllDirectories);

            // Assert
            Assert.Equal(0, writeExit);
            Assert.Equal(0, checkExit);
            Assert.Empty(tempFiles);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void ProgramMain_CheckAndWatchTogether_ReturnsOne()
    {
        // Act
        int exitCode = Program.Main(["--check", "--watch", "--root", s_repoRoot]);

        // Assert
        Assert.Equal(1, exitCode);
    }

    [Fact]
    public async Task RunWatch_RegeneratesOnValidEdit_SurvivesMalformedJson_AndExitsZeroOnCancelAsync()
    {
        // Arrange
        string tempRoot = Path.Combine(Path.GetTempPath(), $"a2ui-tokengen-watch-{Guid.NewGuid():N}");
        string tokensDir = Path.Combine(tempRoot, "tokens");
        Directory.CreateDirectory(tokensDir);
        string basePath = Path.Combine(tokensDir, "fluent2.tokens.json");
        string composerPath = Path.Combine(tokensDir, "composer.tokens.json");
        File.Copy(Path.Combine(s_repoRoot, "tokens", "fluent2.tokens.json"), basePath);
        File.Copy(Path.Combine(s_repoRoot, "tokens", "composer.tokens.json"), composerPath);

        using var cts = new CancellationTokenSource();
        using var stdout = new LockedStringWriter();
        using var stderr = new LockedStringWriter();
        string blazorCssPath = Path.Combine(tempRoot, "src", "A2Ui.Blazor", "wwwroot", "css", "a2ui-tokens.css");
        CancellationToken testCt = TestContext.Current.CancellationToken;

        Task<int> watchTask = Task.Run(
            () => Program.RunWatch(tempRoot, cts.Token, TimeSpan.FromMilliseconds(50), stdout, stderr),
            testCt
        );
        try
        {
            // Wait for initial emit
            Assert.True(
                SpinWait.SpinUntil(() => File.Exists(blazorCssPath) && stdout.Snapshot().Contains("wrote", StringComparison.Ordinal), TimeSpan.FromSeconds(5)),
                "Initial watch emit did not complete."
            );
            string initialCss = ReadSharedText(blazorCssPath);

            // Act 1 — valid edit triggers atomic regeneration
            string originalBrandBg = DesignTokenTestHelper.Default.GetCssValue("color.brand.bg");
            string originalJson = await File.ReadAllTextAsync(basePath, testCt);
            string updatedJson = originalJson.Replace(originalBrandBg, "#0a5ca8", StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual(originalJson, updatedJson);
            await File.WriteAllTextAsync(basePath, updatedJson, testCt);
            Assert.True(
                SpinWait.SpinUntil(() => ReadSharedText(blazorCssPath).Contains("#0a5ca8", StringComparison.Ordinal), TimeSpan.FromSeconds(5)),
                "Watch mode did not regenerate after valid edit."
            );
            string lastValidCss = ReadSharedText(blazorCssPath);
            Assert.NotEqual(initialCss, lastValidCss);

            // Act 2 — malformed JSON logs error, keeps prior valid output, leaves 0 .tmp files
            await File.WriteAllTextAsync(basePath, "{ invalid json", testCt);
            Assert.True(
                SpinWait.SpinUntil(() => stderr.Snapshot().Length > 0, TimeSpan.FromSeconds(5)),
                "Watch mode did not log malformed JSON error to stderr."
            );
            Assert.Equal(lastValidCss, ReadSharedText(blazorCssPath));
            Assert.Empty(Directory.GetFiles(tempRoot, "*.tmp", SearchOption.AllDirectories));

            // Act 2b — subsequent valid edit recovers and regenerates cleanly
            string recoveredJson = originalJson.Replace(originalBrandBg, "#0b4f8c", StringComparison.OrdinalIgnoreCase);
            await File.WriteAllTextAsync(basePath, recoveredJson, testCt);
            Assert.True(
                SpinWait.SpinUntil(() => ReadSharedText(blazorCssPath).Contains("#0b4f8c", StringComparison.Ordinal), TimeSpan.FromSeconds(5)),
                "Watch mode did not recover after malformed JSON."
            );

            // Act 3 — cancel exits 0 cleanly
            await cts.CancelAsync();
            int exitCode = await watchTask.WaitAsync(TimeSpan.FromSeconds(5), testCt);
            Assert.Equal(0, exitCode);
        }
        finally
        {
            await cts.CancelAsync();
            try
            {
                await watchTask.WaitAsync(TimeSpan.FromSeconds(5), testCt);
            }
            catch (OperationCanceledException)
            {
                // Ignored during test teardown.
            }

            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void RunWatch_OutputFileIsOpen_TriesReplacementAgain()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only Windows refuses to replace a file that is open.");
        }

        // Arrange
        string tempRoot = Path.Combine(Path.GetTempPath(), $"a2ui-tokengen-open-{Guid.NewGuid():N}");
        string tokensDir = Path.Combine(tempRoot, "tokens");
        string cssDir = Path.Combine(tempRoot, "src", "A2Ui.Blazor", "wwwroot", "css");

        try
        {
            Directory.CreateDirectory(tokensDir);
            Directory.CreateDirectory(cssDir);
            File.Copy(
                Path.Combine(s_repoRoot, "tokens", "fluent2.tokens.json"),
                Path.Combine(tokensDir, "fluent2.tokens.json")
            );
            File.Copy(
                Path.Combine(s_repoRoot, "tokens", "composer.tokens.json"),
                Path.Combine(tokensDir, "composer.tokens.json")
            );

            using FileStream openCss = File.Create(Path.Combine(cssDir, "a2ui-tokens.css"));
            using var stderr = new StringWriter();

            // Each attempt writes a new temporary file before it replaces the CSS file.
            int attempts = 0;
            using var tempFileWatcher = new FileSystemWatcher(cssDir, "a2ui-tokens.css.*.tmp");
            tempFileWatcher.Created += (_, _) => Interlocked.Increment(ref attempts);
            tempFileWatcher.EnableRaisingEvents = true;

            // Act: with a cancelled token, watch mode generates once and returns.
            int exitCode = Program.RunWatch(tempRoot, new CancellationToken(canceled: true), stdout: TextWriter.Null, stderr: stderr);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.NotEmpty(stderr.ToString());
            Assert.True(
                SpinWait.SpinUntil(() => Volatile.Read(ref attempts) > 1, TimeSpan.FromSeconds(5)),
                "Watch mode did not try to replace the open file again."
            );
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void RetiredV04TokenKeys_DoNotAppearInSourceSamplesTestsOrThemingDocs()
    {
        // Arrange
        string themingDocPath = Path.Combine(s_repoRoot, "docs", "theming.md");
        Assert.True(File.Exists(themingDocPath), "Expected docs/theming.md to exist.");

        string pattern = "(?<![A-Za-z0-9_-])("
            + string.Join('|', s_retiredV04TokenKeys.OrderByDescending(static k => k.Length).Select(Regex.Escape))
            + ")(?![A-Za-z0-9_-])";
        Regex retiredKeyRegex = new(pattern, RegexOptions.CultureInvariant);

        List<string> filesToScan = [];
        foreach (string rootName in s_scannedRoots)
        {
            string rootPath = Path.Combine(s_repoRoot, rootName);
            filesToScan.AddRange(EnumerateScannedFiles(rootPath));
        }

        filesToScan.Add(themingDocPath);

        // Act
        List<string> violations = [];
        foreach (string file in filesToScan)
        {
            string relativePath = Path.GetRelativePath(s_repoRoot, file).Replace('\\', '/');
            bool isTestCSharpFile = relativePath.StartsWith("tests/", StringComparison.OrdinalIgnoreCase)
                && file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                foreach (Match match in retiredKeyRegex.Matches(line))
                {
                    if (isTestCSharpFile && IsNegativeAssertionForKey(line, match.Value))
                    {
                        continue;
                    }

                    violations.Add($"{relativePath}:{i + 1}: {match.Value}");
                }
            }
        }

        // Assert
        Assert.True(
            violations.Count == 0,
            "Retired 0.4.0 token keys must not appear in src/, samples/, tests/, or docs/theming.md:\n"
                + string.Join('\n', violations)
        );
    }

    // File.ReadAllText does not share deletion, so Windows refuses it while the watcher replaces the file.
    private static string ReadSharedText(string path)
    {
        using var reader = new StreamReader(
            File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)
        );
        return reader.ReadToEnd();
    }

    private static IEnumerable<string> EnumerateScannedFiles(string rootPath)
    {
        foreach (string file in Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories))
        {
            if (!s_scannedExtensions.Contains(Path.GetExtension(file)))
            {
                continue;
            }

            string relativePath = Path.GetRelativePath(s_repoRoot, file).Replace('\\', '/');
            if (ShouldSkipRelativePath(relativePath))
            {
                continue;
            }

            yield return file;
        }
    }

    private static bool ShouldSkipRelativePath(string relativePath)
    {
        string[] segments = relativePath.Split('/');
        foreach (string segment in segments)
        {
            if (segment.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("obj", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("node_modules", StringComparison.OrdinalIgnoreCase)
                || segment.Equals("TestResults", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return segments[^1].Equals("CHANGELOG.md", StringComparison.OrdinalIgnoreCase)
            || string.Equals(relativePath, "tests/A2Ui.Core.Tests/DesignTokenTests.cs", StringComparison.OrdinalIgnoreCase)
            || relativePath.StartsWith("docs/assessment/", StringComparison.OrdinalIgnoreCase)
            || relativePath.StartsWith("docs/ideas/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNegativeAssertionForKey(string line, string key)
    {
        string trimmed = line.TrimStart();
        return trimmed.StartsWith($"Assert.DoesNotContain(\"{key}\"", StringComparison.Ordinal);
    }

    private sealed class LockedStringWriter : StringWriter
    {
        private readonly Lock _sync = new();

        public override void Write(char value)
        {
            lock (this._sync)
            {
                base.Write(value);
            }
        }

        public override void Write(string? value)
        {
            lock (this._sync)
            {
                base.Write(value);
            }
        }

        public override void WriteLine(string? value)
        {
            lock (this._sync)
            {
                base.WriteLine(value);
            }
        }

        public string Snapshot()
        {
            lock (this._sync)
            {
                return this.ToString();
            }
        }
    }
}
