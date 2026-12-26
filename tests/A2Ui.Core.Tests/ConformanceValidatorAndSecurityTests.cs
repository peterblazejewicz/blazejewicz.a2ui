using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Blazejewicz.A2Ui.Core.Tests;

/// <summary>
/// Executes upstream <c>conformance/core/validator_*.yaml</c> suites and draft
/// <c>conformance/core/url_security_policy.yaml</c> (PR #4045) checks against
/// production <see cref="SurfaceManager"/>, <see cref="VersionAdapterFactory"/>,
/// and <see cref="BuiltInFunctions.OpenUrl(IReadOnlyDictionary{string, string?}, FunctionEvaluationContext?)"/>.
/// </summary>
public sealed class ConformanceValidatorAndSecurityTests
{
    private static readonly JsonDocumentOptions s_docOptions = new() { MaxDepth = 128 };
    private static readonly JsonWriterOptions s_writerOptions = new() { MaxDepth = 128 };

    // Phase 2+ Core gaps: catalog JSON-Schema validation (component/property/function/theme),
    // full component-graph topology/DAG validation, depth caps (50) in SurfaceManager, and binding JSON Pointer syntax.
    private static readonly HashSet<string> s_v09ValidatorComplianceGaps = new(StringComparer.Ordinal)
    {
        "test_custom_catalog_0_9",
        "test_v09_component_nesting_depth_limit_exceeded_error",
        "test_v09_data_model_nesting_depth_limit_exceeded_error",
        "test_v09_function_argument_schema_mismatch_error",
        "test_v09_incremental_update_circular_reference_error",
        "test_v09_incremental_update_self_reference_error",
        "test_v09_invalid_binding_path_error",
        "test_v09_multiple_component_validation_errors",
        "test_v09_nested_function_calls_past_global_depth_error",
        "test_v09_theme_schema_validation_error",
        "test_v09_topology_circular_reference_error",
        "test_v09_topology_component_id_array_circular_reference_error",
        "test_v09_topology_component_id_array_dangling_reference_error",
        "test_v09_topology_component_id_array_partial_dangling_reference_error",
        "test_v09_topology_dangling_child_reference_error",
        "test_v09_topology_orphaned_component_error",
        "test_v09_topology_plain_string_property_not_treated_as_child_ref",
        "test_v09_topology_self_reference_error",
        "test_v09_topology_structured_array_item_dangling_child_error",
        "test_v09_topology_template_dangling_reference_error",
        "test_v09_unknown_component_property",
        "test_v09_unknown_component_type",
        "test_v09_unknown_nested_function",
    };

    // Phase 2+ Core gaps: catalog JSON-Schema validation, allowedCallers: agentOnly checks in SurfaceManager,
    // full component-graph topology/DAG validation, depth caps (50) in SurfaceManager, binding JSON Pointer syntax,
    // and rejecting @checks on non-checkable components.
    private static readonly HashSet<string> s_v10ValidatorComplianceGaps = new(StringComparer.Ordinal)
    {
        "test_custom_catalog_1_0",
        "test_v10_agent_only_function_cross_catalog_and_nested_error",
        "test_v10_agent_only_function_in_action_error",
        "test_v10_agent_only_function_in_binding_error",
        "test_v10_component_nesting_depth_limit_exceeded_error",
        "test_v10_component_nesting_depth_one_past_limit_error",
        "test_v10_data_model_nesting_depth_limit_exceeded_error",
        "test_v10_incremental_update_circular_reference_error",
        "test_v10_incremental_update_self_reference_error",
        "test_v10_invalid_binding_path_error",
        "test_v10_nested_function_calls_past_global_depth_error",
        "test_v10_topology_circular_reference_error",
        "test_v10_topology_component_id_array_circular_reference_error",
        "test_v10_topology_component_id_array_dangling_reference_error",
        "test_v10_topology_component_id_array_partial_dangling_reference_error",
        "test_v10_topology_dangling_child_reference_error",
        "test_v10_topology_orphaned_component_error",
        "test_v10_topology_plain_string_property_not_treated_as_child_ref",
        "test_v10_topology_self_reference_error",
        "test_v10_topology_structured_array_item_dangling_child_error",
        "test_v10_topology_template_dangling_reference_error",
        "test_v10_unknown_component_type",
        "test_v10_unknown_nested_function",
        "test_v10_validate_at_checks_on_non_checkable_component_error",
    };

