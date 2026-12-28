using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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
    public void ParseAndResolve_CanonicalTokenSources_Produces74BaseTokensAndComposerOverlay()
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
        Assert.Equal(74, baseTokens.Count);
        Assert.Equal(35, baseTokens.Count(t => t.Type == TokenType.Color));
        Assert.Equal(39, baseTokens.Count(t => t.Type != TokenType.Color));
        Assert.NotEmpty(overlayTokens);

        ResolvedToken buttonWeight = Assert.Single(baseTokens, t => t.Path == "font.weight.button");
        Assert.Equal("600", Assert.IsType<FontWeightValue>(buttonWeight.LightValue).Weight.ToString(CultureInfo.InvariantCulture));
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
        Assert.Contains("--a2ui-color-overlay-backdrop: rgb(0 0 0 / 0.4);", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-surface-nested: #f0f0f0;", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-bg-surface-nested: #333333;", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-control-divider-spacing: 12px;", blazorTokensCss, StringComparison.Ordinal);

        string composerCss = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Blazor/wwwroot/css/a2ui-composer.css").Content);
        Assert.Contains("@layer a2ui.base, a2ui.composer;", composerCss, StringComparison.Ordinal);
        Assert.Contains("@layer a2ui.composer {", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-color-stroke-card: transparent;", composerCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-control-divider-spacing: 0px;", composerCss, StringComparison.Ordinal);

        string avaloniaTokens = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Avalonia/Themes/A2UiTokens.axaml").Content);
        int lightStart = avaloniaTokens.IndexOf("x:Key=\"Light\"", StringComparison.Ordinal);
        int darkStart = avaloniaTokens.IndexOf("x:Key=\"Dark\"", StringComparison.Ordinal);
        Assert.True(lightStart > 0 && darkStart > lightStart);
        Assert.Contains("<SolidColorBrush x:Key=\"A2UiColorOverlayBackdropBrush\" Color=\"#66000000\" />", avaloniaTokens[lightStart..darkStart], StringComparison.Ordinal);
        Assert.Contains("<SolidColorBrush x:Key=\"A2UiColorOverlayBackdropBrush\" Color=\"#B3000000\" />", avaloniaTokens[darkStart..], StringComparison.Ordinal);
        Assert.Contains("<x:Double x:Key=\"A2UiFontSize2Xl\">28</x:Double>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<CornerRadius x:Key=\"A2UiRadiusCard\">8</CornerRadius>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<Thickness x:Key=\"A2UiStrokeWidthCard\">1</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<Thickness x:Key=\"A2UiControlCardPadding\">16</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<Thickness x:Key=\"A2UiControlButtonPadding\">16,8</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<Thickness x:Key=\"A2UiControlInputPadding\">10,8</Thickness>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<x:Double x:Key=\"A2UiControlDividerSpacing\">12</x:Double>", avaloniaTokens, StringComparison.Ordinal);
        Assert.Contains("<FontWeight x:Key=\"A2UiFontWeightButton\">SemiBold</FontWeight>", avaloniaTokens, StringComparison.Ordinal);

        string avaloniaComposer = Encoding.UTF8.GetString(artifacts.Single(a => a.RelativePath == "src/A2Ui.Avalonia/Themes/A2UiComposerTokens.axaml").Content);
        Assert.Contains("<SolidColorBrush x:Key=\"A2UiColorStrokeCardBrush\" Color=\"Transparent\" />", avaloniaComposer, StringComparison.Ordinal);
        Assert.Contains("<Thickness x:Key=\"A2UiControlButtonPadding\">18,10</Thickness>", avaloniaComposer, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiControlInputPadding", avaloniaComposer, StringComparison.Ordinal);
        Assert.Contains("<x:Double x:Key=\"A2UiControlDividerSpacing\">0</x:Double>", avaloniaComposer, StringComparison.Ordinal);

        // Unitless CSS line-height multipliers are omitted from Avalonia XAML (CSS-only).
        Assert.DoesNotContain("A2UiFontLineHeightHeading", avaloniaTokens, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiFontLineHeightBody", avaloniaTokens, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiFontLineHeightHeading", avaloniaComposer, StringComparison.Ordinal);
        Assert.DoesNotContain("A2UiFontLineHeightBody", avaloniaComposer, StringComparison.Ordinal);
        Assert.Contains("--a2ui-font-line-height-heading:", blazorTokensCss, StringComparison.Ordinal);
        Assert.Contains("--a2ui-font-line-height-body:", blazorTokensCss, StringComparison.Ordinal);
        var cssPropRegex = new Regex("(--a2ui-[a-z0-9-]+):", RegexOptions.CultureInvariant);
        var avaloniaKeyRegex = new Regex(@"x:Key=""(A2Ui[A-Za-z0-9]+)""", RegexOptions.CultureInvariant);
        Assert.Equal(74, cssPropRegex.Matches(blazorTokensCss).Select(static m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(70, avaloniaKeyRegex.Matches(avaloniaTokens).Select(static m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(44, avaloniaKeyRegex.Matches(avaloniaComposer).Select(static m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).Count());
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
}
