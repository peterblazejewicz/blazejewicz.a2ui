using System;
using System.Text.Json;
using Blazejewicz.A2Ui.TokenGen;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class DesignTokenValidationTests
{
    private const string SourcePath = "design-tokens/test.tokens.json";
    private const string OverlayPath = "design-tokens/overlay.tokens.json";

    [Theory]
    [InlineData("shadow")]
    [InlineData("oklch")]
    public void ParseJson_UnsupportedType_ThrowsInvalidOperationException(string type)
    {
        string json = SingleTokenJson(type, "\"#000000\"");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("unsupported $type", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"oklch(0.6 0.2 250)\"")]
    [InlineData("\"#fff\"")]
    [InlineData("\"red\"")]
    [InlineData("\"#ffffff\\n\"")]
    public void Resolve_InvalidColorValue_ThrowsInvalidOperationException(string valueJson)
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("color", valueJson),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("has invalid value", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_DimensionAsString_ThrowsInvalidOperationException()
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("dimension", "\"8px\""),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("must be an object", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"value": 8, "unit": "em"}""")]
    [InlineData("""{"value": 8}""")]
    public void Resolve_DimensionUnsupportedOrMissingUnit_ThrowsInvalidOperationException(string valueJson)
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("dimension", valueJson),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("must specify numeric 'value' and 'unit'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_DimensionNaNLiteral_ThrowsJsonException()
    {
        string json = SingleTokenJson("dimension", """{"value": NaN, "unit": "px"}""");

        Assert.ThrowsAny<JsonException>(
            () => TokenParser.ParseJson(json, TokenDocumentRole.Base, SourcePath)
        );
    }

    [Fact]
    public void Resolve_DimensionNonFiniteNumber_ThrowsInvalidOperationException()
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("dimension", """{"value": 1e309, "unit": "px"}"""),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("value must be a finite number", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_DimensionUnexpectedProperty_ThrowsInvalidOperationException()
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("dimension", """{"value": 8, "unit": "px", "extra": true}"""),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("has unexpected property 'extra'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_FontFamilyEmptyArray_ThrowsInvalidOperationException()
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("fontFamily", "[]"),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("must contain at least one font name", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_FontFamilyBareString_ThrowsInvalidOperationException()
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("fontFamily", "\"Inter\""),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("must be a non-empty array of strings", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[\"http://example.com/font.woff2\"]")]
    [InlineData("[\"data:font/woff2;base64,AAAA\"]")]
    [InlineData("[\"Inter;color:red\"]")]
    [InlineData("[\"Inter\\\"Sans\"]")]
    [InlineData("[\"Inter\\nSans\"]")]
    public void Resolve_FontFamilyUnsafeEntry_ThrowsInvalidOperationException(string valueJson)
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("fontFamily", valueJson),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("contains disallowed characters or external font references", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"bold\"")]
    [InlineData("450")]
    [InlineData("50")]
    [InlineData("1000")]
    public void Resolve_InvalidFontWeight_ThrowsInvalidOperationException(string valueJson)
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("fontWeight", valueJson),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("must be an integer multiple of 100 between 100 and 900", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"1.5\"")]
    [InlineData("true")]
    public void Resolve_InvalidNumber_ThrowsInvalidOperationException(string valueJson)
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("number", valueJson),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("must be a finite JSON number", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_UnresolvedAlias_ThrowsInvalidOperationException()
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("color", "\"{missing.token}\""),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("references unresolved alias '{missing.token}'", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"{a.b}\\n\"")]
    [InlineData("\"{bad alias}\"")]
    public void Resolve_MalformedAlias_ThrowsInvalidOperationException(string valueJson)
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("color", valueJson),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("has malformed alias", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_SelfReferentialAliasCycle_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "$type": "color",
                    "self": {
                        "$value": "{color.self}"
                    }
                }
            }
            """;
        DesignTokenDocument document = TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("cyclic alias detected", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_TwoHopAliasCycle_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "$type": "color",
                    "a": {
                        "$value": "{color.b}"
                    },
                    "b": {
                        "$value": "{color.a}"
                    }
                }
            }
            """;
        DesignTokenDocument document = TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("cyclic alias detected", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_MultiHopAliasCycle_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "$type": "color",
                    "a": {
                        "$value": "{color.b}"
                    },
                    "b": {
                        "$value": "{color.c}"
                    },
                    "c": {
                        "$value": "{color.a}"
                    }
                }
            }
            """;
        DesignTokenDocument document = TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("cyclic alias detected", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_AliasTypeMismatch_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "spacing": {
                    "sm": {
                        "$type": "dimension",
                        "$value": {
                            "value": 8,
                            "unit": "px"
                        }
                    }
                },
                "color": {
                    "accent": {
                        "$type": "color",
                        "$value": "{spacing.sm}"
                    }
                }
            }
            """;
        DesignTokenDocument document = TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("aliases 'spacing.sm' (Dimension)", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_MissingDarkMode_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "surface": {
                        "$type": "color",
                        "$value": "#ffffff",
                        "$extensions": {
                            "a2ui.modes": {
                                "light": "#ffffff"
                            }
                        }
                    }
                }
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("must define both 'light' and 'dark'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_MissingLightMode_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "surface": {
                        "$type": "color",
                        "$value": "#000000",
                        "$extensions": {
                            "a2ui.modes": {
                                "dark": "#000000"
                            }
                        }
                    }
                }
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("must define both 'light' and 'dark'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_UnexpectedModeKey_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "surface": {
                        "$type": "color",
                        "$value": "#ffffff",
                        "$extensions": {
                            "a2ui.modes": {
                                "light": "#ffffff",
                                "dark": "#000000",
                                "highContrast": "#111111"
                            }
                        }
                    }
                }
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("unexpected mode key 'highContrast'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_ValueNotMatchingLightMode_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "surface": {
                        "$type": "color",
                        "$value": "#111111",
                        "$extensions": {
                            "a2ui.modes": {
                                "light": "#222222",
                                "dark": "#000000"
                            }
                        }
                    }
                }
            }
            """;
        DesignTokenDocument document = TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("$value must match", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_ModeAwareFontFamilyMatchingLightSequence_Succeeds()
    {
        const string Json = """
            {
                "font": {
                    "body": {
                        "$type": "fontFamily",
                        "$value": ["Inter", "sans-serif"],
                        "$extensions": {
                            "a2ui.modes": {
                                "light": ["Inter", "sans-serif"],
                                "dark": ["Georgia", "serif"]
                            }
                        }
                    }
                }
            }
            """;
        DesignTokenDocument document = TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath);

        ResolvedToken resolved = Assert.Single(TokenParser.Resolve(document, baseDocument: null));

        Assert.True(resolved.IsModeAware);
        Assert.Equal(new FontFamilyValue(["Inter", "sans-serif"]), resolved.LightValue);
        Assert.Equal(new FontFamilyValue(["Georgia", "serif"]), resolved.DarkValue);
    }

    [Fact]
    public void Resolve_ModeAwareFontFamilyMismatchedLightSequence_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "font": {
                    "body": {
                        "$type": "fontFamily",
                        "$value": ["Inter", "sans-serif"],
                        "$extensions": {
                            "a2ui.modes": {
                                "light": ["sans-serif", "Inter"],
                                "dark": ["Georgia", "serif"]
                            }
                        }
                    }
                }
            }
            """;
        DesignTokenDocument document = TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("$value must match", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_OverlayTokenMissingFromBase_ThrowsInvalidOperationException()
    {
        DesignTokenDocument baseDocument = TokenParser.ParseJson(
            """
            {
                "color": {
                    "primary": {
                        "$type": "color",
                        "$value": "#112233"
                    }
                }
            }
            """,
            TokenDocumentRole.Base,
            SourcePath
        );
        DesignTokenDocument overlayDocument = TokenParser.ParseJson(
            """
            {
                "color": {
                    "unknown": {
                        "$type": "color",
                        "$value": "#445566"
                    }
                }
            }
            """,
            TokenDocumentRole.Overlay,
            OverlayPath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(overlayDocument, baseDocument)
        );

        Assert.Contains("does not exist in base document", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_OverlayTokenTypeMismatch_ThrowsInvalidOperationException()
    {
        DesignTokenDocument baseDocument = TokenParser.ParseJson(
            """
            {
                "color": {
                    "primary": {
                        "$type": "color",
                        "$value": "#112233"
                    }
                }
            }
            """,
            TokenDocumentRole.Base,
            SourcePath
        );
        DesignTokenDocument overlayDocument = TokenParser.ParseJson(
            """
            {
                "color": {
                    "primary": {
                        "$type": "dimension",
                        "$value": {
                            "value": 4,
                            "unit": "px"
                        }
                    }
                }
            }
            """,
            TokenDocumentRole.Overlay,
            OverlayPath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(overlayDocument, baseDocument)
        );

        Assert.Contains("has type 'Dimension', expected 'Color'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_OverlayDropsModesOnModeAwareBaseToken_ThrowsInvalidOperationException()
    {
        // Arrange
        DesignTokenDocument baseDocument = TokenParser.ParseJson(
            """
            {
                "color": {
                    "surface": {
                        "$type": "color",
                        "$value": "#ffffff",
                        "$extensions": {
                            "a2ui.modes": {
                                "light": "#ffffff",
                                "dark": "#1f1f1f"
                            }
                        }
                    }
                }
            }
            """,
            TokenDocumentRole.Base,
            SourcePath
        );
        DesignTokenDocument overlayDocument = TokenParser.ParseJson(
            """
            {
                "color": {
                    "surface": {
                        "$type": "color",
                        "$value": "#fafafa"
                    }
                }
            }
            """,
            TokenDocumentRole.Overlay,
            OverlayPath
        );

        // Act
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(overlayDocument, baseDocument)
        );

        // Assert
        Assert.Contains("overrides mode-aware base token", exception.Message, StringComparison.Ordinal);
        Assert.Contains("a2ui.modes", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_DuplicateValueKey_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "primary": {
                        "$type": "color",
                        "$value": "#111111",
                        "$value": "#222222"
                    }
                }
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("duplicate property '$value'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_DuplicateGroupKey_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "primary": {
                        "$type": "color",
                        "$value": "#111111"
                    }
                },
                "color": {
                    "secondary": {
                        "$type": "color",
                        "$value": "#222222"
                    }
                }
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("duplicate property 'color'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_DuplicateModeKey_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "surface": {
                        "$type": "color",
                        "$value": "#ffffff",
                        "$extensions": {
                            "a2ui.modes": {
                                "light": "#ffffff",
                                "light": "#eeeeee",
                                "dark": "#000000"
                            }
                        }
                    }
                }
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("duplicate property 'light'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_DuplicateDimensionProperty_ThrowsInvalidOperationException()
    {
        DesignTokenDocument document = TokenParser.ParseJson(
            SingleTokenJson("dimension", """{"value": 4, "value": 8, "unit": "px"}"""),
            TokenDocumentRole.Base,
            SourcePath
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.Resolve(document, baseDocument: null)
        );

        Assert.Contains("duplicate property 'value'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseJson_TokenWithValueAndChildKey_ThrowsInvalidOperationException()
    {
        const string Json = """
            {
                "color": {
                    "bg": {
                        "$type": "color",
                        "$value": "#ffffff",
                        "nested": {
                            "$value": "#000000"
                        }
                    }
                }
            }
            """;

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(Json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("cannot contain both $value and child key 'nested'", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"color": {"$type": "color"}}""")]
    public void ParseJson_EmptyTokenDocument_ThrowsInvalidOperationException(string json)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("contains no token definitions", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("42")]
    [InlineData("null")]
    public void ParseJson_NonObjectRoot_ThrowsInvalidOperationException(string json)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => TokenParser.ParseJson(json, TokenDocumentRole.Base, SourcePath)
        );

        Assert.Contains("root JSON value must be an object", exception.Message, StringComparison.Ordinal);
    }

    private static string SingleTokenJson(string type, string valueJson) =>
        $$"""
        {
            "test": {
                "token": {
                    "$type": "{{type}}",
                    "$value": {{valueJson}}
                }
            }
        }
        """;
}
