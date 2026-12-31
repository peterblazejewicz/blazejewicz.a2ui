using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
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

    [Fact]
    public void UpdateComponents_ChildChangesTypeUnderParentOutsideTheMessage_IsRejected()
    {
        (SurfaceManager manager, Surface surface) = CreateSurface(
            new() { ["Column"] = new() { AllowedChildren = ["Text"] } }
        );
        Assert.Null(
            Update(
                manager,
                new ColumnComponent { Id = "root", Children = ChildList.FromIds("item") },
                new TextComponent { Id = "item" }
            )
        );

        RendererError? error = Update(manager, new CardComponent { Id = "item" });

        Assert.NotNull(error);
        Assert.Equal(A2UiErrorCodes.UnallowedChild, error.Code);
        Assert.Equal("/components/0/children/0", error.Path);
        Assert.IsType<TextComponent>(surface.Components["item"]);
    }

    [Fact]
    public void UpdateComponents_AfterConstraintsChange_ChecksComponentsAlreadyOnTheSurface()
    {
        (SurfaceManager manager, Surface surface) = CreateSurface(
            new() { ["Column"] = new() { AllowedChildren = ["Text"] } }
        );
        Assert.Null(
            Update(
                manager,
                new ColumnComponent { Id = "root", Children = ChildList.FromIds("item") },
                new TextComponent { Id = "item" }
            )
        );

        surface.ComponentConstraints = new Dictionary<string, CatalogComponentConstraint>
        {
            ["Column"] = new() { AllowedChildren = ["Card"] },
        };
        RendererError? error = Update(manager, new TextComponent { Id = "unrelated" });

        Assert.NotNull(error);
        Assert.Equal(A2UiErrorCodes.UnallowedChild, error.Code);
        Assert.DoesNotContain("unrelated", surface.Components.Keys);
    }

    // SurfaceManager checks only the edges that an update changes. Its decisions and errors must stay the same as
    // those of a full validation of the surface that the update would leave behind.
    [Fact]
    public void UpdateComponents_RandomUpdates_MatchFullValidation()
    {
        int accepted = 0;
        int rejected = 0;
        for (int seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            (SurfaceManager manager, Surface surface) = CreateSurface(RandomConstraints(random));
            for (int step = 0; step < 40; step++)
            {
                if (random.Next(20) == 0)
                {
                    surface.ComponentConstraints = RandomConstraints(random);
                }

                A2UiComponent[] update = RandomUpdate(random);
                var merged = new Dictionary<string, A2UiComponent>(surface.Components);
                foreach (A2UiComponent component in update)
                {
                    merged[component.Id] = component;
                }

                RendererError? expected = CompositionValidator
                    .Validate("s1", [.. merged.Values], surface.ComponentConstraints!)
                    .FirstOrDefault();

                RendererError? actual = Update(manager, update);

                string context = $"seed {seed}, step {step}";
                Assert.True(expected?.Code == actual?.Code, $"{context}: expected {expected}, got {actual}");
                Assert.True(expected?.Path == actual?.Path, $"{context}: expected {expected}, got {actual}");
                Assert.EndsWith(expected?.Message ?? "", actual?.Message ?? "");
                Assert.All(
                    update,
                    c => Assert.Equal(expected is null, ReferenceEquals(c, surface.Components.GetValueOrDefault(c.Id)))
                );

                if (expected is null)
                {
                    accepted++;
                }
                else
                {
                    rejected++;
                }
            }
        }

        Assert.True(accepted > 1000 && rejected > 1000, $"accepted={accepted}, rejected={rejected}");
    }

    private static readonly string[] s_randomTypes = ["Column", "Card", "Tabs", "Modal", "Text"];
    private static readonly string[] s_randomIds = ["root", "a", "b", "c", "d", "e"];

    private static Dictionary<string, CatalogComponentConstraint> RandomConstraints(Random random)
    {
        string[]? RandomSubset(string[] names) =>
            random.Next(2) == 0 ? null : [.. names.Where(_ => random.Next(10) < 8)];

        return s_randomTypes.ToDictionary(
            static type => type,
            _ => new CatalogComponentConstraint
            {
                AllowedParents = RandomSubset(["Surface", .. s_randomTypes]),
                AllowedChildren = RandomSubset(s_randomTypes),
            }
        );
    }

    private static A2UiComponent[] RandomUpdate(Random random)
    {
        string RandomId() => s_randomIds[random.Next(s_randomIds.Length)];

        A2UiComponent RandomComponent(string id) =>
            random.Next(6) switch
            {
                0 => new ColumnComponent { Id = id, Children = ChildList.FromIds(RandomId(), RandomId()) },
                1 => new ColumnComponent { Id = id, Children = ChildList.FromTemplate(RandomId(), "/items") },
                2 => new CardComponent { Id = id, Child = RandomId() },
                3 => new TabsComponent
                {
                    Id = id,
                    Tabs = [new TabDefinition { Title = DynamicValue.FromString("Tab"), Child = RandomId() }],
                },
                4 => new ModalComponent { Id = id, Trigger = RandomId(), Content = RandomId() },
                _ => new TextComponent { Id = id },
            };

        string[] ids = [.. s_randomIds];
        random.Shuffle(ids);
        return [.. ids.Take(random.Next(1, 4)).Select(RandomComponent)];
    }

    private static (SurfaceManager Manager, Surface Surface) CreateSurface(
        Dictionary<string, CatalogComponentConstraint> constraints
    )
    {
        var manager = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly }
        );
        manager.Process(
            new AgentToRendererMessage
            {
                Version = A2UiProtocol.Version10,
                CreateSurface = new CreateSurface { SurfaceId = "s1", CatalogId = "custom" },
            }
        );
        Surface surface = manager.GetSurface("s1")!;
        surface.ComponentConstraints = constraints;
        return (manager, surface);
    }

    // Returns the composition error that the update caused, if any.
    private static RendererError? Update(SurfaceManager manager, params A2UiComponent[] components)
    {
        RendererError? compositionError = null;
        void OnError(object? sender, RendererToAgentMessage message)
        {
            if (message.Error?.Code is A2UiErrorCodes.UnallowedParent or A2UiErrorCodes.UnallowedChild)
            {
                compositionError = message.Error;
            }
        }

        manager.ErrorReported += OnError;
        manager.Process(
            new AgentToRendererMessage
            {
                Version = A2UiProtocol.Version10,
                UpdateComponents = new UpdateComponents { SurfaceId = "s1", Components = components },
            }
        );
        manager.ErrorReported -= OnError;
        return compositionError;
    }
}
