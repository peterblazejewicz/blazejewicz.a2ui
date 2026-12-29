using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.VisualShowcase;
using Blazejewicz.A2Ui.TestHelpers;
using Blazejewicz.A2Ui.TokenGen;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class DesignTokenTestHelperTests
{
    [Fact]
    public void Default_ResolvesBaseAndComposerTokens_AcrossModesAndFormats()
    {
        // Arrange
        DesignTokenTestHelper helper = DesignTokenTestHelper.Default;

        // Act
        string baseLightHex = helper.GetHexRgb("color.bg.surface");
        string baseDarkHex = helper.GetHexRgb("color.bg.surface", dark: true);
        string composerDarkCanvasHex = helper.GetHexRgb("color.bg.canvas", dark: true, composer: true);
        string baseBrandCssRgb = helper.GetCssRgb("color.brand.bg");
        string baseBrandCssValue = helper.GetCssValue("color.brand.bg");
        string shadowArgb = helper.GetHexArgb("color.shadow.card");
        double cardPaddingPx = helper.GetDimensionPx("control.card.padding");
        double composerCardPaddingPx = helper.GetDimensionPx("control.card.padding", composer: true);
        double fontSizePx = helper.GetDimensionPx("font.size.m");
        int baseButtonWeight = helper.GetFontWeight("font.weight.button");
        int composerButtonWeight = helper.GetFontWeight("font.weight.button", composer: true);

        // Assert
        Assert.Matches("^#[0-9A-F]{6}$", baseLightHex);
        Assert.Matches("^#[0-9A-F]{6}$", baseDarkHex);
        Assert.NotEqual(baseLightHex, baseDarkHex);
        Assert.Matches("^#[0-9A-F]{6}$", composerDarkCanvasHex);
        Assert.StartsWith("rgb(", baseBrandCssRgb, StringComparison.Ordinal);
        Assert.Matches("^#[0-9a-f]{6}$", baseBrandCssValue);
        Assert.Matches("^#[0-9A-F]{8}$", shadowArgb);
        Assert.True(composerCardPaddingPx > cardPaddingPx);
        Assert.True(fontSizePx > 0);
        Assert.True(baseButtonWeight >= 400);
        Assert.True(composerButtonWeight >= 400);
    }

    [Fact]
    public void DesignTokenTestHelper_FormatsSyntheticEdgeBranches()
    {
        // Arrange
        string tempRoot = Path.Combine(Path.GetTempPath(), $"a2ui-tokentest-{Guid.NewGuid():N}");
        string tokensDir = Path.Combine(tempRoot, "tokens");
        Directory.CreateDirectory(tokensDir);
        try
        {
            File.WriteAllText(
                Path.Combine(tokensDir, "fluent2.tokens.json"),
                """
                {
                  "color": {
                    "opaque": {
                      "$type": "color",
                      "$value": "#0f6cbd",
                      "$extensions": {
                        "a2ui.modes": { "light": "#0f6cbd", "dark": "#62abf5" }
                      }
                    },
                    "translucent": {
                      "$type": "color",
                      "$value": "#11223380",
                      "$extensions": {
                        "a2ui.modes": { "light": "#11223380", "dark": "#44556640" }
                      }
                    },
                    "clear": { "$type": "color", "$value": "#00000000" }
                  },
                  "space": {
                    "rem": { "$type": "dimension", "$value": { "value": 1.5, "unit": "rem" } },
                    "px": { "$type": "dimension", "$value": { "value": 12, "unit": "px" } }
                  },
                  "font": {
                    "family": { "$type": "fontFamily", "$value": ["Segoe UI", "sans-serif"] },
                    "weight": { "$type": "fontWeight", "$value": 600 },
                    "ratio": { "$type": "number", "$value": 1.25 }
                  }
                }
                """
            );
            File.WriteAllText(
                Path.Combine(tokensDir, "composer.tokens.json"),
                """
                {
                  "color": {
                    "opaque": {
                      "$type": "color",
                      "$value": "#aa5500",
                      "$extensions": {
                        "a2ui.modes": { "light": "#aa5500", "dark": "#ffbb66" }
                      }
                    }
                  },
                  "font": {
                    "weight": { "$type": "fontWeight", "$value": 500 }
                  }
                }
                """
            );

            // Act
            var helper = new DesignTokenTestHelper(tempRoot);

            // Assert — base vs composer across light & dark modes
            Assert.Equal("#0F6CBD", helper.GetHexRgb("color.opaque"));
            Assert.Equal("#62ABF5", helper.GetHexRgb("color.opaque", dark: true));
            Assert.Equal("#AA5500", helper.GetHexRgb("color.opaque", composer: true));
            Assert.Equal("#FFBB66", helper.GetHexRgb("color.opaque", dark: true, composer: true));

            Assert.Throws<InvalidOperationException>(() => helper.GetHexRgb("color.translucent"));
            Assert.Equal("#FF0F6CBD", helper.GetHexArgb("color.opaque"));
            Assert.Equal("#80112233", helper.GetHexArgb("color.translucent"));
            Assert.Equal("#40445566", helper.GetHexArgb("color.translucent", dark: true));

            Assert.Equal("rgb(15, 108, 189)", helper.GetCssRgb("color.opaque"));
            Assert.Equal("rgb(98, 171, 245)", helper.GetCssRgb("color.opaque", dark: true));
            Assert.Equal("rgb(255, 187, 102)", helper.GetCssRgb("color.opaque", dark: true, composer: true));
            Assert.Equal("rgba(17, 34, 51, 0.502)", helper.GetCssRgb("color.translucent"));
            Assert.Equal("rgba(68, 85, 102, 0.251)", helper.GetCssRgb("color.translucent", dark: true));

            Assert.Equal("transparent", helper.GetCssValue("color.clear"));
            Assert.Equal("rgb(17 34 51 / 0.502)", helper.GetCssValue("color.translucent"));
            Assert.Equal("rgb(68 85 102 / 0.251)", helper.GetCssValue("color.translucent", dark: true));
            Assert.Equal("#0f6cbd", helper.GetCssValue("color.opaque"));
            Assert.Equal("#ffbb66", helper.GetCssValue("color.opaque", dark: true, composer: true));

            Assert.Equal(24.0, helper.GetDimensionPx("space.rem"));
            Assert.Equal(12.0, helper.GetDimensionPx("space.px"));
            Assert.Equal("1.5rem", helper.GetCssValue("space.rem"));
            Assert.Equal("12px", helper.GetCssValue("space.px"));

            Assert.Equal("\"Segoe UI\", sans-serif", helper.GetCssValue("font.family"));
            Assert.Equal(600, helper.GetFontWeight("font.weight"));
            Assert.Equal(500, helper.GetFontWeight("font.weight", composer: true));
            Assert.Equal("600", helper.GetCssValue("font.weight"));
            Assert.Equal("500", helper.GetCssValue("font.weight", composer: true));
            Assert.Equal("1.25", helper.GetCssValue("font.ratio"));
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
    public void GetToken_FallsBackToBase_WhenComposerDoesNotOverridePath()
    {
        // Arrange
        DesignTokenTestHelper helper = DesignTokenTestHelper.Default;

        // Act
        ResolvedToken baseToken = helper.GetToken("space.l");
        ResolvedToken composerToken = helper.GetToken("space.l", composer: true);

        // Assert
        Assert.Equal(baseToken, composerToken);
        Assert.Equal(helper.GetDimensionPx("space.l"), helper.GetDimensionPx("space.l", composer: true));
    }

    [Fact]
    public void GetToken_ThrowsKeyNotFound_ForUnknownPath()
    {
        // Arrange
        DesignTokenTestHelper helper = DesignTokenTestHelper.Default;

        // Act & Assert
        Assert.Throws<KeyNotFoundException>(() => helper.GetToken("does.not.exist"));
    }

    [Fact]
    public void ThemeShowcaseMatrix_CreateScenarios_ReturnsTenValidV10Payloads()
    {
        // Arrange & Act
        IReadOnlyList<ThemeShowcaseScenario> scenarios = ThemeShowcaseMatrix.CreateScenarios();

        // Assert
        Assert.Equal(
            [
                "kitchen-sink",
                "nested-cards",
                "button-variants",
                "validation-callouts",
                "forms",
                "icons-dark",
                "media-variants",
                "markdown",
                "tabs-layout-dividers",
                "disabled-controls",
            ],
            scenarios.Select(static s => s.ScenarioId)
        );
        Assert.Equal(1024, ThemeShowcaseMatrix.ViewportWidth);
        Assert.Equal(900, ThemeShowcaseMatrix.ViewportHeight);

        var surfaces = new Dictionary<string, Surface>(StringComparer.Ordinal);
        foreach (ThemeShowcaseScenario scenario in scenarios)
        {
            Assert.NotEmpty(scenario.Messages);
            var manager = new SurfaceManager();
            foreach (string message in scenario.Messages)
            {
                manager.Process(message);
            }

            Surface surface = Assert.Single(manager.GetSurfaces());
            Assert.NotEmpty(surface.GetRootComponents());
            surfaces[scenario.ScenarioId] = surface;
        }

        Assert.Equal(3, surfaces["nested-cards"].Components.Values.OfType<CardComponent>().Count());

        var buttonVariants = surfaces["button-variants"].Components.Values
            .OfType<ButtonComponent>()
            .Select(static b => b.Variant ?? "default")
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(
            new HashSet<string>(["default", "primary", "borderless"], StringComparer.Ordinal),
            buttonVariants
        );

        Surface validationSurface = surfaces["validation-callouts"];
        var evalSession = new SurfaceEvaluationSession(validationSurface, functionRegistry: null);
        var severities = validationSurface.Components.Values
            .OfType<TextFieldComponent>()
            .SelectMany(tf => CheckEvaluator.EvaluateAll(tf, evalSession))
            .Where(static r => !r.IsValid)
            .Select(static r => r.Severity)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(
            new HashSet<string>(["error", "warning", "info"], StringComparer.Ordinal),
            severities
        );
    }

    [Fact]
    public void ThemeShowcaseMatrix_BuildNames_UsesCanonicalLowercaseFormat()
    {
        // Act
        string key = ThemeShowcaseMatrix.BuildScenarioKey("Avalonia", "Fluent2", "Composer", "Dark", "validation-callouts");
        string fileName = ThemeShowcaseMatrix.BuildFileName("Blazor", "web", "fluent2", "light", "kitchen-sink");

        // Assert
        Assert.Equal("avalonia-fluent2-composer-dark-validation-callouts", key);
        Assert.Equal("blazor-web-fluent2-light-kitchen-sink.png", fileName);
    }
}
