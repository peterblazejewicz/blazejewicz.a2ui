using System;
using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class V10DynamicValueAndDataModelTests
{
    private static readonly JsonSerializerOptions s_opts = new(JsonSerializerDefaults.Web)
    {
        AllowOutOfOrderMetadataProperties = true,
    };

    [Fact]
    public void DynamicValue_ObjectValue_UnionCasesAndMethods()
    {
        var dict = new Dictionary<string, object?>
        {
            ["name"] = "Alice",
            ["age"] = 30.0,
            ["active"] = true,
        };

        var dv = DynamicValue.FromObject(dict);

        Assert.True(dv.IsObject);
        Assert.False(dv.IsString);
        Assert.False(dv.IsNumber);
        Assert.False(dv.IsBool);
        Assert.False(dv.IsPath);
        Assert.False(dv.IsFunction);

        Assert.NotNull(dv.AsObject);
        Assert.Equal("Alice", dv.AsObject!.Value["name"]);

        string matched = dv.Match(
            onString: s => "str",
            onNumber: n => "num",
            onBool: b => "bool",
            onArray: a => "arr",
            onPath: p => "path",
            onFunction: fc => "call",
            onObject: o => $"obj:{o.Value.Count}"
        );
        Assert.Equal("obj:3", matched);

        bool switched = false;
        dv.Switch(
            onString: _ => { },
            onNumber: _ => { },
            onBool: _ => { },
            onArray: _ => { },
            onPath: _ => { },
            onFunction: _ => { },
            onObject: o => switched = o.Value.ContainsKey("name")
        );
        Assert.True(switched);
    }

    [Fact]
    public void DynamicValue_AtBinding_Deserialization()
    {
        using var scope = DynamicValueConverter.EnterVersionScope(A2UiProtocol.Version10);

        const string Json = """{"@path": "/profile/username"}""";
        var dv = JsonSerializer.Deserialize<DynamicValue>(Json, s_opts)!;

        Assert.True(dv.IsPath);
        Assert.Equal("/profile/username", dv.AsPath!.DataPath);

        // Round-trip writes back with @path in v1.0 mode
        var roundTripJson = JsonSerializer.Serialize(dv, s_opts);
        Assert.Contains("\"@path\"", roundTripJson);
    }

    [Fact]
    public void DynamicValue_AtBinding_RejectsExtraProperties()
    {
        using var scope = DynamicValueConverter.EnterVersionScope(A2UiProtocol.Version10);

        const string Json = """{"@path": "/profile/username", "extra": "invalid"}""";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DynamicValue>(Json, s_opts));
    }

    [Fact]
    public void DynamicValue_AtCall_Deserialization()
    {
        using var scope = DynamicValueConverter.EnterVersionScope(A2UiProtocol.Version10);

        const string Json = """
            {
                "@call": "formatCurrency",
                "catalogId": "https://example.com/finance.json",
                "returnType": "string",
                "args": {
                    "amount": 100,
                    "currency": "USD"
                }
            }
            """;

        var dv = JsonSerializer.Deserialize<DynamicValue>(Json, s_opts)!;

        Assert.True(dv.IsFunction);
        var fc = dv.AsFunction!.Call;
        Assert.Equal("formatCurrency", fc.Call);
        Assert.Equal("https://example.com/finance.json", fc.CatalogId);
        Assert.Equal("string", fc.ReturnType);
        Assert.NotNull(fc.Args);
        Assert.True(fc.Args!.ContainsKey("amount"));

        // Round trip
        var roundTripJson = JsonSerializer.Serialize(dv, s_opts);
        Assert.Contains("\"@call\"", roundTripJson);
    }

    [Fact]
    public void DynamicValue_V10PlainObject_DeserializesToObjectValue()
    {
        using var scope = DynamicValueConverter.EnterVersionScope(A2UiProtocol.Version10);

        const string Json = """
            {
                "title": "Welcome",
                "count": 5,
                "nested": { "enabled": true }
            }
            """;

        var dv = JsonSerializer.Deserialize<DynamicValue>(Json, s_opts)!;

        Assert.True(dv.IsObject);
        var dict = dv.AsObject!.Value;
        Assert.Equal("Welcome", dict["title"]);
        Assert.Equal(5L, dict["count"]);
        Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(dict["nested"]);
    }

    [Fact]
    public void DynamicValue_V10PlainObject_DoubledAtUnescapes()
    {
        using var scope = DynamicValueConverter.EnterVersionScope(A2UiProtocol.Version10);

        const string Json = """
            {
                "@@type": "CustomType",
                "@@": "single_at"
            }
            """;

        var dv = JsonSerializer.Deserialize<DynamicValue>(Json, s_opts)!;

        Assert.True(dv.IsObject);
        var dict = dv.AsObject!.Value;
        Assert.True(dict.ContainsKey("@type"));
        Assert.Equal("CustomType", dict["@type"]);
        Assert.True(dict.ContainsKey("@"));
        Assert.Equal("single_at", dict["@"]);
    }

    [Fact]
    public void DynamicValue_V10PlainObject_SingleAtThrowsJsonException()
    {
        using var scope = DynamicValueConverter.EnterVersionScope(A2UiProtocol.Version10);

        const string Json = """
            {
                "@if": true,
                "foo": "bar"
            }
            """;

        var ex = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DynamicValue>(Json, s_opts));
        Assert.Contains("single '@' prefix is reserved", ex.Message);
    }

    [Fact]
    public void DataModel_Delete_RemovesObjectProperty()
    {
        var dm = new DataModel();
        dm.SetSnapshot(JsonSerializer.SerializeToElement(new { user = new { name = "Bob", role = "Admin" } }));

        dm.Delete("/user/role");

        Assert.Equal("Bob", dm.Resolve(DynamicValue.FromPath("/user/name")));
        Assert.Null(dm.Resolve(DynamicValue.FromPath("/user/role")));
    }

    [Fact]
    public void DataModel_Delete_RemovesArrayElementAndShifts()
    {
        var dm = new DataModel();
        dm.SetSnapshot(JsonSerializer.SerializeToElement(new { items = new[] { "a", "b", "c" } }));

        dm.Delete("/items/1"); // removes "b"

        Assert.Equal("a", dm.Resolve(DynamicValue.FromPath("/items/0")));
        Assert.Equal("c", dm.Resolve(DynamicValue.FromPath("/items/1")));
        Assert.Null(dm.Resolve(DynamicValue.FromPath("/items/2")));
    }

    [Fact]
    public void DataModel_Delete_RootClearsModel()
    {
        var dm = new DataModel();
        dm.SetSnapshot(JsonSerializer.SerializeToElement(new { name = "Bob" }));

        dm.Delete("/");
        Assert.Empty(dm.TopLevelKeys);
    }

    [Fact]
    public void DataModel_Apply_DeleteOnNullTrue_RemovesArrayElement()
    {
        var dm = new DataModel();
        dm.SetSnapshot(JsonSerializer.SerializeToElement(new { items = new[] { "x", "y", "z" } }));

        dm.Apply("/items/0", null, deleteOnNull: true);

        Assert.Equal("y", dm.Resolve(DynamicValue.FromPath("/items/0")));
        Assert.Equal("z", dm.Resolve(DynamicValue.FromPath("/items/1")));
        Assert.Null(dm.Resolve(DynamicValue.FromPath("/items/2")));
    }

    [Fact]
    public void ExpressionParser_Parse_PropagatesEnclosingCatalogIdToNestedCalls_ExceptAtIndex()
    {
        var parser = new ExpressionParser();
        const string CatalogId = "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json";

        IReadOnlyList<ExpressionToken> tokens = parser.Parse(
            "Count: ${pluralize(value: 1, one: formatNumber(value: 42, grouping: false), other: 'many')} ${@index()}",
            catalogId: CatalogId
        );

        var outer = Assert.IsType<FunctionCallToken>(tokens[1]);
        Assert.Equal(CatalogId, outer.CatalogId);
        var nested = Assert.IsType<FunctionCallToken>(outer.Args["one"]);
        Assert.Equal(CatalogId, nested.CatalogId);

        var indexCall = Assert.IsType<FunctionCallToken>(tokens[3]);
        Assert.Equal("@index", indexCall.Name);
        Assert.Null(indexCall.CatalogId);
    }

    [Fact]
    public void ExpressionParser_Parse_PreservesNullTokenInFunctionArgs_AndOmitsAtTemplateRoot()
    {
        var parser = new ExpressionParser();

        IReadOnlyList<ExpressionToken> rootTokens = parser.Parse("a${null}b");
        Assert.Single(rootTokens);
        Assert.Equal(new LiteralToken("ab"), rootTokens[0]);

        IReadOnlyList<ExpressionToken> callTokens = parser.Parse("${f(x: null)}");
        var fc = Assert.IsType<FunctionCallToken>(Assert.Single(callTokens));
        Assert.IsType<NullToken>(fc.Args["x"]);
    }

    [Theory]
    [InlineData("${\u0660foo()}", "Invalid function name")]
    [InlineData("${\u00b7foo()}", "Invalid function name")]
    [InlineData("${foo-bar()}", "Invalid function name")]
    [InlineData("${foo.bar()}", "Invalid function name")]
    [InlineData("${/foo()}", "Invalid function name")]
    [InlineData("${add(0a: 1)}", "after argument name")]
    [InlineData("${add(1: 2)}", "after argument name")]
    [InlineData("${add(\u0660a: 1)}", "after argument name")]
    [InlineData("${add(: 1)}", "Expected argument name before ':'")]
    public void ExpressionParser_Parse_RejectsInvalidUax31FunctionAndArgumentNames(
        string input,
        string expectedSubstring
    )
    {
        var parser = new ExpressionParser();
        var ex = Assert.Throws<A2UiExpressionException>(() => parser.Parse(input));
        Assert.Contains(expectedSubstring, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("NaN")]
    public void BuiltInFunctions_FormatNumberAndCurrency_ReturnEmptyForNonFiniteValues(string rawValue)
    {
        Assert.Equal(
            "",
            BuiltInFunctions.FormatNumber(
                new Dictionary<string, string?> { ["value"] = rawValue, ["decimals"] = "2" }
            )
        );
        Assert.Equal(
            "",
            BuiltInFunctions.FormatCurrency(
                new Dictionary<string, string?>
                {
                    ["value"] = rawValue,
                    ["currency"] = "USD",
                    ["decimals"] = "2",
                }
            )
        );
    }
}