    // Draft PR #4045 baseline rows not yet enforced by BuiltInFunctions.OpenUrl (userinfo & non-IPv4 numeric final labels).
    private static readonly HashSet<(string CaseName, string Url)> s_openUrlNavigationBaselineGaps =
    [
        ("baseline_numeric_hosts_must_be_dotted_decimal_ipv4", "https://example.123/page"),
        ("baseline_rejects_userinfo", "https://user:secret@10.0.0.255:8080/page"),
        ("baseline_rejects_userinfo", "https://user@example.com:8443/a?b#c"),
    ];

    public static TheoryData<string, string> ValidatorV09Cases() =>
        LoadYamlTheoryData(
            "validator_v0_9.yaml",
            static tc => !s_v09ValidatorComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> ValidatorV09ComplianceGapCases() =>
        LoadYamlTheoryData(
            "validator_v0_9.yaml",
            static tc => s_v09ValidatorComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> ValidatorV10Cases() =>
        LoadYamlTheoryData(
            "validator_v1_0.yaml",
            static tc => !s_v10ValidatorComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> ValidatorV10ComplianceGapCases() =>
        LoadYamlTheoryData(
            "validator_v1_0.yaml",
            static tc => s_v10ValidatorComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> ValidatorV08DeprecatedCases() =>
        LoadYamlTheoryData("validator_v0_8.yaml", static _ => true);

    public static TheoryData<string, string, bool> UrlSecurityPolicyNavigationBaselineSteps() =>
        LoadOpenUrlNavigationBaselineSteps(includeGaps: false);

    public static TheoryData<string, string, bool> UrlSecurityPolicyNavigationBaselineGapSteps() =>
        LoadOpenUrlNavigationBaselineSteps(includeGaps: true);

    private static TheoryData<string, string, bool> LoadOpenUrlNavigationBaselineSteps(bool includeGaps)
    {
        var data = new TheoryData<string, string, bool>();
        foreach (JsonElement tc in LoadConformanceYamlCases("url_security_policy.yaml"))
        {
            if (tc.GetProperty("action").GetString() != "url_policy_check")
            {
                continue;
            }

            JsonElement policy = tc.GetProperty("policy");
            if (policy.GetProperty("type").GetString() != "permissive")
            {
                continue;
            }

            if (policy.TryGetProperty("allowRelative", out _))
            {
                continue;
            }

            string caseName = tc.GetProperty("name").GetString()!;
            foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
            {
                if (step.GetProperty("context").GetString() != "navigation")
                {
                    continue;
                }

                string url = step.GetProperty("url").GetString()!;
                if (s_openUrlNavigationBaselineGaps.Contains((caseName, url)) != includeGaps)
                {
                    continue;
                }

                bool expectedAllowed = step.GetProperty("expect").ValueKind != JsonValueKind.Null;
                data.Add(caseName, url, expectedAllowed);
            }
        }

        return data;
    }

    public static TheoryData<string, string> UrlSecurityPolicyDraftOnlyCases() =>
        LoadYamlTheoryData(
            "url_security_policy.yaml",
            static tc => tc.GetProperty("name").GetString() != "resolution_open_url_runs_the_baseline_under_the_permissive_policy"
        );

    [Theory]
    [Trait("Category", "Conformance")]
    [Trait("ProtocolVersion", "v0.9")]
    [MemberData(nameof(ValidatorV09Cases))]
    public void ConformanceYaml_ValidatorV09_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteValidatorCase(doc.RootElement);
    }

    // Explicit: pending Phase 2+ Core catalog JSON-Schema, topology/DAG validation, depth caps (50), and binding pointer syntax work.
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [Trait("ProtocolVersion", "v0.9")]
    [MemberData(nameof(ValidatorV09ComplianceGapCases))]
    public void ConformanceYaml_ValidatorV09_ComplianceGaps(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteValidatorCase(doc.RootElement);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(ValidatorV10Cases))]
    public void ConformanceYaml_ValidatorV10_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteValidatorCase(doc.RootElement);
    }

    // Explicit: pending Phase 2+ Core catalog JSON-Schema, allowedCallers checks in SurfaceManager,
    // topology/DAG validation, depth caps (50), binding pointer syntax, and non-checkable @checks rejection.
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(ValidatorV10ComplianceGapCases))]
    public void ConformanceYaml_ValidatorV10_ComplianceGaps(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteValidatorCase(doc.RootElement);
    }

    [Theory]
    [Trait("Category", "DeprecatedV08")]
    [Trait("ProtocolVersion", "v0.8")]
    [MemberData(nameof(ValidatorV08DeprecatedCases))]
    public void ConformanceYaml_ValidatorV08_RejectedAsDeprecated(string name, string testCaseJson)
    {
        // Per specification/versions.json, v0.8 has status "deprecated".
        // These baseline cases verify A2Ui.Core rejects v0.8 version strings and versionless v0.8 envelopes.
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        JsonElement tc = doc.RootElement;

        string protocolVersion = tc.GetProperty("protocolVersion").GetString()!;
        var versionEx = Assert.Throws<A2UiMessageValidationException>(() => VersionAdapterFactory.GetAdapter(protocolVersion));
        Assert.Contains("Unsupported protocol version", versionEx.Message, StringComparison.Ordinal);

        JsonElement firstMessage = tc.GetProperty("steps")[0].GetProperty("messages")[0];
        var sm = new SurfaceManager();
        var msgEx = Assert.Throws<A2UiMessageValidationException>(() => sm.Process(firstMessage.GetRawText()));
        Assert.Contains("Missing required 'version' property", msgEx.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Category", "DraftSpec")]
    [Trait("SpecRef", "PR-4045")]
    [MemberData(nameof(UrlSecurityPolicyNavigationBaselineSteps))]
    public void ConformanceYaml_UrlSecurityPolicy_DraftOpenUrlNavigationBaseline(
        string caseName,
        string url,
        bool expectedAllowed
    )
    {
        ExecuteOpenUrlNavigationBaseline(caseName, url, expectedAllowed);
    }

    // Explicit: DraftSpec (PR #4045) navigation baseline rows not yet enforced by BuiltInFunctions.OpenUrl
    // (userinfo in authority and non-IPv4 numeric final labels).
    [Theory(Explicit = true)]
    [Trait("Category", "DraftSpec")]
    [Trait("SpecRef", "PR-4045")]
    [MemberData(nameof(UrlSecurityPolicyNavigationBaselineGapSteps))]
    public void ConformanceYaml_UrlSecurityPolicy_DraftOpenUrlNavigationBaseline_Gaps(
        string caseName,
        string url,
        bool expectedAllowed
    )
    {
        ExecuteOpenUrlNavigationBaseline(caseName, url, expectedAllowed);
    }

    private static void ExecuteOpenUrlNavigationBaseline(string caseName, string url, bool expectedAllowed)
    {
        var launcher = new RecordingUrlLauncher();
        var args = new Dictionary<string, string?>(StringComparer.Ordinal) { ["url"] = url };
        var ctx = new FunctionEvaluationContext
        {
            CallerRole = FunctionCallerRole.RendererAction,
            UrlLauncher = launcher,
        };

        if (expectedAllowed)
        {
            BuiltInFunctions.OpenUrl(args, ctx);
            Assert.Single(launcher.LaunchedUrls);
        }
        else
        {
            Assert.Throws<A2UiEvaluationException>(() => BuiltInFunctions.OpenUrl(args, ctx));
            Assert.Empty(launcher.LaunchedUrls);
        }

        _ = caseName;
    }

    [Fact]
    [Trait("Category", "DraftSpec")]
    [Trait("SpecRef", "PR-4045")]
    public void ConformanceYaml_UrlSecurityPolicy_DraftOpenUrlResolutionBaseline()
    {
        JsonElement targetCase = default;
        bool found = false;
        foreach (JsonElement tc in LoadConformanceYamlCases("url_security_policy.yaml"))
        {
            if (tc.GetProperty("name").GetString() == "resolution_open_url_runs_the_baseline_under_the_permissive_policy")
            {
                targetCase = tc;
                found = true;
                break;
            }
        }

        Assert.True(found, "Expected case 'resolution_open_url_runs_the_baseline_under_the_permissive_policy' in url_security_policy.yaml.");

        var sm = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError });
        foreach (JsonElement msg in targetCase.GetProperty("messages").EnumerateArray())
        {
            sm.Process(msg.GetRawText());
        }

        Surface? surface = sm.GetSurface("main");
        Assert.NotNull(surface);
        var button = Assert.IsType<ButtonComponent>(surface.Components["root"]);
        FunctionCallValue? call = button.Action?.FunctionCall;
        Assert.NotNull(call);
        Assert.Equal("openUrl", call.Call);

        string url = call.Args!["url"].GetString()!;
        var args = new Dictionary<string, string?>(StringComparer.Ordinal) { ["url"] = url };
        var launcher = new RecordingUrlLauncher();

        // Step 1: userActivation: false must fail before opening URL.
        var activationEx = Assert.Throws<A2UiEvaluationException>(() =>
            BuiltInFunctions.OpenUrl(
                args,
                new FunctionEvaluationContext
                {
                    CallerRole = FunctionCallerRole.RendererPropertyBinding,
                    UrlLauncher = launcher,
                }
            )
        );
        Assert.Contains("activation", activationEx.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(launcher.LaunchedUrls);

        // Step 2: userActivation: true must still reject hostless "https:evil.example".
        Assert.Throws<A2UiEvaluationException>(() =>
            BuiltInFunctions.OpenUrl(
                args,
                new FunctionEvaluationContext
                {
                    CallerRole = FunctionCallerRole.RendererAction,
                    UrlLauncher = launcher,
                }
            )
        );
        Assert.Empty(launcher.LaunchedUrls);
    }

    // Explicit: DraftSpec (upstream PR #4045) — A2Ui.Core intentionally omits UrlPolicy, URL_BLOCKED,
    // allowlist/rewrite, x-a2ui-url-context, and URL redaction (see A2UiErrorCodes.cs).
    // Media URL filtering lives in Blazejewicz.A2Ui.Avalonia.Catalog.MediaSecurityHelper (A2Ui.Avalonia.Tests).
    [Theory(Explicit = true)]
    [Trait("Category", "DraftSpec")]
    [Trait("SpecRef", "PR-4045")]
    [MemberData(nameof(UrlSecurityPolicyDraftOnlyCases))]
    public void ConformanceYaml_UrlSecurityPolicy_DraftPolicyCases(string name, string testCaseJson)
    {
        _ = testCaseJson;
        Assert.Fail(
            $"DraftSpec (upstream PR #4045) case '{name}': A2Ui.Core intentionally omits UrlPolicy, URL_BLOCKED, allowlist/rewrite, x-a2ui-url-context, and URL redaction; media URL filtering lives in Blazejewicz.A2Ui.Avalonia.Catalog.MediaSecurityHelper (A2Ui.Avalonia.Tests)."
        );
    }

    private static void ExecuteValidatorCase(JsonElement tc)
    {
        bool strictMode =
            !tc.TryGetProperty("strictMode", out JsonElement smEl)
            || smEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || smEl.GetBoolean();

        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions
            {
                ErrorHandlingMode = strictMode
                    ? A2UiErrorHandlingMode.ThrowOnError
                    : A2UiErrorHandlingMode.Lenient,
            }
        );
        var reportedErrors = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reportedErrors.Add(err);

        var failures = new List<string>();
        int stepIndex = 0;

        foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
        {
            reportedErrors.Clear();
            Exception? thrown = RunMessageBatch(sm, step.GetProperty("messages"));

            if (step.TryGetProperty("expectError", out JsonElement expectErr))
            {
                string? mismatch = CheckExpectedError(expectErr, thrown, reportedErrors, step.GetProperty("messages"));
                if (mismatch is not null)
                {
                    failures.Add($"Step {stepIndex}: {mismatch}");
                }
            }
            else if (thrown is not null)
            {
                failures.Add($"Step {stepIndex}: Unexpected {thrown.GetType().Name}: {thrown.Message}");
            }

            stepIndex++;
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    private static Exception? RunMessageBatch(SurfaceManager sm, JsonElement messagesEl)
    {
        try
        {
            if (messagesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement msg in messagesEl.EnumerateArray())
                {
                    sm.Process(msg.GetRawText());
                }
            }
            else
            {
                sm.Process(messagesEl.GetRawText());
            }

            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static string? CheckExpectedError(
        JsonElement expectError,
        Exception? thrown,
        List<RendererToAgentMessage> reportedErrors,
        JsonElement messagesEl
    )
    {
        RendererError? lastError = reportedErrors.Count > 0 ? reportedErrors[^1].Error : null;
        if (thrown is null && lastError is null)
        {
            return $"Expected error ({expectError.GetRawText()}) but validation succeeded without exception or ErrorReported.";
        }

        if (expectError.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string actualMessage = lastError?.Message ?? thrown?.Message ?? "";

        if (
            expectError.TryGetProperty("rendererError", out JsonElement reEl)
            && reEl.ValueKind == JsonValueKind.Object
            && reEl.TryGetProperty("error", out JsonElement errEl)
            && errEl.ValueKind == JsonValueKind.Object
        )
        {
            if (
                errEl.TryGetProperty("code", out JsonElement codeEl)
                && codeEl.ValueKind == JsonValueKind.String
                && lastError is not null
                && lastError.Code != codeEl.GetString()
            )
            {
                return $"Expected RendererError code '{codeEl.GetString()}', got '{lastError.Code}' (message: {lastError.Message}).";
            }

            if (
                errEl.TryGetProperty("surfaceId", out JsonElement sidEl)
                && sidEl.ValueKind == JsonValueKind.String
                && lastError is not null
                && lastError.SurfaceId != sidEl.GetString()
            )
            {
                return $"Expected RendererError surfaceId '{sidEl.GetString()}', got '{lastError.SurfaceId}'.";
            }
        }

        // Prevent false positives where an unknown-surface error masks missing path-syntax validation
        // on standalone updateDataModel cases that omit createSurface.
        bool isGenericValidationExpectation =
            expectError.TryGetProperty("category", out JsonElement catEl)
            && catEl.GetString() == "ValidationError"
            && !expectError.TryGetProperty("rendererError", out _)
            && !expectError.TryGetProperty("details", out _)
            && !expectError.TryGetProperty("message", out _);

        if (
            isGenericValidationExpectation
            && messagesEl.ValueKind == JsonValueKind.Array
            && messagesEl.GetArrayLength() == 1
            && messagesEl[0].TryGetProperty("updateDataModel", out _)
            && actualMessage.Contains("unknown surface", StringComparison.OrdinalIgnoreCase)
        )
        {
            return $"Rejected for unknown surface rather than path validation: '{actualMessage}'.";
        }

        return null;
    }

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

    private static List<JsonElement> LoadConformanceYamlCases(string fileName)
    {
        string path = Path.Combine(FindRepoRoot(), "conformance", "core", fileName);
        var yaml = new YamlStream();
        using var reader = new StringReader(File.ReadAllText(path));
        yaml.Load(reader);

        var rootSeq = (YamlSequenceNode)yaml.Documents[0].RootNode;
        var cases = new List<JsonElement>(rootSeq.Children.Count);
        foreach (YamlNode item in rootSeq.Children)
        {
            cases.Add(YamlNodeToJsonElement(item));
        }

        return cases;
    }

    private static TheoryData<string, string> LoadYamlTheoryData(string fileName, Func<JsonElement, bool> predicate)
    {
        var data = new TheoryData<string, string>();
        foreach (JsonElement testCase in LoadConformanceYamlCases(fileName))
        {
            if (predicate(testCase))
            {
                data.Add(testCase.GetProperty("name").GetString()!, testCase.GetRawText());
            }
        }

        return data;
    }

    private static JsonElement YamlNodeToJsonElement(YamlNode node)
    {
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms, s_writerOptions))
        {
            WriteYamlNode(writer, node);
        }

        using var doc = JsonDocument.Parse(ms.ToArray(), s_docOptions);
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
            && !double.IsInfinity(d)
            && !double.IsNaN(d)
        )
        {
            writer.WriteNumberValue(d);
        }
        else
        {
            writer.WriteStringValue(val);
        }
    }

    private sealed class RecordingUrlLauncher : IUrlLauncher
    {
        public List<string> LaunchedUrls { get; } = [];

        public System.Threading.Tasks.ValueTask OpenAsync(
            Uri url,
            bool hasUserActivation,
            System.Threading.CancellationToken cancellationToken = default
        )
        {
            this.LaunchedUrls.Add(url.AbsoluteUri);
            return System.Threading.Tasks.ValueTask.CompletedTask;
        }
    }
}
