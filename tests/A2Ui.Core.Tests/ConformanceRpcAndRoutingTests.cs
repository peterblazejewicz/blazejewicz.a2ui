using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class ConformanceRpcAndRoutingTests
{
    private enum CaseBucket
    {
        Active,
        MissingFixture,
        ComplianceGap,
    }

    private static readonly string s_repoRoot = FindRepoRoot();

    // Cases blocked by unsynced upstream fixture paths (specification/v0_8/, catalogs/basic/v0_9/, conformance/test_data/catalogs/).
    private static readonly HashSet<string> s_missingFixtureCases = new(StringComparer.Ordinal)
    {
        // agent_to_renderer.yaml (1)
        "test_v08_agent_to_renderer_schema_matches_specification",
        // error_responses.yaml (1)
        "test_error_response_create_surface_incompatible_catalog_version",
        // add_catalog.yaml (4)
        "test_add_catalog_resolves_later_create_surface",
        "test_add_catalog_propagates_to_earlier_compatible_surface",
        "test_add_catalog_does_not_leak_incompatible_version_to_active_surface",
        "test_add_catalog_rejects_held_catalog_id",
    };

    // Cases blocked by unimplemented multi-phase A2Ui.Core features (reactive agent_function_routing router,
    // schema export, component-graph DAG/cycle/orphan checks, field-level error pointers, prototype-pollution/JSON-pointer checks,
    // RPC parameter schemas, catalog version tracking, and caller-supplied callIds).
    private static readonly HashSet<string> s_complianceGapCases = new(StringComparer.Ordinal)
    {
        // agent_to_renderer.yaml (3)
        "test_v09_agent_to_renderer_schema_matches_specification",
        "test_v091_agent_to_renderer_schema_matches_specification",
        "test_v10_agent_to_renderer_schema_matches_specification",
        // error_responses.yaml (14)
        "test_error_response_call_renderer_function_missing_call_function",
        "test_error_response_call_renderer_function_missing_catalog_id",
        "test_error_response_call_renderer_function_non_object_args",
        "test_error_response_create_surface_invalid_theme_property",
        "test_error_response_delete_surface_missing_surface_id",
        "test_error_response_update_components_circular_reference",
        "test_error_response_update_components_dangling_child_strict",
        "test_error_response_update_components_extra_forbidden_property",
        "test_error_response_update_components_invalid_property_type",
        "test_error_response_update_components_invalid_uax31_id",
        "test_error_response_update_components_orphaned_component_strict",
        "test_error_response_update_components_unknown_type_strict",
        "test_error_response_update_data_model_invalid_json_pointer",
        "test_error_response_update_data_model_prototype_pollution",
        // rpc_functions.yaml (15)
        "test_rpc_call_agent_function_dispatch",
        "test_rpc_call_agent_function_disposed",
        "test_rpc_call_agent_function_duplicate_call_id_error",
        "test_rpc_call_agent_function_late_response_after_dispose_ignored",
        "test_rpc_call_renderer_function_format_string_arg_inherits_catalog",
        "test_rpc_call_renderer_function_invalid_argument_schema",
        "test_rpc_call_renderer_function_invalid_payload_missing_call_function",
        "test_rpc_call_renderer_function_invalid_payload_non_object_args",
        "test_rpc_call_renderer_function_protocol_version_mismatch",
        "test_rpc_call_renderer_function_unregistered_catalog",
        "test_rpc_ui_action_agent_error_halts_pipeline",
        "test_rpc_ui_action_missing_local_function_fallback_to_agent",
        "test_rpc_ui_binding_agent_error_resolves_null",
        "test_rpc_ui_binding_triggers_call_agent_function_async_resolution",
        "test_rpc_ui_check_agent_error_invalidates_rule",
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
            bool matches = fileName == "agent_function_routing.yaml"
                ? bucket == CaseBucket.ComplianceGap
                : bucket switch
                {
                    CaseBucket.MissingFixture => s_missingFixtureCases.Contains(name),
                    CaseBucket.ComplianceGap => s_complianceGapCases.Contains(name),
                    _ => !s_missingFixtureCases.Contains(name) && !s_complianceGapCases.Contains(name),
                };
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

    public static TheoryData<string, string> AgentFunctionRoutingComplianceGapCases() =>
        LoadYamlTheoryData("agent_function_routing.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> AgentToRendererMissingFixtureCases() =>
        LoadYamlTheoryData("agent_to_renderer.yaml", CaseBucket.MissingFixture);

    public static TheoryData<string, string> AgentToRendererComplianceGapCases() =>
        LoadYamlTheoryData("agent_to_renderer.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> ErrorResponsesYamlCases() =>
        LoadYamlTheoryData("error_responses.yaml", CaseBucket.Active);

    public static TheoryData<string, string> ErrorResponsesMissingFixtureCases() =>
        LoadYamlTheoryData("error_responses.yaml", CaseBucket.MissingFixture);

    public static TheoryData<string, string> ErrorResponsesComplianceGapCases() =>
        LoadYamlTheoryData("error_responses.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> RpcFunctionsYamlCases() =>
        LoadYamlTheoryData("rpc_functions.yaml", CaseBucket.Active);

    public static TheoryData<string, string> RpcFunctionsComplianceGapCases() =>
        LoadYamlTheoryData("rpc_functions.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> AddCatalogMissingFixtureCases() =>
        LoadYamlTheoryData("add_catalog.yaml", CaseBucket.MissingFixture);

    // Gap: automatic reactive binding/check/action fallback routing to callAgentFunction (dedup, caching, schema-only defaults, ordered event-context resolution) (target: Phase 3).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(AgentFunctionRoutingComplianceGapCases))]
    public void ConformanceYaml_AgentFunctionRouting_ComplianceGaps(string name, string testCaseJson)
    {
        RunAgentFunctionRoutingCase(name, testCaseJson);
    }

    // Missing upstream fixture: specification/v0_8/json/server_to_client.json (target: future fixture sync; also lacks schema-export API).
    [Theory(Explicit = true)]
    [Trait("Category", "MissingFixture")]
    [MemberData(nameof(AgentToRendererMissingFixtureCases))]
    public void ConformanceYaml_AgentToRenderer_MissingFixtures(string name, string testCaseJson)
    {
        RunAgentToRendererCase(name, testCaseJson);
    }

    // Gap: agent_to_renderer / server_to_client JSON Schema export from A2Ui.Core DTO models (target: Phase 3).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(AgentToRendererComplianceGapCases))]
    public void ConformanceYaml_AgentToRenderer_ComplianceGaps(string name, string testCaseJson)
    {
        RunAgentToRendererCase(name, testCaseJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(ErrorResponsesYamlCases))]
    public void ConformanceYaml_ErrorResponses_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        RunErrorResponsesCase(name, testCaseJson);
    }

    // Missing upstream fixture: catalogs/basic/v0_9/catalog.json (target: future fixture sync; also lacks catalog version metadata on SurfaceManagerOptions).
    [Theory(Explicit = true)]
    [Trait("Category", "MissingFixture")]
    [MemberData(nameof(ErrorResponsesMissingFixtureCases))]
    public void ConformanceYaml_ErrorResponses_MissingFixtures(string name, string testCaseJson)
    {
        RunErrorResponsesCase(name, testCaseJson);
    }

    // Gap: component-graph DAG/cycle/orphan checks, field-level JSON Pointer paths, prototype-pollution/JSON-pointer checks, theme validation, and structured INVALID_FUNCTION_CALL / deleteSurface error emission (target: Phase 2).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(ErrorResponsesComplianceGapCases))]
    public void ConformanceYaml_ErrorResponses_ComplianceGaps(string name, string testCaseJson)
    {
        RunErrorResponsesCase(name, testCaseJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(RpcFunctionsYamlCases))]
    public async Task ConformanceYaml_RpcFunctions_MatchesExpectedOutcomeAsync(string name, string testCaseJson)
    {
        await RunRpcFunctionsCaseAsync(name, testCaseJson);
    }

    // Gap: reactive UI binding/check/action fallback router, caller-supplied functionCallId, Dispose error code (CANCELLED vs DISPOSED), FunctionDefinition parameter schema validation, catalog version tracking, and formatString catalog inheritance (target: Phase 2/3).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(RpcFunctionsComplianceGapCases))]
    public async Task ConformanceYaml_RpcFunctions_ComplianceGapsAsync(string name, string testCaseJson)
    {
        await RunRpcFunctionsCaseAsync(name, testCaseJson);
    }

    // Missing upstream fixtures: conformance/test_data/catalogs/*.json (target: future fixture sync; SurfaceManager also lacks AddCatalog API, Phase 2).
    [Theory(Explicit = true)]
    [Trait("Category", "MissingFixture")]
    [MemberData(nameof(AddCatalogMissingFixtureCases))]
    public void ConformanceYaml_AddCatalog_MissingFixtures(string name, string testCaseJson)
    {
        RunAddCatalogCase(name, testCaseJson);
    }

    private static void RunAgentFunctionRoutingCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        string protocolVersion = tc.GetProperty("protocolVersion").GetString()!;

        using var rpc = new RpcHandler();
        var manager = new SurfaceManager();
        rpc.AttachTo(manager);

        foreach (JsonElement catalog in tc.GetProperty("catalogs").EnumerateArray())
        {
            string catalogId = catalog.GetProperty("catalogId").GetString()!;
            rpc.RegisterCatalog(catalogId);
            if (catalog.TryGetProperty("localFunctions", out JsonElement localFns))
            {
                var registry = FunctionRegistry.CreateDefault();
                foreach (JsonElement fnEl in localFns.EnumerateArray())
                {
                    string fnName = fnEl.GetString()!;
                    rpc.RegisterFunction(
                        new FunctionDefinition
                        {
                            Name = fnName,
                            CatalogId = catalogId,
                            AllowedCallers = AllowedCallers.RendererOnly,
                            Implementation = args => registry.Evaluate(fnName, args),
                        }
                    );
                }
            }
        }

        JsonElement surfaceEl = tc.GetProperty("surface");
        string? defaultCatalogId = GetOptionalString(surfaceEl, "catalogId");
        if (protocolVersion == A2UiProtocol.Version10)
        {
            manager.Process(
                new AgentToRendererMessage
                {
                    Version = A2UiProtocol.Version10,
                    CreateSurface = new CreateSurface
                    {
                        SurfaceId = "main",
                        CatalogId = defaultCatalogId,
                        DataModel = tc.TryGetProperty("dataModel", out JsonElement dmEl) ? dmEl.Clone() : null,
                    },
                }
            );
        }
        else
        {
            manager.Process(
                new A2UiMessage
                {
                    Version = protocolVersion,
                    CreateSurface = new CreateSurface { SurfaceId = "main", CatalogId = defaultCatalogId },
                }
            );
        }

        if (name == "test_agent_routing_implemented_function_runs_locally")
        {
            var registry = FunctionRegistry.CreateDefault();
            var outbound = new List<RendererToAgentMessage>();
            rpc.MessageOutbound += outbound.Add;
            string? value = registry.Evaluate(
                "formatString",
                new Dictionary<string, string?>(StringComparer.Ordinal) { ["value"] = "Hello" }
            );
            Assert.Empty(outbound);
            Assert.Equal("Hello", value);
            return;
        }

        Assert.Fail(
            $"[{name}] A2Ui.Core does not implement automatic reactive binding/check/action fallback routing to callAgentFunction (in-flight dedup, canonical cache, schema-only arg parsing/defaults, ordered event-context resolution, or userMessage validation) on SurfaceManager/RpcHandler."
        );
    }

    private static void RunAgentToRendererCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        string expectFile = doc.RootElement.GetProperty("expectFile").GetString()!;
        Assert.Fail(
            $"[{name}] A2Ui.Core does not implement agent_to_renderer schema generation from DTO models to compare against '{expectFile}'."
        );
    }

    private static void RunErrorResponsesCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;

        if (tc.TryGetProperty("catalogPaths", out JsonElement catalogPathsEl))
        {
            foreach (JsonElement cp in catalogPathsEl.EnumerateArray())
            {
                string relPath = cp.GetString()!;
                string fullPath = Path.Combine(s_repoRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(fullPath))
                {
                    Assert.Fail(
                        $"[{name}] Required catalog fixture '{relPath}' is not present in this repository."
                    );
                }
            }
        }

        bool strictMode = !tc.TryGetProperty("strictMode", out JsonElement smEl) || smEl.GetBoolean();
        var options = new SurfaceManagerOptions { StrictMode = strictMode, ReportErrorsOnly = true };
        if (name == "test_error_response_create_surface_unknown_catalog_id")
        {
            options.RegisteredCatalogIds = new HashSet<string>(StringComparer.Ordinal)
            {
                A2UiProtocol.BasicCatalogIdV10,
            };
        }

        Dictionary<string, CatalogComponentConstraint>? constraints = null;
        if (tc.TryGetProperty("catalog", out JsonElement catalogEl))
        {
            constraints = CatalogSchemaDefinition.FromJson(catalogEl).Components;
        }

        var manager = new SurfaceManager(options: options);
        var errors = new List<RendererToAgentMessage>();
        manager.ErrorReported += (_, err) => errors.Add(err);

        if (tc.TryGetProperty("steps", out JsonElement stepsEl))
        {
            foreach (JsonElement step in stepsEl.EnumerateArray())
            {
                ProcessErrorResponsePayload(manager, step.GetProperty("payload"), constraints);
            }

            Assert.Empty(errors);
            return;
        }

        ProcessErrorResponsePayload(manager, tc.GetProperty("payload"), constraints);

        JsonElement expectedErr = tc.GetProperty("expectError").GetProperty("rendererError");
        Assert.True(
            errors.Count > 0,
            $"[{name}] Expected rendererError '{expectedErr.GetProperty("error").GetProperty("code").GetString()}', but no error was emitted."
        );
        AssertRendererErrorMatches(expectedErr, errors[0]);
    }

    private static async Task RunRpcFunctionsCaseAsync(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        JsonElement args = tc.GetProperty("args");

        if (args.TryGetProperty("uiBindingScenario", out _) || args.TryGetProperty("uiActionFallbackScenario", out _))
        {
            Assert.Fail(
                $"[{name}] A2Ui.Core does not implement reactive UI binding / check-rule / action-pipeline callAgentFunction fallback routing on SurfaceManager."
            );
            return;
        }

        if (args.TryGetProperty("outboundCall", out _))
        {
            await ExecuteOutboundRpcCaseAsync(name, tc, args).ConfigureAwait(true);
            return;
        }

        ExecuteInboundRpcCase(name, tc, args);
    }

    private static void RunAddCatalogCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        _ = doc.RootElement;
        Assert.Fail(
            $"[{name}] A2Ui.Core SurfaceManager does not implement AddCatalog(...), and conformance/test_data/catalogs/*.json fixtures are not present in this repository."
        );
    }

    private static void ProcessErrorResponsePayload(
        SurfaceManager manager,
        JsonElement payload,
        Dictionary<string, CatalogComponentConstraint>? constraints
    )
    {
        foreach (JsonElement msg in payload.EnumerateArray())
        {
            manager.Process(msg);
            if (
                constraints is { Count: > 0 }
                && msg.TryGetProperty("createSurface", out JsonElement csEl)
                && csEl.TryGetProperty("surfaceId", out JsonElement sidEl)
                && sidEl.ValueKind == JsonValueKind.String
                && manager.GetSurface(sidEl.GetString()!) is { } surface
            )
            {
                surface.ComponentConstraints = constraints;
            }
        }
    }

    private static void AssertRendererErrorMatches(JsonElement expectedEnvelope, RendererToAgentMessage actualEnvelope)
    {
        Assert.Equal(expectedEnvelope.GetProperty("version").GetString(), actualEnvelope.Version);
        Assert.NotNull(actualEnvelope.Error);

        JsonElement expErr = expectedEnvelope.GetProperty("error");
        RendererError actErr = actualEnvelope.Error;

        Assert.Equal(expErr.GetProperty("code").GetString(), actErr.Code);

        if (expErr.TryGetProperty("surfaceId", out JsonElement sidEl))
        {
            Assert.Equal(sidEl.GetString(), actErr.SurfaceId);
        }

        if (expErr.TryGetProperty("functionCallId", out JsonElement callIdEl))
        {
            Assert.Null(actErr.SurfaceId);
            Assert.Equal(callIdEl.GetString(), actErr.FunctionCallId);
        }

        if (expErr.TryGetProperty("path", out JsonElement pathEl))
        {
            Assert.Equal(pathEl.GetString(), actErr.Path);
        }

        if (expErr.TryGetProperty("message", out JsonElement msgEl))
        {
            Assert.Contains(
                msgEl.GetString()!,
                actErr.Message,
                StringComparison.OrdinalIgnoreCase
            );
        }
    }

    private static void ExecuteInboundRpcCase(string name, JsonElement tc, JsonElement args)
    {
        using var rpc = new RpcHandler();
        var manager = new SurfaceManager();
        rpc.AttachTo(manager);

        string messageCatalogId =
            GetOptionalString(args, "catalogId")
            ?? ExtractCallCatalogId(args);
        if (!string.IsNullOrEmpty(messageCatalogId) && messageCatalogId != "non_existent_catalog")
        {
            rpc.RegisterCatalog(messageCatalogId);
        }

        if (args.TryGetProperty("surfaceId", out JsonElement sidEl) && sidEl.GetString() is { } sid)
        {
            manager.Process(
                new AgentToRendererMessage
                {
                    Version = A2UiProtocol.Version10,
                    CreateSurface = new CreateSurface
                    {
                        SurfaceId = sid,
                        CatalogId = string.IsNullOrEmpty(messageCatalogId) ? "basic" : messageCatalogId,
                        DataModel = args.TryGetProperty("dataModel", out JsonElement dmEl) ? dmEl.Clone() : null,
                    },
                }
            );
        }

        if (args.TryGetProperty("functionMetadata", out JsonElement fmEl))
        {
            foreach (JsonProperty prop in fmEl.EnumerateObject())
            {
                if (prop.Value.TryGetProperty("parameters", out _))
                {
                    Assert.Fail(
                        $"[{name}] FunctionDefinition in A2Ui.Core does not support JSON Schema 'parameters' validation."
                    );
                }

                string fnCatalogId = GetOptionalString(prop.Value, "catalogId") ?? messageCatalogId;
                RegisterRpcTestFunction(rpc, prop.Name, fnCatalogId, prop.Value);
            }
        }

        if (args.TryGetProperty("catalogVersion", out JsonElement cvEl) && cvEl.GetString() != A2UiProtocol.Version10)
        {
            Assert.Fail(
                $"[{name}] RpcHandler.RegisterCatalog does not track catalog protocol versions to reject version mismatch '{cvEl.GetString()}' vs '1.0'."
            );
        }

        JsonElement messageEl = args.GetProperty("message");
        JsonElement expect = tc.GetProperty("expect");
        bool userActivation =
            args.TryGetProperty("userActivationPresent", out JsonElement uaEl) && uaEl.GetBoolean();

        if (messageEl.TryGetProperty("agentFunctionResponse", out JsonElement afrEl))
        {
            var response = JsonSerializer.Deserialize(afrEl, A2UiJsonUtilities.V10Context.FunctionResponse)!;
            Assert.False(rpc.HandleAgentFunctionResponse(response));
            Assert.True(expect.GetProperty("response").ValueKind == JsonValueKind.Null);
            return;
        }

        if (expect.TryGetProperty("error", out JsonElement expectErr))
        {
            var adapter = new V10VersionAdapter();
            Exception ex = Assert.ThrowsAny<Exception>(() => adapter.AdaptAgentToRenderer(messageEl));
            if (expectErr.TryGetProperty("message", out JsonElement msgEl))
            {
                Assert.Contains(msgEl.GetString()!, ex.Message, StringComparison.OrdinalIgnoreCase);
            }

            if (expectErr.TryGetProperty("code", out _))
            {
                Assert.Fail(
                    $"[{name}] V10VersionAdapter throws {ex.GetType().Name} ('{ex.Message}') without emitting structured RendererError code '{expectErr.GetProperty("code").GetString()}' and functionCallId '{GetOptionalString(expectErr, "functionCallId")}'."
                );
            }

            return;
        }

        var crf = JsonSerializer.Deserialize(
            messageEl.GetProperty("callRendererFunction"),
            A2UiJsonUtilities.V10Context.CallRendererFunction
        )!;
        RendererToAgentMessage actual = rpc.HandleCallRendererFunction(crf, userActivationPresent: userActivation);
        JsonElement expectedResp = expect.GetProperty("response").GetProperty("rendererFunctionResponse");

        Assert.NotNull(actual.RendererFunctionResponse);
        Assert.Equal(expectedResp.GetProperty("functionCallId").GetString(), actual.RendererFunctionResponse.FunctionCallId);

        if (expectedResp.TryGetProperty("error", out JsonElement expErr))
        {
            Assert.NotNull(actual.RendererFunctionResponse.Error);
            Assert.Equal(expErr.GetProperty("code").GetString(), actual.RendererFunctionResponse.Error.Code);
            Assert.Contains(
                expErr.GetProperty("message").GetString()!,
                actual.RendererFunctionResponse.Error.Message,
                StringComparison.OrdinalIgnoreCase
            );
            return;
        }

        Assert.Null(actual.RendererFunctionResponse.Error);
        Assert.NotNull(actual.RendererFunctionResponse.Value);
        AssertJsonElementsEquivalent(expectedResp.GetProperty("value"), actual.RendererFunctionResponse.Value.Value);
    }

    private static async Task ExecuteOutboundRpcCaseAsync(string name, JsonElement tc, JsonElement args)
    {
        using var rpc = new RpcHandler();
        var outbound = new List<RendererToAgentMessage>();
        bool hasListener = !args.TryGetProperty("outboundListener", out JsonElement olEl) || olEl.GetBoolean();
        if (hasListener)
        {
            rpc.MessageOutbound += outbound.Add;
        }

        JsonElement ocEl = args.GetProperty("outboundCall");
        string surfaceId = ocEl.GetProperty("surfaceId").GetString()!;
        var callFn = JsonSerializer.Deserialize(
            ocEl.GetProperty("callFunction"),
            A2UiJsonUtilities.V10Context.FunctionCallValue
        )!;
        TimeSpan? timeout = ocEl.TryGetProperty("timeoutMs", out JsonElement tmEl)
            ? TimeSpan.FromMilliseconds(tmEl.GetDouble())
            : null;

        if (args.TryGetProperty("secondOutboundCall", out _))
        {
            Assert.Fail(
                $"[{name}] RpcHandler.InvokeAgentFunctionAsync generates its own GUID functionCallId and cannot accept or reject a duplicate caller-supplied functionCallId."
            );
            return;
        }

        if (args.TryGetProperty("inboundResponse", out JsonElement irEl))
        {
            Task<FunctionResponse> callTask = rpc.InvokeAgentFunctionAsync(surfaceId, callFn, CancellationToken.None, timeout);
            Assert.Single(outbound);
            string generatedId = outbound[0].CallAgentFunction!.FunctionCallId;
            JsonElement irBody = irEl.GetProperty("agentFunctionResponse");
            var response = new FunctionResponse
            {
                FunctionCallId = generatedId,
                Value = irBody.TryGetProperty("value", out JsonElement valEl) ? valEl.Clone() : null,
            };
            Assert.True(rpc.HandleAgentFunctionResponse(response));
            FunctionResponse settled = await callTask.ConfigureAwait(false);
            AssertJsonElementsEquivalent(tc.GetProperty("expect").GetProperty("result"), settled.Value!.Value);
            if (tc.GetProperty("expect").TryGetProperty("correlatedCallId", out JsonElement expectedIdEl))
            {
                Assert.Equal(expectedIdEl.GetString(), generatedId);
            }

            return;
        }

        if (!hasListener)
        {
            var ex = await Assert
                .ThrowsAsync<InvalidOperationException>(
                    () => rpc.InvokeAgentFunctionAsync(surfaceId, callFn, CancellationToken.None, timeout)
                )
                .ConfigureAwait(false);
            Assert.Contains("NO_LISTENER", ex.Message, StringComparison.OrdinalIgnoreCase);
            return;
        }

        string? afterCall = GetOptionalString(args, "afterCall");
        if (afterCall == "cancel")
        {
            Task<FunctionResponse> cancelTask = rpc.InvokeAgentFunctionAsync(surfaceId, callFn, CancellationToken.None, timeout);
            rpc.CancelSurfaceCalls(surfaceId);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelTask).ConfigureAwait(false);
            return;
        }

        if (afterCall == "dispose")
        {
            Task<FunctionResponse> inFlight = rpc.InvokeAgentFunctionAsync(surfaceId, callFn, CancellationToken.None, timeout);
            string generatedId = outbound[0].CallAgentFunction!.FunctionCallId;
            rpc.Dispose();
            Exception inFlightEx = await Assert.ThrowsAnyAsync<Exception>(() => inFlight).ConfigureAwait(false);
            if (args.TryGetProperty("lateInboundResponse", out JsonElement lateEl))
            {
                var lateResp = new FunctionResponse
                {
                    FunctionCallId = generatedId,
                    Value = lateEl.GetProperty("agentFunctionResponse").GetProperty("value").Clone(),
                };
                Assert.False(rpc.HandleAgentFunctionResponse(lateResp));
            }

            await Assert
                .ThrowsAsync<ObjectDisposedException>(
                    () => rpc.InvokeAgentFunctionAsync(surfaceId, callFn, CancellationToken.None, timeout)
                )
                .ConfigureAwait(false);

            string expectedInFlightCode = tc.GetProperty("expect").GetProperty("inFlightError").GetProperty("code").GetString()!;
            Assert.Contains(expectedInFlightCode, inFlightEx.Message, StringComparison.OrdinalIgnoreCase);
            return;
        }

        if (timeout.HasValue)
        {
            Task<FunctionResponse> timeoutTask = rpc.InvokeAgentFunctionAsync(surfaceId, callFn, CancellationToken.None, timeout);
            string generatedId = outbound[0].CallAgentFunction!.FunctionCallId;
            await Assert.ThrowsAsync<TimeoutException>(() => timeoutTask).ConfigureAwait(false);
            if (args.TryGetProperty("lateInboundResponse", out JsonElement lateTimeoutEl))
            {
                var lateResp = new FunctionResponse
                {
                    FunctionCallId = generatedId,
                    Value = lateTimeoutEl.GetProperty("agentFunctionResponse").GetProperty("value").Clone(),
                };
                Assert.False(rpc.HandleAgentFunctionResponse(lateResp));
            }
        }
    }

    private static void RegisterRpcTestFunction(
        RpcHandler rpc,
        string name,
        string catalogId,
        JsonElement metadata
    )
    {
        AllowedCallers callers = GetOptionalString(metadata, "allowedCallers") switch
        {
            "agentOnly" => AllowedCallers.AgentOnly,
            "rendererOrAgent" => AllowedCallers.RendererOrAgent,
            _ => AllowedCallers.RendererOnly,
        };
        bool reqActivation =
            metadata.TryGetProperty("requiresUserActivation", out JsonElement ruaEl)
            && ruaEl.GetBoolean();

        Func<IReadOnlyDictionary<string, string?>, string?> impl = name switch
        {
            "playMedia" => _ => """{"playing":true,"timestamp":0}""",
            "failingFunction" => _ => throw new InvalidOperationException("boom"),
            "syncState" => _ => null,
            "agentSecret" => _ => "AGENT_OK",
            "tagValue" => args => $"tagged:{args.GetValueOrDefault("value")}",
            "renderTemplate" => args => EvaluateTemplateString(args.GetValueOrDefault("value")),
            "echoArgs" => SerializeEchoArgs,
            _ => _ => null,
        };

        rpc.RegisterFunction(
            new FunctionDefinition
            {
                Name = name,
                CatalogId = string.IsNullOrEmpty(catalogId) ? null : catalogId,
                ReturnType = name is "playMedia" or "echoArgs" ? "object" : "string",
                AllowedCallers = callers,
                RequiresUserActivation = reqActivation,
                Implementation = impl,
            }
        );
    }

    private static string SerializeEchoArgs(IReadOnlyDictionary<string, string?> args)
    {
        using var ms = new MemoryStream();
        using (var writer = new Utf8JsonWriter(ms))
        {
            writer.WriteStartObject();
            foreach (KeyValuePair<string, string?> kvp in args)
            {
                writer.WritePropertyName(kvp.Key);
                if (kvp.Value is null)
                {
                    writer.WriteNullValue();
                }
                else if (kvp.Value.StartsWith('{') || kvp.Value.StartsWith('['))
                {
                    using var nested = JsonDocument.Parse(kvp.Value);
                    nested.RootElement.WriteTo(writer);
                }
                else
                {
                    writer.WriteStringValue(kvp.Value);
                }
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    private static string EvaluateTemplateString(string? template)
    {
        if (string.IsNullOrEmpty(template))
        {
            return "";
        }

        var parser = new ExpressionParser();
        IReadOnlyList<ExpressionToken> tokens = parser.Parse(template);
        return string.Concat(tokens.Select(t => t is LiteralToken lit ? lit.Value : ""));
    }

    private static string ExtractCallCatalogId(JsonElement args)
    {
        if (
            args.TryGetProperty("message", out JsonElement msgEl)
            && msgEl.TryGetProperty("callRendererFunction", out JsonElement crfEl)
            && crfEl.TryGetProperty("callFunction", out JsonElement cfEl)
            && cfEl.TryGetProperty("catalogId", out JsonElement catEl)
            && catEl.ValueKind == JsonValueKind.String
        )
        {
            return catEl.GetString()!;
        }

        return "";
    }

    private static string? GetOptionalString(JsonElement obj, string propertyName) =>
        obj.TryGetProperty(propertyName, out JsonElement el) && el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    private static void AssertJsonElementsEquivalent(JsonElement expected, JsonElement actual)
    {
        Assert.Equal(expected.ValueKind, actual.ValueKind);
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                Dictionary<string, JsonElement> expProps = expected
                    .EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                Dictionary<string, JsonElement> actProps = actual
                    .EnumerateObject()
                    .ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                Assert.Equal(expProps.Count, actProps.Count);
                foreach (KeyValuePair<string, JsonElement> kvp in expProps)
                {
                    Assert.True(actProps.TryGetValue(kvp.Key, out JsonElement actVal), $"Missing property '{kvp.Key}'.");
                    AssertJsonElementsEquivalent(kvp.Value, actVal);
                }

                break;

            case JsonValueKind.Array:
                Assert.Equal(expected.GetArrayLength(), actual.GetArrayLength());
                for (int i = 0; i < expected.GetArrayLength(); i++)
                {
                    AssertJsonElementsEquivalent(expected[i], actual[i]);
                }

                break;

            case JsonValueKind.String:
                Assert.Equal(expected.GetString(), actual.GetString());
                break;

            case JsonValueKind.Number:
                Assert.Equal(expected.GetDouble(), actual.GetDouble());
                break;
        }
    }
}
