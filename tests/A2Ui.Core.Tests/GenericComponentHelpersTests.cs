using System;
using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;

namespace Blazejewicz.A2Ui.Core.Tests;

/// <summary>
/// Unit tests for AOT-safe typed property getters on <see cref="GenericComponent"/>
/// and <see cref="DynamicValue.BindingPath"/>.
/// </summary>
public sealed class GenericComponentHelpersTests
{
    [Fact]
    public void TryGetDynamicValue_V10_ParsesAtPathAndAtCall()
    {
        using JsonDocument doc = JsonDocument.Parse(
            """{"title":{"@path":"/metric/title"},"expr":{"@call":"required","args":{"value":"x"}},"label":"Static","missing":null}"""
        );
        GenericComponent comp = CreateComponent(doc.RootElement);

        Assert.True(comp.TryGetDynamicValue("title", A2UiProtocolVersion.V10, out DynamicValue? title));
        Assert.NotNull(title);
        Assert.Equal("/metric/title", title.BindingPath);

        Assert.True(comp.TryGetDynamicValue("expr", A2UiProtocolVersion.V10, out DynamicValue? expr));
        Assert.NotNull(expr?.AsFunction);
        Assert.Equal("required", expr.AsFunction.Call.Call);

        Assert.True(comp.TryGetDynamicValue("label", A2UiProtocolVersion.V10, out DynamicValue? label));
        Assert.NotNull(label);
        Assert.Null(label.BindingPath);
        Assert.Equal("Static", label.AsString?.Value);

        Assert.False(comp.TryGetDynamicValue("missing", A2UiProtocolVersion.V10, out DynamicValue? missing));
        Assert.Null(missing);

        Assert.False(comp.TryGetDynamicValue("absent", A2UiProtocolVersion.V10, out DynamicValue? absent));
        Assert.Null(absent);
    }

    [Fact]
    public void TryGetDynamicValue_V09_ParsesLegacyPathBinding()
    {
        using JsonDocument doc = JsonDocument.Parse("""{"title":{"path":"/legacy/title"}}""");
        GenericComponent comp = CreateComponent(doc.RootElement);

        Assert.True(comp.TryGetDynamicValue("title", A2UiProtocolVersion.V09, out DynamicValue? title));
        Assert.NotNull(title);
        Assert.Equal("/legacy/title", title.BindingPath);
    }

    [Fact]
    public void TryGetAction_ParsesV10AndV09EventActionsAndRejectsNonObject()
    {
        using JsonDocument doc = JsonDocument.Parse(
            """{"action":{"event":{"name":"rate","context":{"score":{"@path":"/score"}}}},"legacy":{"event":{"name":"old","context":{"score":{"path":"/s"}}}},"bad":"nope"}"""
        );
        GenericComponent comp = CreateComponent(doc.RootElement);

        Assert.True(comp.TryGetAction("action", A2UiProtocolVersion.V10, out ComponentAction? action));
        Assert.NotNull(action?.Event);
        Assert.Equal("rate", action.Event.Name);
        Assert.Equal("/score", action.Event.Context?["score"].BindingPath);

        Assert.True(comp.TryGetAction("legacy", A2UiProtocolVersion.V09, out ComponentAction? legacy));
        Assert.NotNull(legacy?.Event);
        Assert.Equal("old", legacy.Event.Name);
        Assert.Equal("/s", legacy.Event.Context?["score"].BindingPath);

        Assert.False(comp.TryGetAction("bad", A2UiProtocolVersion.V10, out ComponentAction? bad));
        Assert.Null(bad);

        Assert.False(comp.TryGetAction("other", A2UiProtocolVersion.V10, out ComponentAction? absent));
        Assert.Null(absent);
    }

    [Fact]
    public void TryGetPrimitives_ReturnExpectedValuesAndRejectMismatchedOrNonFiniteTypes()
    {
        using JsonDocument doc = JsonDocument.Parse(
            """{"s":"up","d":3.5,"inf":1e309,"i":5,"b":true,"bf":false,"badInt":3.5}"""
        );
        GenericComponent comp = CreateComponent(doc.RootElement);

        Assert.True(comp.TryGetString("s", out string? s));
        Assert.Equal("up", s);
        Assert.False(comp.TryGetString("i", out _));

        Assert.True(comp.TryGetDouble("d", out double d));
        Assert.Equal(3.5, d);
        Assert.False(comp.TryGetDouble("inf", out double inf));
        Assert.Equal(0, inf);
        Assert.False(comp.TryGetDouble("s", out _));

        Assert.True(comp.TryGetInt32("i", out int i));
        Assert.Equal(5, i);
        Assert.False(comp.TryGetInt32("badInt", out _));
        Assert.False(comp.TryGetInt32("s", out _));

        Assert.True(comp.TryGetBoolean("b", out bool b));
        Assert.True(b);
        Assert.True(comp.TryGetBoolean("bf", out bool bf));
        Assert.False(bf);
        Assert.False(comp.TryGetBoolean("s", out _));
    }

    private static GenericComponent CreateComponent(JsonElement root)
    {
        var props = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty prop in root.EnumerateObject())
        {
            props[prop.Name] = prop.Value.Clone();
        }

        return new GenericComponent
        {
            Id = "c1",
            ComponentType = "CustomWidget",
            Properties = props,
        };
    }
}
