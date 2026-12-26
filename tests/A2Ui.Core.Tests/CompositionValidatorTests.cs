using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Tabs;
using Blazejewicz.A2Ui.Core.Validation;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class CompositionValidatorTests
{
    [Fact]
    public void FromJson_ValidSchema_ParsesCatalogIdAndConstraints()
    {
        const string Json = """
            {
                "catalogId": "https://example.com/catalog.json",
                "components": {
                    "AppShell": {
                        "type": "object",
                        "allowedParents": ["Surface"],
                        "allowedChildren": ["Card", "Column"]
                    },
                    "Unconstrained": {
                        "type": "object"
                    }
                }
            }
            """;

        using JsonDocument doc = JsonDocument.Parse(Json);
        CatalogSchemaDefinition schema = CatalogSchemaDefinition.FromJson(doc.RootElement);

        Assert.Equal("https://example.com/catalog.json", schema.CatalogId);
        Assert.Single(schema.Components);
        CatalogComponentConstraint constraint = schema.Components["AppShell"];
        Assert.NotNull(constraint.AllowedParents);
        Assert.Equal("Surface", Assert.Single(constraint.AllowedParents));
        Assert.NotNull(constraint.AllowedChildren);
        Assert.Equal(2, constraint.AllowedChildren.Count);
        Assert.Equal("Card", constraint.AllowedChildren[0]);
        Assert.Equal("Column", constraint.AllowedChildren[1]);
    }

    [Fact]
    public void FromJson_OmittedCatalogIdAndComponents_ReturnsEmptyDefaults()
    {
        using JsonDocument doc = JsonDocument.Parse("{}");
        CatalogSchemaDefinition schema = CatalogSchemaDefinition.FromJson(doc.RootElement);

        Assert.Equal("", schema.CatalogId);
        Assert.Empty(schema.Components);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"catalog\"")]
    [InlineData("123")]
    public void FromJson_NonObjectRoot_ThrowsValidationException(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);

        Assert.Throws<A2UiMessageValidationException>(() => CatalogSchemaDefinition.FromJson(doc.RootElement));
    }

    [Theory]
    [InlineData("""{"catalogId":null}""")]
    [InlineData("""{"catalogId":123}""")]
    [InlineData("""{"catalogId":true}""")]
    [InlineData("""{"catalogId":[]}""")]
    [InlineData("""{"catalogId":{}}""")]
    public void FromJson_NonStringCatalogId_ThrowsValidationException(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);

        A2UiMessageValidationException ex = Assert.Throws<A2UiMessageValidationException>(
            () => CatalogSchemaDefinition.FromJson(doc.RootElement)
        );
        Assert.Contains("catalogId", ex.Message);
    }

    [Theory]
    [InlineData("""{"components":null}""")]
    [InlineData("""{"components":[]}""")]
    [InlineData("""{"components":"bad"}""")]
    [InlineData("""{"components":42}""")]
    public void FromJson_NonObjectComponents_ThrowsValidationException(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);

        A2UiMessageValidationException ex = Assert.Throws<A2UiMessageValidationException>(
            () => CatalogSchemaDefinition.FromJson(doc.RootElement)
        );
        Assert.Contains("components", ex.Message);
    }

    [Theory]
    [InlineData("""{"components":{"Card":null}}""")]
    [InlineData("""{"components":{"Card":[]}}""")]
    [InlineData("""{"components":{"Card":"bad"}}""")]
    [InlineData("""{"components":{"Card":42}}""")]
    public void FromJson_NonObjectComponentDefinition_ThrowsValidationException(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);

        A2UiMessageValidationException ex = Assert.Throws<A2UiMessageValidationException>(
            () => CatalogSchemaDefinition.FromJson(doc.RootElement)
        );
        Assert.Contains("Card", ex.Message);
    }

    [Theory]
    [InlineData("""{"components":{"Card":{"allowedParents":"Surface"}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":null}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":123}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":{}}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":[123]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":[null]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":[true]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":[{}]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":[[]]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedParents":["Surface", 1]}}}""")]
    public void FromJson_InvalidAllowedParents_ThrowsValidationException(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);

        A2UiMessageValidationException ex = Assert.Throws<A2UiMessageValidationException>(
            () => CatalogSchemaDefinition.FromJson(doc.RootElement)
        );
        Assert.Contains("allowedParents", ex.Message);
    }

    [Theory]
    [InlineData("""{"components":{"Card":{"allowedChildren":"Text"}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":null}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":123}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":{}}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":[123]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":[null]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":[false]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":[{}]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":[[]]}}}""")]
    [InlineData("""{"components":{"Card":{"allowedChildren":["Text", false]}}}""")]
    public void FromJson_InvalidAllowedChildren_ThrowsValidationException(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);

        A2UiMessageValidationException ex = Assert.Throws<A2UiMessageValidationException>(
            () => CatalogSchemaDefinition.FromJson(doc.RootElement)
        );
        Assert.Contains("allowedChildren", ex.Message);
    }

    [Fact]
    public void Validate_RootWithEmptyAllowedParents_ReportsUnallowedParent()
    {
        Dictionary<string, CatalogComponentConstraint> constraints = new()
        {
            ["EmbeddedOnly"] = new() { AllowedParents = [] },
        };

        IReadOnlyList<RendererError> errors = CompositionValidator.Validate(
            "surface_1",
            [new GenericComponent { Id = "root", ComponentType = "EmbeddedOnly" }],
            constraints
        );

        RendererError error = Assert.Single(errors);
        Assert.Equal(A2UiErrorCodes.UnallowedParent, error.Code);
        Assert.Equal("surface_1", error.SurfaceId);
        Assert.Equal("/components/0", error.Path);
    }

    [Fact]
    public void Validate_RootAllowedUnderSurface_ReturnsEmpty()
    {
        Dictionary<string, CatalogComponentConstraint> constraints = new()
        {
            ["Column"] = new() { AllowedParents = ["Surface"] },
        };

        IReadOnlyList<RendererError> errors = CompositionValidator.Validate(
            "surface_1",
            [new ColumnComponent { Id = "root" }],
            constraints
        );

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_SingleChildAndStaticChildrenAndTemplate_ReportsExactPaths()
    {
        Dictionary<string, CatalogComponentConstraint> constraints = new()
        {
            ["Card"] = new() { AllowedChildren = ["Column"] },
            ["Column"] = new() { AllowedChildren = ["Text"] },
            ["Badge"] = new() { AllowedParents = ["Row"] },
        };

        A2UiComponent[] components =
        [
            new CardComponent { Id = "root", Child = "bad_single" },
            new TextComponent { Id = "bad_single" },
            new ColumnComponent { Id = "col_static", Children = ChildList.FromIds("ok_text", "bad_child") },
            new TextComponent { Id = "ok_text" },
            new GenericComponent { Id = "bad_child", ComponentType = "Badge" },
            new ColumnComponent { Id = "col_tmpl", Children = ChildList.FromTemplate("bad_tmpl", "/items") },
            new GenericComponent { Id = "bad_tmpl", ComponentType = "Badge" },
        ];

        IReadOnlyList<RendererError> errors = CompositionValidator.Validate("s1", components, constraints);

        Assert.Equal(5, errors.Count);
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/0/child");
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/2/children/1");
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedParent && e.Path == "/components/4");
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/5/children/template");
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedParent && e.Path == "/components/6");
    }

    [Fact]
    public void Validate_TabsAndModalSlots_ChecksAllEdges()
    {
        Dictionary<string, CatalogComponentConstraint> constraints = new()
        {
            ["Tabs"] = new() { AllowedChildren = ["Column"] },
            ["Modal"] = new() { AllowedChildren = ["Column"] },
        };

        A2UiComponent[] components =
        [
            new TabsComponent
            {
                Id = "tabs",
                Tabs = [new TabDefinition { Title = DynamicValue.FromString("Tab 1"), Child = "t1" }],
            },
            new ModalComponent { Id = "modal", Trigger = "trig", Content = "cont" },
            new TextComponent { Id = "t1" },
            new TextComponent { Id = "trig" },
            new TextComponent { Id = "cont" },
        ];

        IReadOnlyList<RendererError> errors = CompositionValidator.Validate("s1", components, constraints);

        Assert.Equal(3, errors.Count);
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/0/tabs/0/child");
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/1/trigger");
        Assert.Contains(errors, static e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/1/content");
    }

    [Fact]
    public void Validate_MissingChildReference_IsIgnored()
    {
        Dictionary<string, CatalogComponentConstraint> constraints = new()
        {
            ["Column"] = new() { AllowedChildren = ["Text"] },
        };

        IReadOnlyList<RendererError> errors = CompositionValidator.Validate(
            "s1",
            [new ColumnComponent { Id = "root", Children = ChildList.FromIds("missing_child") }],
            constraints
        );

        Assert.Empty(errors);
    }
}
