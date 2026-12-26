using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Rendering;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Functions;

public sealed class FunctionRegistryTests
{
    private static readonly string[] s_basicFunctions =
    [
        "formatNumber",
        "formatCurrency",
        "formatDate",
        "pluralize",
        "and",
        "or",
        "not",
        "required",
        "email",
        "regex",
        "length",
        "numeric",
        "openUrl",
    ];

    private static readonly string[] s_extendedHelpers =
    [
        "capitalize",
        "add",
        "subtract",
        "multiply",
        "divide",
        "equals",
        "not_equals",
        "greater_than",
        "less_than",
        "contains",
        "starts_with",
        "ends_with",
    ];

    private readonly FunctionRegistry _registry = FunctionRegistry.CreateDefault();
    private readonly FunctionRegistry _extendedRegistry = new FunctionRegistryBuilder()
        .RegisterExtendedHelpers()
        .Build();

    private string? Eval(string fn, params (string key, string? value)[] args) =>
        Eval(this._registry, fn, args);

    private string? EvalExtended(string fn, params (string key, string? value)[] args) =>
        Eval(this._extendedRegistry, fn, args);

    private static string? Eval(FunctionRegistry registry, string fn, (string key, string? value)[] args)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (key, value) in args)
        {
            dict[key] = value;
        }

        return registry.Evaluate(fn, dict);
    }

    // ── Formatting ──────────────────────────────────────────────────

    [Fact]
    public void Capitalize_NormalString_ReturnsCapitalized() =>
        Assert.Equal("Hello", this.EvalExtended("capitalize", ("value", "hello")));

    [Fact]
    public void Capitalize_Empty_ReturnsEmpty() => Assert.Equal("", this.EvalExtended("capitalize", ("value", "")));

    [Fact]
    public void Capitalize_Null_ReturnsEmpty() => Assert.Equal("", this.EvalExtended("capitalize", ("value", null)));

    [Fact]
    public void FormatNumber_WithDecimals_ReturnsGrouped()
    {
        Assert.Equal("1,234.50", this.Eval("formatNumber", ("value", "1234.5"), ("decimals", "2")));
    }

    [Fact]
    public void FormatNumber_NoGrouping_ReturnsPlain()
    {
        Assert.Equal(
            "1234.50",
            this.Eval("formatNumber", ("value", "1234.5"), ("decimals", "2"), ("grouping", "false"))
        );
    }

    [Fact]
    public void FormatNumber_InvalidInput_ReturnsEmpty() =>
        Assert.Equal("", this.Eval("formatNumber", ("value", "abc")));

    [Fact]
    public void FormatCurrency_USD_ReturnsFormatted()
    {
        Assert.Equal("$99.99", this.Eval("formatCurrency", ("value", "99.99"), ("currency", "USD")));
    }

    [Fact]
    public void FormatCurrency_LargeValue_ReturnsGrouped()
    {
        Assert.Equal("$1,234.50", this.Eval("formatCurrency", ("value", "1234.5"), ("currency", "USD")));
    }

    [Fact]
    public void FormatCurrency_EUR_ReturnsEuroSymbol()
    {
        Assert.Contains("\u20ac", this.Eval("formatCurrency", ("value", "50"), ("currency", "EUR")));
    }

    [Fact]
    public void FormatDate_CustomFormat_ReturnsFormatted()
    {
        Assert.Equal(
            "March 15, 2026",
            this.Eval("formatDate", ("value", "2026-03-15T10:30:00Z"), ("format", "MMMM d, yyyy"))
        );
    }

    [Fact]
    public void FormatDate_ISO_ReturnsIso8601()
    {
        string? result = this.Eval("formatDate", ("value", "2026-03-15T10:30:00Z"), ("format", "ISO"));
        Assert.NotNull(result);
        Assert.Contains("2026", result);
    }

    [Fact]
    public void FormatDate_InvalidDate_ReturnsEmpty() =>
        Assert.Equal("", this.Eval("formatDate", ("value", "not-a-date"), ("format", "yyyy")));

    [Fact]
    public void FormatDate_DayOfWeek_ReturnsName()
    {
        // 2026-03-15 is a Sunday
        Assert.Equal("Sunday", this.Eval("formatDate", ("value", "2026-03-15T10:30:00Z"), ("format", "EEEE")));
    }

    [Fact]
    public void FormatDate_ShortDayOfWeek_E()
    {
        // 2026-03-15 is a Sunday
        var result = this.Eval("formatDate", ("value", "2026-03-15T00:00:00Z"), ("format", "E"));
        Assert.Equal("Sun", result);
    }

    [Fact]
    public void FormatDate_AmPm_Token()
    {
        var result = this.Eval("formatDate", ("value", "2026-03-15T14:30:00Z"), ("format", "h:mm a"));
        Assert.Equal("2:30 PM", result);
    }

    [Fact]
    public void FormatDate_MixedDayOfWeekAndAmPm()
    {
        var result = this.Eval("formatDate", ("value", "2026-03-15T09:05:00Z"), ("format", "EEEE, h:mm a"));
        Assert.Equal("Sunday, 9:05 AM", result);
    }

    [Fact]
    public void FormatDate_QuotedLiteralContainingA_IsPreserved()
    {
        // TR35 single-quote spans must pass through verbatim. A naïve global
        // a → tt replacement would corrupt the literal 'at' into 'tt' and render
        // "Sunday tt 9:05 AM" instead of "Sunday at 9:05 AM".
        var result = this.Eval("formatDate", ("value", "2026-03-15T09:05:00Z"), ("format", "EEEE 'at' h:mm a"));
        Assert.Equal("Sunday at 9:05 AM", result);
    }

    [Fact]
    public void FormatDate_WideAmPmMarker_MapsToNetTt()
    {
        // TR35 aaaa (wide AM/PM) must collapse to .NET's two-letter tt designator.
        // A per-character replace produced "tttttttt" which DateTime.ToString
        // rejects, and FunctionRegistry.Evaluate swallowed the exception,
        // returning an empty string — a silent regression.
        var result = this.Eval("formatDate", ("value", "2026-03-15T09:05:00Z"), ("format", "h:mm aaaa"));
        Assert.Equal("9:05 AM", result);
    }

    [Fact]
    public void FormatString_IsNotRegistered_ReturnsNull()
    {
        // formatString is a renderer-level special form handled by RenderContext.ResolveFormatString(),
        // not a registry function. Verify it is NOT in the default registry.
        string? result = this.Eval("formatString", ("value", "hello ${name}"));
        Assert.Null(result);
    }

    [Fact]
    public void Pluralize_One_ReturnsSingular() =>
        Assert.Equal("item", this.Eval("pluralize", ("value", "1"), ("one", "item"), ("other", "items")));

    [Fact]
    public void Pluralize_Many_ReturnsPlural() =>
        Assert.Equal("items", this.Eval("pluralize", ("value", "5"), ("one", "item"), ("other", "items")));

    [Fact]
    public void Pluralize_Zero_ReturnsZeroForm() =>
        Assert.Equal(
            "no items",
            this.Eval("pluralize", ("value", "0"), ("zero", "no items"), ("one", "item"), ("other", "items"))
        );

    // ── Arithmetic ──────────────────────────────────────────────────

    [Fact]
    public void Add_TwoNumbers_ReturnsSum() => Assert.Equal("7", this.EvalExtended("add", ("a", "3"), ("b", "4")));

    [Fact]
    public void Subtract_TwoNumbers_ReturnsDifference() =>
        Assert.Equal("7", this.EvalExtended("subtract", ("a", "10"), ("b", "3")));

    [Fact]
    public void Multiply_TwoNumbers_ReturnsProduct() =>
        Assert.Equal("12", this.EvalExtended("multiply", ("a", "3"), ("b", "4")));

    [Fact]
    public void Divide_TwoNumbers_ReturnsQuotient() =>
        Assert.Equal("2.5", this.EvalExtended("divide", ("a", "10"), ("b", "4")));

    [Fact]
    public void Divide_ByZero_ReturnsInfinity() =>
        Assert.Equal("\u221e", this.EvalExtended("divide", ("a", "10"), ("b", "0")));

    // ── Comparison ──────────────────────────────────────────────────

    [Fact]
    public void Equals_SameStrings_ReturnsTrue() =>
        Assert.Equal("true", this.EvalExtended("equals", ("a", "hello"), ("b", "hello")));

    [Fact]
    public void Equals_DifferentStrings_ReturnsFalse() =>
        Assert.Equal("false", this.EvalExtended("equals", ("a", "hello"), ("b", "world")));

    [Fact]
    public void NotEquals_DifferentStrings_ReturnsTrue() =>
        Assert.Equal("true", this.EvalExtended("not_equals", ("a", "hello"), ("b", "world")));

    [Fact]
    public void GreaterThan_LargerFirst_ReturnsTrue() =>
        Assert.Equal("true", this.EvalExtended("greater_than", ("a", "10"), ("b", "5")));

    [Fact]
    public void LessThan_SmallerFirst_ReturnsTrue() =>
        Assert.Equal("true", this.EvalExtended("less_than", ("a", "3"), ("b", "10")));

    [Fact]
    public void LessThan_Equal_ReturnsFalse() =>
        Assert.Equal("false", this.EvalExtended("less_than", ("a", "5"), ("b", "5")));

    // ── Logical ─────────────────────────────────────────────────────

    [Fact]
    public void And_AllTruthy_ReturnsTrue() =>
        Assert.Equal("true", this.Eval("and", ("values", """["TRUE", 1, true]""")));

    [Fact]
    public void And_OneFalsy_ReturnsFalse() =>
        Assert.Equal("false", this.Eval("and", ("values", """["true", "", "true"]""")));

    [Fact]
    public void And_NonBooleanString_CoercesToFalse() =>
        Assert.Equal("false", this.Eval("and", ("values", """["yes", "true"]""")));

    [Fact]
    public void And_FewerThanTwoValues_ThrowsEvaluationException() =>
        Assert.Throws<A2UiEvaluationException>(() => this.Eval("and", ("values", """["true"]""")));

    [Fact]
    public void Or_OneTruthy_ReturnsTrue() =>
        Assert.Equal("true", this.Eval("or", ("values", """["", "0", "true"]""")));

    [Fact]
    public void Or_AllFalsy_ReturnsFalse() =>
        Assert.Equal("false", this.Eval("or", ("values", """["", "0", "false", "yes"]""")));

    [Fact]
    public void Or_ValidationResultOperands_CoercesValidMember()
    {
        Assert.Equal(
            "false",
            this.Eval("or", ("values", """[{"valid":false},{"valid":false,"message":"Required"}]"""))
        );
        Assert.Equal(
            "true",
            this.Eval("or", ("values", """[{"valid":false},{"valid":true}]"""))
        );
    }

    [Fact]
    public void Not_Truthy_ReturnsFalse() => Assert.Equal("false", this.Eval("not", ("value", "true")));

    [Fact]
    public void Not_NonTrueString_CoercesToFalseThenInvertsToTrue() =>
        Assert.Equal("true", this.Eval("not", ("value", "hello")));

    [Fact]
    public void Not_Falsy_ReturnsTrue() => Assert.Equal("true", this.Eval("not", ("value", "")));

    [Fact]
    public void Not_ValidationResult_InvertsValid() =>
        Assert.Equal("true", this.Eval("not", ("value", """{"valid":false}""")));

    // ── String predicates ───────────────────────────────────────────

    [Fact]
    public void Contains_Present_ReturnsTrue() =>
        Assert.Equal("true", this.EvalExtended("contains", ("string", "hello world"), ("substring", "world")));

    [Fact]
    public void Contains_Absent_ReturnsFalse() =>
        Assert.Equal("false", this.EvalExtended("contains", ("string", "hello"), ("substring", "xyz")));

    [Fact]
    public void StartsWith_Match_ReturnsTrue() =>
        Assert.Equal("true", this.EvalExtended("starts_with", ("string", "hello world"), ("prefix", "hello")));

    [Fact]
    public void EndsWith_Match_ReturnsTrue() =>
        Assert.Equal("true", this.EvalExtended("ends_with", ("string", "hello world"), ("suffix", "world")));

    // ── Validation ──────────────────────────────────────────────────

    [Fact]
    public void Required_NonEmpty_ReturnsTrue() => Assert.Equal("true", this.Eval("required", ("value", "something")));

    [Fact]
    public void Required_Empty_ReturnsFalse() => Assert.Equal("false", this.Eval("required", ("value", "")));

    [Fact]
    public void Required_Null_ReturnsFalse() => Assert.Equal("false", this.Eval("required", ("value", null)));

    [Fact]
    public void Email_Valid_ReturnsTrue() => Assert.Equal("true", this.Eval("email", ("value", "test@example.com")));

    [Fact]
    public void Email_Invalid_ReturnsFalse() => Assert.Equal("false", this.Eval("email", ("value", "not-an-email")));

    [Fact]
    public void Regex_Match_ReturnsTrue() =>
        Assert.Equal("true", this.Eval("regex", ("value", "abc123"), ("pattern", @"^[a-z]+\d+$")));

    [Fact]
    public void Regex_NoMatch_ReturnsFalse() =>
        Assert.Equal("false", this.Eval("regex", ("value", "ABC"), ("pattern", @"^\d+$")));

    [Fact]
    public void Length_InRange_ReturnsTrue() =>
        Assert.Equal("true", this.Eval("length", ("value", "hello"), ("min", "3"), ("max", "10")));

    [Fact]
    public void Length_TooShort_ReturnsFalse() =>
        Assert.Equal("false", this.Eval("length", ("value", "hi"), ("min", "3"), ("max", "10")));

    [Fact]
    public void Numeric_InRange_ReturnsTrue() =>
        Assert.Equal("true", this.Eval("numeric", ("value", "5"), ("min", "1"), ("max", "10")));

    [Fact]
    public void Numeric_OutOfRange_ReturnsFalse() =>
        Assert.Equal("false", this.Eval("numeric", ("value", "15"), ("min", "1"), ("max", "10")));

    [Fact]
    public void Numeric_NotANumber_ReturnsFalse() => Assert.Equal("false", this.Eval("numeric", ("value", "abc")));

    [Fact]
    public void Required_EmptyArray_ReturnsFalse() =>
        Assert.Equal("false", this.Eval("required", ("value", "[]")));

    [Fact]
    public void Required_NonEmptyArray_ReturnsTrue() =>
        Assert.Equal("true", this.Eval("required", ("value", "[1, 2]")));

    [Fact]
    public void Required_EmptyObject_ReturnsTrue() =>
        Assert.Equal("true", this.Eval("required", ("value", "{}")));

    [Fact]
    public void Length_ArrayCount_ValidatesElementCount()
    {
        Assert.Equal("true", this.Eval("length", ("value", """["a","b","c"]"""), ("min", "2"), ("max", "4")));
        Assert.Equal("false", this.Eval("length", ("value", """["a"]"""), ("min", "2")));
    }

    [Fact]
    public void FormatDate_ImpossibleDate_ReturnsEmpty()
    {
        Assert.Equal("", this.Eval("formatDate", ("value", "2026-02-30"), ("format", "yyyy-MM-dd")));
        Assert.Equal("", this.Eval("formatDate", ("value", "2026-13-01"), ("format", "yyyy-MM-dd")));
    }

    [Fact]
    public void FormatDate_KeepsWrittenOffsetWallClock()
    {
        Assert.Equal(
            "2026-09-04 23:30",
            this.Eval("formatDate", ("value", "2026-09-04T23:30:00-05:00"), ("format", "yyyy-MM-dd HH:mm"))
        );
    }

    [Fact]
    public void FormatDate_ISO_NormalizesToThreeDecimalUtc()
    {
        Assert.Equal(
            "2026-08-26T12:00:00.000Z",
            this.Eval("formatDate", ("value", "2026-08-26T12:00:00Z"), ("format", "ISO"))
        );
    }

    // ── Void ────────────────────────────────────────────────────────

    [Fact]
    public void OpenUrl_ReturnsNull() => Assert.Null(this.Eval("openUrl", ("url", "https://example.com")));

    [Fact]
    public void OpenUrl_DisallowedScheme_ThrowsEvaluationException() =>
        Assert.Throws<A2UiEvaluationException>(() => this.Eval("openUrl", ("url", "javascript:alert(1)")));

    [Fact]
    public void OpenUrl_InNonActionContext_ThrowsEvaluationException()
    {
        var args = new Dictionary<string, string?> { ["url"] = "https://example.com" };
        var ctx = new FunctionEvaluationContext { CallerRole = FunctionCallerRole.RendererPropertyBinding };
        Assert.Throws<A2UiEvaluationException>(() => this._registry.Evaluate("openUrl", args, ctx));
    }

    [Fact]
    public void OpenUrl_InActionContext_InvokesUrlLauncher()
    {
        var launcher = new CapturingUrlLauncher();
        var args = new Dictionary<string, string?> { ["url"] = "https://example.com/docs" };
        var ctx = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = launcher,
        };

        Assert.Null(this._registry.Evaluate("openUrl", args, ctx));
        Assert.Equal("https://example.com/docs", launcher.LastLaunchedUrl);
    }

    private sealed class CapturingUrlLauncher : IUrlLauncher
    {
        public string? LastLaunchedUrl { get; private set; }

        public ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
        {
            this.LastLaunchedUrl = url.AbsoluteUri;
            return ValueTask.CompletedTask;
        }
    }

    // ── Registry behavior ───────────────────────────────────────────

    [Fact]
    public void CreateDefault_RegistersAll13BasicFunctions()
    {
        Assert.Equal(13, s_basicFunctions.Length);
        Assert.All(s_basicFunctions, name => Assert.True(this._registry.IsRegistered(name)));
    }

    [Fact]
    public void CreateDefault_DoesNotRegisterExtendedHelpers()
    {
        Assert.All(
            s_extendedHelpers,
            name =>
            {
                Assert.False(this._registry.IsRegistered(name));
                Assert.Null(this._registry.Evaluate(name, new Dictionary<string, string?>()));
            }
        );
    }

    [Fact]
    public void RegisterExtendedHelpers_RegistersAll12ExtendedHelpers()
    {
        Assert.Equal(12, s_extendedHelpers.Length);
        Assert.All(s_extendedHelpers, name => Assert.True(this._extendedRegistry.IsRegistered(name)));
        Assert.All(s_basicFunctions, name => Assert.False(this._extendedRegistry.IsRegistered(name)));
    }

    [Fact]
    public void RegisterExtendedHelpers_NullBuilder_ThrowsArgumentNullException() =>
        Assert.Throws<ArgumentNullException>(() => FunctionRegistryExtensions.RegisterExtendedHelpers(null!));

    [Fact]
    public void UnknownFunction_ReturnsNull() => Assert.Null(this.Eval("nonExistentFunction", ("x", "y")));

    [Fact]
    public void CustomFunction_CanBeRegistered()
    {
        var registry = new FunctionRegistryBuilder()
            .Register("myFunc", args => args.TryGetValue("x", out string? v) ? $"got:{v}" : null)
            .Build();

        Assert.Equal("got:test", registry.Evaluate("myFunc", new Dictionary<string, string?> { ["x"] = "test" }));
    }

    // ── TryEvaluate ─────────────────────────────────────────────────

    [Fact]
    public void TryEvaluate_UnknownFunction_ReturnsFalseWithNullResult()
    {
        bool ok = this._registry.TryEvaluate(
            "nonExistentFunction",
            new Dictionary<string, JsonElement> { ["x"] = ParseElement("\"y\"") },
            null,
            out JsonElement? result
        );

        Assert.False(ok);
        Assert.Null(result);
    }

    [Fact]
    public void TryEvaluate_EvaluationError_ReturnsFalseWithNullResult()
    {
        var registry = new FunctionRegistryBuilder()
            .Register("boom", _ => throw new InvalidOperationException("failure"))
            .Build();

        bool ok = registry.TryEvaluate("boom", new Dictionary<string, JsonElement>(), null, out JsonElement? result);

        Assert.False(ok);
        Assert.Null(result);
    }

    [Fact]
    public void TryEvaluate_LegitimateNullReturn_ReturnsTrueWithNullResult()
    {
        bool openUrlOk = this._registry.TryEvaluate(
            "openUrl",
            new Dictionary<string, JsonElement> { ["url"] = ParseElement("\"https://example.com\"") },
            null,
            out JsonElement? openUrlResult
        );

        var registry = new FunctionRegistryBuilder()
            .Register("returnsNull", _ => null)
            .Build();

        bool customOk = registry.TryEvaluate(
            "returnsNull",
            new Dictionary<string, JsonElement>(),
            null,
            out JsonElement? customResult
        );

        Assert.True(openUrlOk);
        Assert.Null(openUrlResult);
        Assert.True(customOk);
        Assert.Null(customResult);
    }

    [Fact]
    public void TryEvaluate_NormalReturn_ReturnsTrueWithSerializedJsonElement()
    {
        bool formattedOk = this._registry.TryEvaluate(
            "formatNumber",
            new Dictionary<string, JsonElement>
            {
                ["value"] = ParseElement("1234.5"),
                ["decimals"] = ParseElement("2"),
                ["grouping"] = ParseElement("true"),
            },
            null,
            out JsonElement? formattedResult
        );

        bool logicOk = this._registry.TryEvaluate(
            "and",
            new Dictionary<string, JsonElement> { ["values"] = ParseElement("""["true", 1, true]""") },
            null,
            out JsonElement? logicResult
        );

        var registry = new FunctionRegistryBuilder()
            .Register("echo", args => args.TryGetValue("x", out string? v) ? v ?? "was-null" : "missing")
            .Build();

        bool nullArgOk = registry.TryEvaluate(
            "echo",
            new Dictionary<string, JsonElement> { ["x"] = ParseElement("null") },
            null,
            out JsonElement? nullArgResult
        );

        Assert.True(formattedOk);
        Assert.NotNull(formattedResult);
        Assert.Equal(JsonValueKind.String, formattedResult.Value.ValueKind);
        Assert.Equal("1,234.50", formattedResult.Value.GetString());

        Assert.True(logicOk);
        Assert.NotNull(logicResult);
        Assert.Equal(JsonValueKind.String, logicResult.Value.ValueKind);
        Assert.Equal("true", logicResult.Value.GetString());

        Assert.True(nullArgOk);
        Assert.NotNull(nullArgResult);
        Assert.Equal("was-null", nullArgResult.Value.GetString());
    }

    [Fact]
    public void TryEvaluate_DefaultInterfaceImplementation_ChecksRegistration()
    {
        IFunctionRegistry registry = new StubFunctionRegistry();

        bool missingOk = registry.TryEvaluate(
            "missing",
            new Dictionary<string, JsonElement>(),
            null,
            out JsonElement? missingResult
        );
        bool echoOk = registry.TryEvaluate(
            "echo",
            new Dictionary<string, JsonElement> { ["value"] = ParseElement("\"hi\"") },
            null,
            out JsonElement? echoResult
        );

        Assert.False(missingOk);
        Assert.Null(missingResult);
        Assert.True(echoOk);
        Assert.NotNull(echoResult);
        Assert.Equal(JsonValueKind.String, echoResult.Value.ValueKind);
        Assert.Equal("hi", echoResult.Value.GetString());
    }

    private static JsonElement ParseElement(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private sealed class StubFunctionRegistry : IFunctionRegistry
    {
        public bool IsRegistered(string functionName) => functionName == "echo";

        public string? Evaluate(string functionName, IReadOnlyDictionary<string, string?> resolvedArgs) =>
            functionName == "echo" && resolvedArgs.TryGetValue("value", out string? value) ? value : null;
    }
}
