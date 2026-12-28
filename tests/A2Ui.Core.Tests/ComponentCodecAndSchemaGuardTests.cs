using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Components.Extensions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.TestHelpers;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class ComponentCodecAndSchemaGuardTests
{
    public static TheoryData<string, string, string> RemovedStaleProperties => new()
    {
        { "Video", "description", "\"clip summary\"" },
        { "ChoicePicker", "choices", "[\"a\",\"b\"]" },
        { "ChoicePicker", "selectedId", "\"a\"" },
        { "ChoicePicker", "multiSelect", "true" },
        { "List", "justify", "\"spaceBetween\"" },
        { "Tabs", "activeTab", "\"tab-1\"" },
        { "Modal", "isOpen", "true" },
        { "TextField", "action", "{\"event\":{\"name\":\"submit\"}}" },
        { "TextField", "description", "\"helper\"" },
        { "DateTimeInput", "variant", "\"compact\"" },
    };

    [Theory]
    [MemberData(nameof(RemovedStaleProperties))]
    public void Deserialize_V09OrV091_RemovedStaleProperty_IsPreservedInExtensionData(
        string componentType,
        string propertyName,
        string propertyJsonValue
    )
    {
        string json = BuildComponentJson(componentType, propertyName, propertyJsonValue);

        A2UiComponent? component = JsonSerializer.Deserialize(json, A2UiJsonUtilities.V09Context.A2UiComponent);

        Assert.NotNull(component);
        Assert.Equal(componentType, component.Component);
        Assert.NotNull(component.ExtensionData);
        Assert.True(
            component.ExtensionData.TryGetValue(propertyName, out JsonElement preserved),
            $"Expected '{componentType}.{propertyName}' to be preserved in ExtensionData."
        );
        using JsonDocument expectedDoc = JsonDocument.Parse(propertyJsonValue);
        Assert.Equal(expectedDoc.RootElement.GetRawText(), preserved.GetRawText());
    }

    [Theory]
    [MemberData(nameof(RemovedStaleProperties))]
    public void Process_V10_RemovedStaleProperty_IsRejectedAsUnexpectedProperty(
        string componentType,
        string propertyName,
        string propertyJsonValue
    )
    {
        var manager = new SurfaceManager();
        using JsonDocument createDoc = JsonDocument.Parse(
            $$$"""{"version":"1.0","createSurface":{"surfaceId":"s1","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}}"""
        );
        A2UiProcessResult createResult = manager.TryProcess(createDoc.RootElement);
        Assert.True(createResult.Succeeded);

        string componentJson = BuildComponentJson(componentType, propertyName, propertyJsonValue);
        using JsonDocument updateDoc = JsonDocument.Parse(
            $$$"""{"version":"1.0","updateComponents":{"surfaceId":"s1","components":[{"id":"root","component":"Column","children":["c1"]},{{{componentJson}}}]}}"""
        );

        A2UiProcessResult updateResult = manager.TryProcess(updateDoc.RootElement);

        Assert.False(updateResult.Succeeded);
        Assert.Contains(
            updateResult.Diagnostics,
            d => d.Message.Contains($"Unexpected property '{propertyName}'", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Serialize_GenericComponentWithKnownWireName_WritesGenericPropertiesWithoutInvalidCast()
    {
        using JsonDocument customValueDoc = JsonDocument.Parse("\"custom-payload\"");
        var generic = new GenericComponent
        {
            Id = "g1",
            ComponentType = "Text",
            Properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["customField"] = customValueDoc.RootElement.Clone(),
            },
        };

        string json = JsonSerializer.Serialize(generic, A2UiJsonUtilities.V09Context.A2UiComponent);

        using JsonDocument doc = JsonDocument.Parse(json);
        Assert.Equal("Text", doc.RootElement.GetProperty("component").GetString());
        Assert.Equal("g1", doc.RootElement.GetProperty("id").GetString());
        Assert.Equal("custom-payload", doc.RootElement.GetProperty("customField").GetString());
    }

    [Fact]
    public void ValidateComponentBindings_TableRowsWithAgentOnlyFunctionCall_ThrowsValidationException()
    {
        using var rpc = CreateRpcWithAgentOnlyFunction();
        var table = new TableComponent
        {
            Id = "tbl1",
            Rows = CreateAgentOnlyDynamicValue(),
        };

        A2UiMessageValidationException ex = Assert.Throws<A2UiMessageValidationException>(
            () => rpc.ValidateComponentBindings([table])
        );
        Assert.Contains(A2UiErrorCodes.InvalidFunctionCall, ex.Message, StringComparison.Ordinal);
        Assert.Contains("secretAgentOp", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("label")]
    [InlineData("description")]
    [InlineData("hidden")]
    public void ValidateComponentBindings_AccessibilityAttributeWithAgentOnlyFunctionCall_ThrowsValidationException(
        string fieldName
    )
    {
        using var rpc = CreateRpcWithAgentOnlyFunction();
        DynamicValue agentCall = CreateAgentOnlyDynamicValue();
        AccessibilityAttributes accessibility = fieldName switch
        {
            "label" => new AccessibilityAttributes { Label = agentCall },
            "description" => new AccessibilityAttributes { Description = agentCall },
            "hidden" => new AccessibilityAttributes { Hidden = agentCall },
            _ => throw new ArgumentOutOfRangeException(nameof(fieldName)),
        };
        var text = new TextComponent
        {
            Id = "t1",
            Accessibility = accessibility,
        };

        A2UiMessageValidationException ex = Assert.Throws<A2UiMessageValidationException>(
            () => rpc.ValidateComponentBindings([text])
        );
        Assert.Contains(A2UiErrorCodes.InvalidFunctionCall, ex.Message, StringComparison.Ordinal);
        Assert.Contains("secretAgentOp", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ComponentCodecRegistry_RegistersEveryConcreteNonGenericSubtype()
    {
        Type[] concreteSubtypes = GetConcreteNonGenericComponentSubtypes();
        HashSet<Type> registeredTypes = ComponentCodecRegistry.ByWireName.Values
            .Select(static c => c.ClrType)
            .ToHashSet();

        Assert.Equal(concreteSubtypes.Length, ComponentCodecRegistry.ByWireName.Count);
        foreach (Type subtype in concreteSubtypes)
        {
            Assert.Contains(subtype, registeredTypes);
        }
    }

    [Fact]
    public void ComponentCodecRegistry_CoversEveryBasicCatalogSchemaComponent()
    {
        foreach (string componentName in BasicCatalogSchemaLoader.ComponentNames)
        {
            Assert.True(
                ComponentCodecRegistry.ByWireName.ContainsKey(componentName),
                $"Basic Catalog component '{componentName}' is missing from ComponentCodecRegistry.ByWireName."
            );
        }
    }

    [Fact]
    public void ComponentCodec_ConsumedProperties_MatchDeclaredJsonPropertyNames()
    {
        foreach (ComponentCodec codec in ComponentCodecRegistry.ByWireName.Values)
        {
            HashSet<string> declaredJsonNames = new(StringComparer.Ordinal);
            PropertyInfo[] declaredProperties = codec.ClrType.GetProperties(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
            );

            foreach (PropertyInfo property in declaredProperties)
            {
                if (property.GetCustomAttribute<JsonIgnoreAttribute>() is not null)
                {
                    continue;
                }

                JsonPropertyNameAttribute? attr = property.GetCustomAttribute<JsonPropertyNameAttribute>();
                Assert.NotNull(attr);
                declaredJsonNames.Add(attr.Name);
            }

            Assert.True(
                declaredJsonNames.SetEquals(codec.ConsumedProperties),
                $"Codec '{codec.ComponentType}' ConsumedProperties [{string.Join(", ", codec.ConsumedProperties)}] "
                    + $"does not match declared [JsonPropertyName] set [{string.Join(", ", declaredJsonNames)}]."
            );
        }
    }

    [Fact]
    public void A2UiJsonSerializerContext_IncludesEveryConcreteNonGenericSubtype()
    {
        Assert.NotNull(A2UiJsonSerializerContext.Default.GetTypeInfo(typeof(A2UiComponent)));

        // Inspect generated JsonTypeInfo<T> properties directly because concrete subtypes inherit
        // init-only [JsonExtensionData] from A2UiComponent without inheriting its custom converter.
        HashSet<Type> generatedTypes = typeof(A2UiJsonSerializerContext)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(JsonTypeInfo<>))
            .Select(static p => p.PropertyType.GetGenericArguments()[0])
            .ToHashSet();

        foreach (Type subtype in GetConcreteNonGenericComponentSubtypes())
        {
            Assert.True(
                generatedTypes.Contains(subtype),
                $"A2UiJsonSerializerContext is missing [JsonSerializable(typeof({subtype.Name}))]."
            );
        }
    }

    [Fact]
    public void ValidateComponentBindings_RejectsAgentOnlyCallsInEveryDynamicValuePropertyAndNestedContainer()
    {
        using RpcHandler rpc = CreateRpcWithAgentOnlyFunction();
        DynamicValue agentCall = CreateAgentOnlyDynamicValue();
        PropertyInfo? idProperty = typeof(A2UiComponent).GetProperty(nameof(A2UiComponent.Id));
        Assert.NotNull(idProperty);

        foreach (Type subtype in GetConcreteNonGenericComponentSubtypes())
        {
            PropertyInfo[] dynamicValueProperties =
            [
                .. subtype
                    .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(static p => p.CanWrite && p.PropertyType == typeof(DynamicValue)),
            ];

            foreach (PropertyInfo property in dynamicValueProperties)
            {
                object? rawInstance = Activator.CreateInstance(subtype);
                A2UiComponent instance = Assert.IsAssignableFrom<A2UiComponent>(rawInstance);
                idProperty.SetValue(instance, "comp-1");
                property.SetValue(instance, agentCall);

                AssertAgentOnlyBindingRejected(rpc, instance, $"{subtype.Name}.{property.Name}");
            }
        }

        AssertAgentOnlyBindingRejected(
            rpc,
            new ChoicePickerComponent
            {
                Id = "cp1",
                Options = [new ChoiceOption { Label = agentCall, Value = "a" }],
            },
            "ChoicePickerComponent.Options[].Label"
        );

        AssertAgentOnlyBindingRejected(
            rpc,
            new TabsComponent
            {
                Id = "tabs1",
                Tabs = [new TabDefinition { Title = agentCall, Child = "panel1" }],
            },
            "TabsComponent.Tabs[].Title"
        );

        AssertAgentOnlyBindingRejected(
            rpc,
            new ButtonComponent
            {
                Id = "btn1",
                Action = ComponentAction.FromFunctionCall(new FunctionCallValue { Call = "secretAgentOp" }),
            },
            "ButtonComponent.Action.FunctionCall"
        );

        AssertAgentOnlyBindingRejected(
            rpc,
            new ButtonComponent
            {
                Id = "btn2",
                Action = ComponentAction.FromEvent(
                    new ActionEvent { Name = "submit", UserMessage = agentCall }
                ),
            },
            "ButtonComponent.Action.Event.UserMessage"
        );

        AssertAgentOnlyBindingRejected(
            rpc,
            new ButtonComponent
            {
                Id = "btn3",
                Action = ComponentAction.FromEvent(
                    new ActionEvent
                    {
                        Name = "submit",
                        Context = new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
                        {
                            ["payload"] = agentCall,
                        },
                    }
                ),
            },
            "ButtonComponent.Action.Event.Context.Values"
        );

        AssertAgentOnlyBindingRejected(
            rpc,
            new TextComponent
            {
                Id = "chk1",
                Checks = [new CheckRule { Condition = agentCall, Message = "fail" }],
            },
            "A2UiComponent.Checks[].Condition"
        );

        using JsonDocument extensionDoc = JsonDocument.Parse("""{"@call":"secretAgentOp"}""");
        var extensionComponent = new TextComponent
        {
            Id = "ext1",
            ExtensionData = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["custom"] = extensionDoc.RootElement.Clone(),
            },
        };
        AssertAgentOnlyBindingRejected(rpc, extensionComponent, "A2UiComponent.ExtensionData");
    }

    [Fact]
    public void GetRootComponents_ExcludesModalAndTabsAdditionalChildReferences()
    {
        var surface = new Surface("s1");
        surface.UpdateComponents(
            [
                new ModalComponent { Id = "modal1", Trigger = "trig1", Content = "cont1" },
                new ButtonComponent { Id = "trig1" },
                new TextComponent { Id = "cont1" },
                new TabsComponent
                {
                    Id = "tabs1",
                    Tabs =
                    [
                        new TabDefinition { Title = DynamicValue.FromString("Tab A"), Child = "panelA" },
                        new TabDefinition { Title = DynamicValue.FromString("Tab B"), Child = "panelB" },
                    ],
                },
                new TextComponent { Id = "panelA" },
                new TextComponent { Id = "panelB" },
            ]
        );

        string[] rootIds = [.. surface.GetRootComponents().Select(static c => c.Id).OrderBy(static id => id, StringComparer.Ordinal)];

        Assert.Equal(["modal1", "tabs1"], rootIds);
    }

    [Fact]
    public void CompositionValidator_ModalAndTabsDisallowedChildren_ReportExactPointerPaths()
    {
        var constraints = new Dictionary<string, CatalogComponentConstraint>(StringComparer.Ordinal)
        {
            ["Modal"] = new CatalogComponentConstraint { AllowedChildren = ["Text"] },
            ["Tabs"] = new CatalogComponentConstraint { AllowedChildren = ["Text"] },
        };

        IReadOnlyList<RendererError> modalErrors = CompositionValidator.Validate(
            "s1",
            [
                new ModalComponent { Id = "m1", Trigger = "badTrigger", Content = "badContent" },
                new ButtonComponent { Id = "badTrigger" },
                new CardComponent { Id = "badContent" },
            ],
            constraints
        );
        Assert.Equal(2, modalErrors.Count);
        Assert.Contains(modalErrors, e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/0/trigger");
        Assert.Contains(modalErrors, e => e.Code == A2UiErrorCodes.UnallowedChild && e.Path == "/components/0/content");

        IReadOnlyList<RendererError> tabsErrors = CompositionValidator.Validate(
            "s1",
            [
                new TabsComponent
                {
                    Id = "t1",
                    Tabs =
                    [
                        new TabDefinition { Title = DynamicValue.FromString("Ok"), Child = "okPanel" },
                        new TabDefinition { Title = DynamicValue.FromString("Bad"), Child = "badPanel" },
                    ],
                },
                new TextComponent { Id = "okPanel" },
                new ButtonComponent { Id = "badPanel" },
            ],
            constraints
        );
        Assert.Single(tabsErrors);
        Assert.Equal(A2UiErrorCodes.UnallowedChild, tabsErrors[0].Code);
        Assert.Equal("/components/0/tabs/1/child", tabsErrors[0].Path);
    }

    private static Type[] GetConcreteNonGenericComponentSubtypes() =>
        [
            .. typeof(A2UiComponent).Assembly
                .GetTypes()
                .Where(static t =>
                    t is { IsClass: true, IsAbstract: false }
                    && t.IsSubclassOf(typeof(A2UiComponent))
                    && t != typeof(GenericComponent)),
        ];

    private static void AssertAgentOnlyBindingRejected(RpcHandler rpc, A2UiComponent component, string caseName)
    {
        Exception? recorded = Record.Exception(() => rpc.ValidateComponentBindings([component]));
        if (recorded is not A2UiMessageValidationException ex)
        {
            Assert.Fail(
                $"Expected A2UiMessageValidationException for '{caseName}', got {recorded?.GetType().Name ?? "no exception"}."
            );
            return;
        }

        Assert.Contains(A2UiErrorCodes.InvalidFunctionCall, ex.Message, StringComparison.Ordinal);
        Assert.Contains("secretAgentOp", ex.Message, StringComparison.Ordinal);
    }

    private static RpcHandler CreateRpcWithAgentOnlyFunction()
    {
        var rpc = new RpcHandler();
        rpc.RegisterFunction(
            new FunctionDefinition
            {
                Name = "secretAgentOp",
                AllowedCallers = AllowedCallers.AgentOnly,
            }
        );
        return rpc;
    }

    private static DynamicValue.FunctionValue CreateAgentOnlyDynamicValue() =>
        new(new FunctionCallValue { Call = "secretAgentOp" });

    private static string BuildComponentJson(string componentType, string propertyName, string propertyJsonValue)
    {
        // Include minimum required v1.0 fields for components validated by V10VersionAdapter.
        string requiredExtras = componentType switch
        {
            "Tabs" => """ ,"tabs":[{"title":"One","child":"child1"}]""",
            "TextField" => """ ,"value":"hello" """,
            _ => string.Empty,
        };

        return $$$"""{"id":"c1","component":"{{{componentType}}}"{{{requiredExtras}}},"{{{propertyName}}}":{{{propertyJsonValue}}}}""";
    }
}
