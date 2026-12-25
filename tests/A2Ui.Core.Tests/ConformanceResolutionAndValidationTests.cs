using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class ConformanceResolutionAndValidationTests
{
    private enum CaseBucket
    {
        Active,
        ComplianceGap,
    }

    private static readonly string s_repoRoot = FindRepoRoot();

    // Cases blocked by unimplemented multi-phase A2Ui.Core features: ValidationResult-returning `email` built-in
    // and template expansion / @index evaluation inside SurfaceManager (target: Phase 2/3).
    private static readonly HashSet<string> s_complianceGapCases = new(StringComparer.Ordinal)
    {
        // index_function.yaml (4)
        "test_index_function_in_collection_loop",
        "test_index_function_nested_path",
        "test_index_function_outside_loop_error",
        "test_index_function_with_offset",
        // validation_result.yaml (3)
        "test_validation_result_dynamic_object_return",
        "test_validation_result_multiple_rules_preserve_order",
        "test_validation_result_reactive_recovery_on_data_update",
    };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing A2Ui.slnx.");
    }

    private static TheoryData<string, string> LoadYamlTheoryData(string fileName, CaseBucket bucket)
    {
        var data = new TheoryData<string, string>();
        string path = Path.Combine(s_repoRoot, "conformance", "core", fileName);
        var yaml = new YamlStream();
        using var reader = new StringReader(File.ReadAllText(path));
        yaml.Load(reader);

        var rootSeq = (YamlSequenceNode)yaml.Documents[0].RootNode;
        foreach (YamlNode item in rootSeq.Children)
        {
            JsonElement testCase = YamlNodeToJsonElement(item);
            string name = testCase.GetProperty("name").GetString()!;
            bool matches = bucket == CaseBucket.ComplianceGap
                ? s_complianceGapCases.Contains(name)
                : !s_complianceGapCases.Contains(name);
            if (matches)
            {
                data.Add(name, testCase.GetRawText());
            }
        }

        return data;
    }

    private static JsonElement YamlNodeToJsonElement(YamlNode node)
    {
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms))
        {
            WriteYamlNode(writer, node);
        }

        using var doc = JsonDocument.Parse(ms.ToArray());
        return doc.RootElement.Clone();
    }

    private static void WriteYamlNode(Utf8JsonWriter writer, YamlNode node)
    {
        switch (node)
        {
            case YamlScalarNode scalar:
                WriteYamlScalar(writer, scalar);
                break;

            case YamlSequenceNode seq:
                writer.WriteStartArray();
                foreach (YamlNode child in seq.Children)
                {
                    WriteYamlNode(writer, child);
                }

                writer.WriteEndArray();
                break;

            case YamlMappingNode map:
                writer.WriteStartObject();
                foreach (KeyValuePair<YamlNode, YamlNode> kvp in map.Children)
                {
                    string key = ((YamlScalarNode)kvp.Key).Value ?? "";
                    writer.WritePropertyName(key);
                    WriteYamlNode(writer, kvp.Value);
                }

                writer.WriteEndObject();
                break;
        }
    }

    private static void WriteYamlScalar(Utf8JsonWriter writer, YamlScalarNode scalar)
    {
        if (
            scalar.Style
            is ScalarStyle.SingleQuoted
                or ScalarStyle.DoubleQuoted
                or ScalarStyle.Literal
                or ScalarStyle.Folded
        )
        {
            writer.WriteStringValue(scalar.Value ?? "");
            return;
        }

        string? val = scalar.Value;
        if (val is null or "" or "null" or "Null" or "NULL" or "~")
        {
            writer.WriteNullValue();
        }
        else if (val is "true" or "True" or "TRUE")
        {
            writer.WriteBooleanValue(true);
        }
        else if (val is "false" or "False" or "FALSE")
        {
            writer.WriteBooleanValue(false);
        }
        else if (long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
        {
            writer.WriteNumberValue(l);
        }
        else if (
            double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
            && double.IsFinite(d)
        )
        {
            writer.WriteNumberValue(d);
        }
        else
        {
            writer.WriteStringValue(val);
        }
    }

    public static TheoryData<string, string> DataContextYamlCases() =>
        LoadYamlTheoryData("data_context.yaml", CaseBucket.Active);

    public static TheoryData<string, string> IndexFunctionComplianceGapCases() =>
        LoadYamlTheoryData("index_function.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> NodeResolutionMissingFixtureCases() =>
        LoadYamlTheoryData("node_resolution.yaml", CaseBucket.Active);

    public static TheoryData<string, string> ValidationResultYamlCases() =>
        LoadYamlTheoryData("validation_result.yaml", CaseBucket.Active);

    public static TheoryData<string, string> ValidationResultComplianceGapCases() =>
        LoadYamlTheoryData("validation_result.yaml", CaseBucket.ComplianceGap);

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(DataContextYamlCases))]
    public void ConformanceYaml_DataContext_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        JsonElement args = tc.GetProperty("args");
        string path = args.GetProperty("path").GetString()!;
        string? contextPath =
            args.TryGetProperty("contextPath", out JsonElement cpEl) && cpEl.ValueKind == JsonValueKind.String
                ? cpEl.GetString()
                : null;
        string expectedPath = tc.GetProperty("expect").GetString()!;

        var dataModel = new DataModel();
        var context = new DataContext { DataModel = dataModel, BasePath = contextPath };

        if (expectedPath == "/")
        {
            using var rootDoc = JsonDocument.Parse("""{"__sentinel__":"root-ok"}""");
            dataModel.Apply("/", rootDoc.RootElement);
            Assert.Equal(
                """{"__sentinel__":"root-ok"}""",
                context.DataModel.Resolve(DynamicValue.FromPath(path), context.BasePath)
            );
            return;
        }

        const string Sentinel = "__resolved_sentinel__";
        using var sentinelDoc = JsonDocument.Parse($"\"{Sentinel}\"");
        dataModel.Apply(expectedPath, sentinelDoc.RootElement);
        Assert.Equal(Sentinel, context.DataModel.Resolve(DynamicValue.FromPath(path), context.BasePath));
    }

    // Gap: template child expansion, @index registration/evaluation in FunctionRegistry, and out-of-scope @index rejection in SurfaceManager (target: Phase 2/3).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(IndexFunctionComplianceGapCases))]
    public void ConformanceYaml_IndexFunction_ComplianceGaps(string name, string testCaseJson)
    {
        RunIndexFunctionCase(name, testCaseJson);
    }

    // Missing upstream fixtures: conformance/core/test_data/node/*.yaml (target: future fixture sync; also requires reactive ComponentNode resolver, Phase 3).
    [Theory(Explicit = true)]
    [Trait("Category", "MissingFixture")]
    [MemberData(nameof(NodeResolutionMissingFixtureCases))]
    public void ConformanceYaml_NodeResolution_MissingFixtures(string name, string testCaseJson)
    {
        RunNodeResolutionCase(name, testCaseJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(ValidationResultYamlCases))]
    public void ConformanceYaml_ValidationResult_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        RunValidationResultCase(name, testCaseJson);
    }

    // Gap: BuiltInFunctions.Email returns boolean string instead of structured ValidationResult object, and Surface lacks CheckRule evaluation API (target: Phase 2).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(ValidationResultComplianceGapCases))]
    public void ConformanceYaml_ValidationResult_ComplianceGaps(string name, string testCaseJson)
    {
        RunValidationResultCase(name, testCaseJson);
    }

    private static void RunIndexFunctionCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        var manager = new SurfaceManager();

        foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
        {
            if (step.TryGetProperty("expectError", out JsonElement errEl))
            {
                var ex = Assert.ThrowsAny<Exception>(() =>
                {
                    foreach (JsonElement msg in step.GetProperty("payload").EnumerateArray())
                    {
                        manager.Process(msg);
                    }
                });
                Assert.Contains(errEl.GetProperty("message").GetString()!, ex.Message, StringComparison.OrdinalIgnoreCase);
                return;
            }

            foreach (JsonElement msg in step.GetProperty("payload").EnumerateArray())
            {
                manager.Process(msg);
            }
        }

        Surface? surface = manager.GetSurface("main");
        Assert.NotNull(surface);
        JsonElement expectedComps = tc.GetProperty("expect").GetProperty("surfaces").GetProperty("main").GetProperty("components");
        foreach (JsonProperty compProp in expectedComps.EnumerateObject())
        {
            Assert.True(
                surface.Components.TryGetValue(compProp.Name, out A2UiComponent? comp),
                $"[{name}] Expected expanded template component '{compProp.Name}'; A2Ui.Core SurfaceManager does not expand template children or evaluate @index via FunctionRegistry."
            );
            Assert.NotNull(comp);
            Assert.Equal(compProp.Value.GetProperty("text").GetString(), surface.DataModel.Resolve(comp.Text));
        }
    }

    private static void RunNodeResolutionCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        string fixture = tc.GetProperty("fixture").GetString()!;
        string fixturePath = Path.Combine(s_repoRoot, "conformance", "core", fixture.Replace('/', Path.DirectorySeparatorChar));

        if (name.StartsWith("dynamic_boolean_coercion_", StringComparison.Ordinal))
        {
            JsonElement step = tc.GetProperty("steps")[0];
            JsonElement value = step.GetProperty("value");
            bool expectedBool = step
                .GetProperty("expect")
                .GetProperty("nodes")
                .GetProperty("root")
                .GetProperty("props")
                .GetProperty("value")
                .GetProperty("value")
                .GetBoolean();
            string? input = value.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.String => value.GetString(),
                _ => value.GetRawText(),
            };
            Assert.Equal(expectedBool, BuiltInFunctions.CoerceDynamicBoolean(input));
        }
        else if (name is "dynamic_string_coercion_objects_and_arrays" or "dynamic_string_coercion_numeric_edge_cases")
        {
            AssertDynamicStringCoercionViaDataModel(name, tc);
        }

        Assert.Fail(
            $"[{name}] A2Ui.Core does not implement a reactive ComponentNode resolver (action: resolve_nodes), and fixture '{fixture}' (exists={File.Exists(fixturePath)}) is not present in this repository."
        );
    }

    private static void RunValidationResultCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        var manager = new SurfaceManager();
        var registry = FunctionRegistry.CreateDefault();

        foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
        {
            foreach (JsonElement msg in step.GetProperty("payload").EnumerateArray())
            {
                manager.Process(msg);
            }

            if (step.TryGetProperty("expect", out JsonElement stepExpect))
            {
                AssertValidationSurfaceExpectations(name, manager, registry, stepExpect.GetProperty("surfaces"));
            }
        }

        if (tc.TryGetProperty("expect", out JsonElement expectEl))
        {
            AssertValidationSurfaceExpectations(name, manager, registry, expectEl.GetProperty("surfaces"));
        }
    }

    private static void AssertDynamicStringCoercionViaDataModel(string name, JsonElement tc)
    {
        var dataModel = new DataModel();
        JsonElement steps = tc.GetProperty("steps");
        foreach (JsonElement step in steps.EnumerateArray())
        {
            string op = step.GetProperty("op").GetString()!;
            if (op == "set_data")
            {
                dataModel.Apply(step.GetProperty("path").GetString(), step.GetProperty("value").Clone());
            }
            else if (op == "update_components")
            {
                JsonElement expectedNodes = step.GetProperty("expect").GetProperty("nodes");
                foreach (JsonElement comp in step.GetProperty("components").EnumerateArray())
                {
                    if (!comp.TryGetProperty("text", out JsonElement textEl))
                    {
                        continue;
                    }

                    string path = textEl.GetProperty("path").GetString()!;
                    string? actual = dataModel.Resolve(DynamicValue.FromPath(path));
                    string compId = comp.GetProperty("id").GetString()!;
                    string expected = FindExpectedNodeText(expectedNodes, compId);
                    Assert.True(
                        string.Equals(expected, actual, StringComparison.Ordinal),
                        $"[{name}] DataModel.Resolve('{path}') returned '{actual}', expected '{expected}'."
                    );
                }
            }
        }
    }

    private static string FindExpectedNodeText(JsonElement nodes, string componentId)
    {
        foreach (JsonProperty nodeProp in nodes.EnumerateObject())
        {
            if (
                nodeProp.Value.TryGetProperty("component_id", out JsonElement cidEl)
                && cidEl.GetString() == componentId
                && nodeProp.Value.TryGetProperty("props", out JsonElement propsEl)
                && propsEl.TryGetProperty("text", out JsonElement textEl)
            )
            {
                return textEl.GetProperty("value").GetString()!;
            }
        }

        throw new InvalidOperationException($"Expected node text for component '{componentId}' not found.");
    }

    private static void AssertValidationSurfaceExpectations(
        string name,
        SurfaceManager manager,
        FunctionRegistry registry,
        JsonElement surfacesEl
    )
    {
        foreach (JsonProperty surfaceProp in surfacesEl.EnumerateObject())
        {
            Surface? surface = manager.GetSurface(surfaceProp.Name);
            Assert.NotNull(surface);
            JsonElement expected = surfaceProp.Value;

            if (expected.TryGetProperty("isValid", out JsonElement isValidMap))
            {
                foreach (JsonProperty compEntry in isValidMap.EnumerateObject())
                {
                    List<ValidationResult> results = EvaluateComponentChecks(
                        surface.Components[compEntry.Name],
                        surface.DataModel,
                        registry
                    );
                    bool actualIsValid = !results.Exists(r => !r.Valid && r.Severity == "error");
                    Assert.Equal(compEntry.Value.GetBoolean(), actualIsValid);
                }
            }

            if (expected.TryGetProperty("validationErrors", out JsonElement errorsMap))
            {
                foreach (JsonProperty compEntry in errorsMap.EnumerateObject())
                {
                    List<ValidationResult> results = EvaluateComponentChecks(
                        surface.Components[compEntry.Name],
                        surface.DataModel,
                        registry
                    );
                    string[] actualErrors =
                    [
                        .. results
                            .Where(r => !r.Valid && r.Severity == "error")
                            .Select(r => r.Message ?? ""),
                    ];
                    string[] expectedErrors = [.. compEntry.Value.EnumerateArray().Select(e => e.GetString()!)];
                    Assert.Equal(expectedErrors, actualErrors);
                }
            }

            if (expected.TryGetProperty("validationResults", out JsonElement resultsMap))
            {
                foreach (JsonProperty compEntry in resultsMap.EnumerateObject())
                {
                    List<ValidationResult> actualResults = EvaluateComponentChecks(
                        surface.Components[compEntry.Name],
                        surface.DataModel,
                        registry
                    );
                    JsonElement expectedArray = compEntry.Value;
                    Assert.Equal(expectedArray.GetArrayLength(), actualResults.Count);
                    for (int i = 0; i < actualResults.Count; i++)
                    {
                        AssertValidationResultMatches(name, expectedArray[i], actualResults[i]);
                    }
                }
            }

            if (expected.TryGetProperty("validationResult", out JsonElement singleResultMap))
            {
                foreach (JsonProperty compEntry in singleResultMap.EnumerateObject())
                {
                    List<ValidationResult> actualResults = EvaluateComponentChecks(
                        surface.Components[compEntry.Name],
                        surface.DataModel,
                        registry
                    );
                    Assert.True(actualResults.Count > 0, $"[{name}] Expected validationResult for '{compEntry.Name}'.");
                    AssertValidationResultMatches(name, compEntry.Value, actualResults[0]);
                }
            }
        }
    }

    private static List<ValidationResult> EvaluateComponentChecks(
        A2UiComponent component,
        DataModel dataModel,
        FunctionRegistry registry
    )
    {
        var results = new List<ValidationResult>();
        if (component.Checks is null)
        {
            return results;
        }

        foreach (CheckRule rule in component.Checks)
        {
            string? raw = EvaluateDynamicValue(rule.Condition, dataModel, registry);
            if (TryParseValidationResultObject(raw, out ValidationResult? vr))
            {
                if (!vr.Valid)
                {
                    results.Add(
                        vr with
                        {
                            Message = !string.IsNullOrEmpty(rule.Message) ? rule.Message : vr.Message,
                        }
                    );
                }

                continue;
            }

            if (!BuiltInFunctions.CoerceDynamicBoolean(raw))
            {
                results.Add(
                    new ValidationResult
                    {
                        Valid = false,
                        Message = rule.Message,
                        Severity = "error",
                    }
                );
            }
        }

        return results;
    }

    private static string? EvaluateDynamicValue(DynamicValue dv, DataModel dataModel, FunctionRegistry registry)
    {
        if (dv is DynamicValue.FunctionValue fv)
        {
            var args = new Dictionary<string, string?>(StringComparer.Ordinal);
            if (fv.Call.Args is not null)
            {
                foreach (KeyValuePair<string, JsonElement> kvp in fv.Call.Args)
                {
                    args[kvp.Key] = EvaluateArgElement(kvp.Value, dataModel, registry);
                }
            }

            return registry.Evaluate(fv.Call.Call, args);
        }

        return dataModel.Resolve(dv);
    }

    private static string? EvaluateArgElement(JsonElement el, DataModel dataModel, FunctionRegistry registry)
    {
        if (el.ValueKind == JsonValueKind.Array)
        {
            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms))
            {
                writer.WriteStartArray();
                foreach (JsonElement item in el.EnumerateArray())
                {
                    string? itemRaw = EvaluateArgElement(item, dataModel, registry);
                    WriteStringOrJsonToken(writer, itemRaw);
                }

                writer.WriteEndArray();
            }

            return System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }

        if (el.ValueKind == JsonValueKind.Object)
        {
            DynamicValue? nested = JsonSerializer.Deserialize(el, A2UiJsonUtilities.V10Context.DynamicValue);
            return nested is null ? null : EvaluateDynamicValue(nested, dataModel, registry);
        }

        return el.ValueKind == JsonValueKind.String ? el.GetString() : el.GetRawText();
    }

    private static void WriteStringOrJsonToken(Utf8JsonWriter writer, string? raw)
    {
        if (raw is null)
        {
            writer.WriteNullValue();
            return;
        }

        if (raw.StartsWith('{') || raw.StartsWith('[') || raw is "true" or "false")
        {
            try
            {
                using var parsed = JsonDocument.Parse(raw);
                parsed.RootElement.WriteTo(writer);
                return;
            }
            catch (JsonException)
            {
                // Fall back to string value.
            }
        }

        writer.WriteStringValue(raw);
    }

    private static bool TryParseValidationResultObject(string? raw, [NotNullWhen(true)] out ValidationResult? result)
    {
        result = null;
        if (string.IsNullOrEmpty(raw) || !raw.StartsWith('{'))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(raw);
            if (
                doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("valid", out JsonElement validEl)
                || validEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            )
            {
                return false;
            }

            result = new ValidationResult
            {
                Valid = validEl.GetBoolean(),
                Code =
                    doc.RootElement.TryGetProperty("code", out JsonElement codeEl) && codeEl.ValueKind == JsonValueKind.String
                        ? codeEl.GetString()
                        : null,
                Message =
                    doc.RootElement.TryGetProperty("message", out JsonElement msgEl) && msgEl.ValueKind == JsonValueKind.String
                        ? msgEl.GetString()
                        : null,
                Severity =
                    doc.RootElement.TryGetProperty("severity", out JsonElement sevEl) && sevEl.ValueKind == JsonValueKind.String
                        ? sevEl.GetString()!
                        : "error",
            };
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void AssertValidationResultMatches(string name, JsonElement expected, ValidationResult actual)
    {
        Assert.Equal(expected.GetProperty("valid").GetBoolean(), actual.Valid);
        if (expected.TryGetProperty("code", out JsonElement codeEl))
        {
            Assert.True(
                string.Equals(codeEl.GetString(), actual.Code, StringComparison.Ordinal),
                $"[{name}] Expected ValidationResult.Code '{codeEl.GetString()}', got '{actual.Code}'."
            );
        }

        if (expected.TryGetProperty("message", out JsonElement msgEl))
        {
            Assert.Equal(msgEl.GetString(), actual.Message);
        }

        if (expected.TryGetProperty("severity", out JsonElement sevEl))
        {
            Assert.Equal(sevEl.GetString(), actual.Severity);
        }
    }
}
