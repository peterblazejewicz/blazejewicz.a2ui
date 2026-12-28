using System;
using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;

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
    public void Deserialize_V09_RemovedStaleProperty_IsPreservedInExtensionData(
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
            d => d.Message.Contains(propertyName, StringComparison.Ordinal)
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
