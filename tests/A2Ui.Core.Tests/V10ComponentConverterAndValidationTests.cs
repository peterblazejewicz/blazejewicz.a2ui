using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class V10ComponentConverterAndValidationTests
{
    private static readonly JsonSerializerOptions s_opts = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true,
    };

    [Fact]
    public void A2UiComponentConverter_DeserializesUnknownToGenericComponent()
    {
        const string Json = """
            {
                "component": "CustomGauge",
                "id": "gauge_1",
                "catalogId": "https://example.com/charts.json",
                "weight": 2.5,
                "min": 0,
                "max": 100,
                "current": 42
            }
            """;

        var comp = JsonSerializer.Deserialize<A2UiComponent>(Json, s_opts);

        Assert.NotNull(comp);
        Assert.IsType<GenericComponent>(comp);
        var gc = (GenericComponent)comp;
        Assert.Equal("CustomGauge", gc.Component);
        Assert.Equal("CustomGauge", gc.ComponentType);
        Assert.Equal("gauge_1", gc.Id);
        Assert.Equal("https://example.com/charts.json", gc.CatalogId);
        Assert.Equal(2.5, gc.Weight);
        Assert.True(gc.Properties.ContainsKey("min"));
        Assert.Equal(42, gc.Properties["current"].GetInt32());

        // Round-trip serialization
        var roundTripJson = JsonSerializer.Serialize<A2UiComponent>(gc, s_opts);
        var roundTripComp = JsonSerializer.Deserialize<A2UiComponent>(roundTripJson, s_opts);
        Assert.IsType<GenericComponent>(roundTripComp);
        var roundTripGc = (GenericComponent)roundTripComp;
        Assert.Equal("CustomGauge", roundTripGc.ComponentType);
        Assert.Equal(42, roundTripGc.Properties["current"].GetInt32());
    }

    [Fact]
    public void Uax31Validator_ValidatesIdentifier()
    {
        Assert.True(Uax31Validator.IsValidIdentifier("validName"));
        Assert.True(Uax31Validator.IsValidIdentifier("_privateVar"));
        Assert.True(Uax31Validator.IsValidIdentifier("component123"));
        Assert.True(Uax31Validator.IsValidIdentifier("日本語"));

        Assert.False(Uax31Validator.IsValidIdentifier(""));
        Assert.False(Uax31Validator.IsValidIdentifier("123num"));
        Assert.False(Uax31Validator.IsValidIdentifier("kebab-case"));
        Assert.False(Uax31Validator.IsValidIdentifier("has space"));
        Assert.False(Uax31Validator.IsValidIdentifier("dot.name"));
    }

    [Fact]
    public void Uax31Validator_RejectsSurfaceComponentName()
    {
        Uax31Validator.ValidateComponentName("Button");
        Uax31Validator.ValidateComponentName("CustomCard");

        var ex = Assert.Throws<A2UiMessageValidationException>(() => Uax31Validator.ValidateComponentName("Surface"));
        Assert.Contains("reserved", ex.Message);
    }

    [Fact]
    public void Uax31Validator_RejectsA2UiExtensionPrefix()
    {
        Uax31Validator.ValidateExtensionKey("vendor_custom");
        Uax31Validator.ValidateExtensionKey("my_ext");

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            Uax31Validator.ValidateExtensionKey("a2ui_custom")
        );
        Assert.Contains("reserved", ex.Message);

        var ex2 = Assert.Throws<A2UiMessageValidationException>(() =>
            Uax31Validator.ValidateExtensionKey("a2ui_version")
        );
        Assert.Contains("reserved", ex2.Message);
    }

    [Fact]
    public void CompositionValidator_ValidatesRootVirtualSurfaceParent()
    {
        var schema = new CatalogSchemaDefinition
        {
            CatalogId = "test",
            Components = new Dictionary<string, CatalogComponentConstraint>
            {
                ["RestrictedRoot"] = new()
                {
                    AllowedParents = ["Card"], // Doesn't include "Surface"
                },
            },
        };

        var components = new List<A2UiComponent>
        {
            new GenericComponent { ComponentType = "RestrictedRoot", Id = "root" },
        };

        var errors = CompositionValidator.Validate("surface_1", components, schema.Components);

        Assert.Single(errors);
        Assert.Equal("UNALLOWED_PARENT", errors[0].Code);
        Assert.Equal("surface_1", errors[0].SurfaceId);
        Assert.Equal("/components/0", errors[0].Path);
    }

    [Fact]
    public void CompositionValidator_ValidatesParentChildHierarchy()
    {
        var schema = new CatalogSchemaDefinition
        {
            CatalogId = "test",
            Components = new Dictionary<string, CatalogComponentConstraint>
            {
                ["Container"] = new() { AllowedParents = ["Surface"], AllowedChildren = ["ValidChild"] },
                ["InvalidChild"] = new() { AllowedParents = ["Container"] },
            },
        };

        var components = new List<A2UiComponent>
        {
            new GenericComponent
            {
                ComponentType = "Container",
                Id = "root",
                Children = ChildList.FromIds(["child_1"]),
            },
            new GenericComponent
            {
                ComponentType = "InvalidChild",
                Id = "child_1",
                Parent = "root",
            },
        };

        var errors = CompositionValidator.Validate("surface_1", components, schema.Components);

        Assert.Single(errors);
        Assert.Equal("UNALLOWED_CHILD", errors[0].Code);
        Assert.Equal("surface_1", errors[0].SurfaceId);
    }

    [Fact]
    public void A2UiComponentConverter_V10_ReadsAndWritesAtPrefixedMixins()
    {
        const string Json = """
            {
                "component": "TextField",
                "id": "email_field",
                "label": "Email",
                "value": { "@path": "/email" },
                "@catalogId": "https://example.com/custom.json",
                "@accessibility": { "label": "Email address" },
                "@metadata": { "extensions": { "vendor_tag": "primary" } },
                "@checks": [
                    {
                        "condition": { "@call": "required", "args": { "value": { "@path": "/email" } } },
                        "message": "Required"
                    }
                ]
            }
            """;

        var comp = JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V10Options);

        var tf = Assert.IsType<TextFieldComponent>(comp);
        Assert.Equal("https://example.com/custom.json", tf.CatalogId);
        Assert.NotNull(tf.Accessibility);
        Assert.NotNull(tf.Metadata?.Extensions);
        Assert.Single(tf.Checks!);
        Assert.Null(tf.ExtensionData);

        string roundTrip = JsonSerializer.Serialize<A2UiComponent>(tf, A2UiJsonUtilities.V10Options);
        using var doc = JsonDocument.Parse(roundTrip);
        var root = doc.RootElement;
        Assert.Equal("https://example.com/custom.json", root.GetProperty("@catalogId").GetString());
        Assert.True(root.TryGetProperty("@accessibility", out _));
        Assert.True(root.TryGetProperty("@metadata", out _));
        Assert.True(root.TryGetProperty("@checks", out _));
        Assert.False(root.TryGetProperty("catalogId", out _));
        Assert.False(root.TryGetProperty("accessibility", out _));
        Assert.False(root.TryGetProperty("metadata", out _));
        Assert.False(root.TryGetProperty("checks", out _));
    }

    [Fact]
    public void A2UiComponentConverter_V10_BareMixinsLandInExtensionDataAndFailValidation()
    {
        const string Json = """
            {
                "component": "Text",
                "id": "greeting",
                "text": "Hello",
                "catalogId": "https://example.com/legacy.json",
                "accessibility": { "label": "Greeting" },
                "metadata": { "extensions": { "vendor_tag": "legacy" } }
            }
            """;

        var comp = JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V10Options);

        var text = Assert.IsType<TextComponent>(comp);
        Assert.Null(text.CatalogId);
        Assert.Null(text.Accessibility);
        Assert.Null(text.Metadata);
        Assert.NotNull(text.ExtensionData);
        Assert.True(text.ExtensionData.ContainsKey("catalogId"));
        Assert.True(text.ExtensionData.ContainsKey("accessibility"));
        Assert.True(text.ExtensionData.ContainsKey("metadata"));

        var adapter = new V10VersionAdapter();
        const string EnvelopeJson = """
            {
                "version": "1.0",
                "createSurface": {
                    "surfaceId": "test_surface",
                    "catalogId": "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
                    "components": [
                        {
                            "id": "root",
                            "component": "Text",
                            "text": "Legacy bare metadata component",
                            "metadata": {
                                "extensions": {
                                    "custom_theme": { "variant": "dark" }
                                }
                            }
                        }
                    ]
                }
            }
            """;

        var ex = Assert.Throws<A2UiMessageValidationException>(() => adapter.AdaptAgentToRenderer(EnvelopeJson));
        Assert.Contains("metadata", ex.Message);
        Assert.Contains(A2UiErrorCodes.ValidationFailed, ex.Message);
    }

    [Fact]
    public void A2UiComponentConverter_V10_RejectsUnknownAtPrefixedKeyWithInvalidReservedKey()
    {
        const string Json = """
            {
                "component": "Text",
                "id": "t1",
                "text": "Hi",
                "@unknown": true
            }
            """;

        var ex = Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V10Options)
        );
        Assert.Contains(A2UiErrorCodes.InvalidReservedKey, ex.Message);
    }

    [Fact]
    public void A2UiComponentConverter_V10_RejectsSurfaceComponentName()
    {
        const string Json = """
            {
                "component": "Surface",
                "id": "root"
            }
            """;

        var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V10Options)
        );
        Assert.Contains("reserved", ex.Message);
        Assert.Contains(A2UiErrorCodes.ValidationFailed, ex.Message);
    }

    [Theory]
    [InlineData("""{ "component": "Text", "id": "t1", "text": "Hi", "@catalogId": "a", "catalogId": "b" }""")]
    [InlineData(
        """{ "component": "Text", "id": "t1", "text": "Hi", "@accessibility": { "label": "a" }, "accessibility": { "label": "b" } }"""
    )]
    [InlineData(
        """{ "component": "Text", "id": "t1", "text": "Hi", "@metadata": { "extensions": { "a": 1 } }, "metadata": { "extensions": { "b": 2 } } }"""
    )]
    [InlineData(
        """{ "component": "TextField", "id": "t1", "label": "L", "value": "", "@checks": [], "checks": [] }"""
    )]
    public void A2UiComponentConverter_V10_RejectsConflictingAtAndBareMixins(string json)
    {
        var ex = Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<A2UiComponent>(json, A2UiJsonUtilities.V10Options)
        );
        Assert.Contains("Cannot specify both", ex.Message);
    }

    [Fact]
    public void A2UiComponentConverter_V10_RejectsNullAtCatalogId()
    {
        const string Json = """
            {
                "component": "Text",
                "id": "t1",
                "text": "Hi",
                "@catalogId": null
            }
            """;

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V10Options)
        );
    }

    [Fact]
    public void A2UiComponentConverter_V09_PreservesBareMixins()
    {
        const string Json = """
            {
                "component": "TextField",
                "id": "email_field",
                "label": "Email",
                "value": { "path": "/email" },
                "catalogId": "https://example.com/v09.json",
                "accessibility": { "label": "Email address" },
                "metadata": { "extensions": { "vendor_tag": "v09" } },
                "checks": [
                    {
                        "condition": { "call": "required", "args": { "value": { "path": "/email" } } },
                        "message": "Required"
                    }
                ]
            }
            """;

        var comp = JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V09Options);

        var tf = Assert.IsType<TextFieldComponent>(comp);
        Assert.Equal("https://example.com/v09.json", tf.CatalogId);
        Assert.NotNull(tf.Accessibility);
        Assert.NotNull(tf.Metadata?.Extensions);
        Assert.Single(tf.Checks!);

        string roundTrip = JsonSerializer.Serialize<A2UiComponent>(tf, A2UiJsonUtilities.V09Options);
        using var doc = JsonDocument.Parse(roundTrip);
        var root = doc.RootElement;
        Assert.True(root.TryGetProperty("catalogId", out _));
        Assert.True(root.TryGetProperty("accessibility", out _));
        Assert.True(root.TryGetProperty("metadata", out _));
        Assert.True(root.TryGetProperty("checks", out _));
        Assert.False(root.TryGetProperty("@catalogId", out _));
        Assert.False(root.TryGetProperty("@accessibility", out _));
        Assert.False(root.TryGetProperty("@metadata", out _));
        Assert.False(root.TryGetProperty("@checks", out _));
    }

    [Theory]
    [InlineData("""{ "component": "Text", "id": "t1", "text": "Hi", "@catalogId": "a" }""")]
    [InlineData("""{ "component": "Text", "id": "t1", "text": "Hi", "@accessibility": { "label": "a" } }""")]
    [InlineData("""{ "component": "Text", "id": "t1", "text": "Hi", "@metadata": { "extensions": { "a": 1 } } }""")]
    [InlineData("""{ "component": "TextField", "id": "t1", "label": "L", "value": "", "@checks": [] }""")]
    public void A2UiComponentConverter_V09_RejectsAtPrefixedMixins(string json)
    {
        var ex = Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<A2UiComponent>(json, A2UiJsonUtilities.V09Options)
        );
        Assert.Contains("forbidden in v0.9/v0.9.1", ex.Message);
    }

    [Fact]
    public void A2UiComponentConverter_VideoPosterUrl_IsConsumedWithoutExtensionData()
    {
        const string Json = """
            {
                "component": "Video",
                "id": "video_1",
                "url": "https://example.com/clip.mp4",
                "posterUrl": "https://example.com/poster.jpg"
            }
            """;

        var comp = JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V10Options);

        var video = Assert.IsType<VideoComponent>(comp);
        var poster = Assert.IsType<DynamicValue.StringValue>(video.PosterUrl);
        Assert.Equal("https://example.com/poster.jpg", poster.Value);
        Assert.Null(video.ExtensionData);
    }

    [Fact]
    public void A2UiComponentConverter_TextFieldRows_LandsInExtensionData()
    {
        const string Json = """
            {
                "component": "TextField",
                "id": "notes_field",
                "label": "Notes",
                "value": "Hello",
                "rows": 4
            }
            """;

        var comp = JsonSerializer.Deserialize<A2UiComponent>(Json, A2UiJsonUtilities.V10Options);

        var tf = Assert.IsType<TextFieldComponent>(comp);
        Assert.NotNull(tf.ExtensionData);
        Assert.Equal(4, tf.ExtensionData["rows"].GetInt32());
    }
}
