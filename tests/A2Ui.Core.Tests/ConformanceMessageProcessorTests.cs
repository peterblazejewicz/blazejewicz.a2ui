using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Blazejewicz.A2Ui.Core.Tests;

/// <summary>
/// Executes upstream <c>conformance/core/message_processor_*.yaml</c> suites against
/// production <see cref="SurfaceManager"/>, <see cref="DataModel"/>, and
/// <see cref="VersionAdapterFactory"/> APIs.
/// </summary>
public sealed class ConformanceMessageProcessorTests
{
    private static readonly JsonDocumentOptions s_docOptions = new() { MaxDepth = 128 };
    private static readonly JsonWriterOptions s_writerOptions = new() { MaxDepth = 128 };

    // Phase 2+ Core gaps: catalog JSON-Schema validation (theme/component/function args),
    // full component-graph topology/DAG validation, and v0.9 bare metadata/catalogId transition (#4012).
    private static readonly HashSet<string> s_v09ProcessComplianceGaps = new(StringComparer.Ordinal)
    {
        "test_create_surface_strict_theme_validation_failure",
        "test_topology_dangling_child_reference_error",
        "test_topology_direct_circular_reference_error",
        "test_topology_indirect_circular_reference_error",
        "test_topology_orphaned_component_error",
        "test_topology_self_reference_error",
        "test_v09_metadata_is_an_ordinary_property",
        "test_v09_metadata_with_extensions_stays_a_property",
        "test_v09_update_components_keeps_bound_metadata_property",
        "test_v09_update_components_keeps_metadata_and_catalog_id_properties",
    };

    // Phase 2+ Core gaps: component-graph topology/DAG rollback, expanded-node limit (10,000),
    // per-call validationConfig, per-catalog protocolVersion tracking, component/function-level
    // catalogId resolution, catalog JSON-Schema validation, and v1.0 legacy bare metadata transition (#1376).
    private static readonly HashSet<string> s_v10ProcessComplianceGaps = new(StringComparer.Ordinal)
    {
        "test_batch_atomic_rollback_on_candidate_topology_cycle",
        "test_expanded_node_limit_dag_bomb_error",
        "test_expanded_node_limit_one_past_limit_error",
        "test_v10_at_prefixed_envelope_coexists_with_custom_component_properties",
        "test_v10_call_in_index_args_is_checked",
        "test_v10_call_in_index_args_on_surface_without_default_errors",
        "test_v10_call_in_list_with_invalid_args_errors",
        "test_v10_call_in_list_without_catalog_id_uses_surface_default",
        "test_v10_call_naming_catalog_of_other_protocol_version_errors",
        "test_v10_call_naming_unknown_catalog_errors_without_strict_mode",
        "test_v10_call_validation_config_leaves_out_rules_as_strict",
        "test_v10_call_validation_config_relaxes_strict_processor",
        "test_v10_call_validation_config_tightens_permissive_processor",
        "test_v10_call_without_catalog_id_on_surface_without_default_errors_without_strict_mode",
        "test_v10_component_update_without_catalog_id_on_surface_without_default_errors",
        "test_v10_component_update_without_catalog_id_uses_surface_default",
        "test_v10_component_without_catalog_id_errors_with_a_single_catalog",
        "test_v10_component_without_catalog_id_on_surface_without_default_errors",
        "test_v10_components_naming_catalogs_on_surface_without_default",
        "test_v10_custom_envelope_properties_on_flat_component_schema",
        "test_v10_function_call_naming_catalog_with_invalid_args_errors",
        "test_v10_function_call_naming_catalog_without_that_function_errors",
        "test_v10_function_call_naming_unknown_catalog_errors",
        "test_v10_function_call_with_empty_catalog_id_errors",
        "test_v10_function_call_without_catalog_id_on_surface_without_default_errors",
        "test_v10_function_call_without_catalog_id_to_unknown_function_errors",
        "test_v10_index_function_on_surface_without_default",
        "test_v10_inline_catalog_id_and_metadata_standard_only_beside_inline_id",
        "test_v10_nested_call_in_args_on_surface_without_default_errors",
        "test_v10_nested_call_in_args_resolves_its_own_catalog",
        "test_v10_update_components_mismatched_catalog_protocol_version_error",
        "test_v10_update_components_omitted_metadata_clears_component_metadata",
        "test_v10_update_components_replaces_component_metadata",
        "test_v10_update_components_stores_component_metadata",
    };

    // Unsynced upstream fixture: conformance/test_data/catalogs/composition_catalog_v1_0.json.
    private static readonly HashSet<string> s_scalingMissingFixtures = new(StringComparer.Ordinal)
    {
        "test_scaling_process_single_component_messages_composition_v10",
    };

    public static TheoryData<string, string> MessageProcessorV09ProcessMessagesCases() =>
        LoadYamlTheoryData(
            "message_processor_v0_9.yaml",
            static tc =>
                tc.GetProperty("action").GetString() == "process_messages"
                && !s_v09ProcessComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> MessageProcessorV09ProcessMessagesComplianceGapCases() =>
        LoadYamlTheoryData(
            "message_processor_v0_9.yaml",
            static tc =>
                tc.GetProperty("action").GetString() == "process_messages"
                && s_v09ProcessComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> MessageProcessorV09ResolvePathCases() =>
        LoadYamlTheoryData("message_processor_v0_9.yaml", static tc => tc.GetProperty("action").GetString() == "resolve_path");

    public static TheoryData<string, string> MessageProcessorV09GetRendererDataModelCases() =>
        LoadYamlTheoryData("message_processor_v0_9.yaml", static tc => tc.GetProperty("action").GetString() == "get_renderer_data_model");

    public static TheoryData<string, string> MessageProcessorV09GetRendererCapabilitiesCases() =>
        LoadYamlTheoryData("message_processor_v0_9.yaml", static tc => tc.GetProperty("action").GetString() == "get_renderer_capabilities");

    public static TheoryData<string, string> MessageProcessorV10ProcessAndValidateCases() =>
        LoadYamlTheoryData(
            "message_processor_v1_0.yaml",
            static tc =>
                tc.GetProperty("action").GetString() is "process_messages" or "validate"
                && !s_v10ProcessComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> MessageProcessorV10ProcessAndValidateComplianceGapCases() =>
        LoadYamlTheoryData(
            "message_processor_v1_0.yaml",
            static tc =>
                tc.GetProperty("action").GetString() is "process_messages" or "validate"
                && s_v10ProcessComplianceGaps.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> MessageProcessorV10GetRendererDataModelCases() =>
        LoadYamlTheoryData("message_processor_v1_0.yaml", static tc => tc.GetProperty("action").GetString() == "get_renderer_data_model");

    public static TheoryData<string, string> MessageProcessorV10GetRendererCapabilitiesCases() =>
        LoadYamlTheoryData("message_processor_v1_0.yaml", static tc => tc.GetProperty("action").GetString() == "get_renderer_capabilities");

    public static TheoryData<string, string> MessageProcessorScalingCases() =>
        LoadYamlTheoryData(
            "message_processor_scaling.yaml",
            static tc => !s_scalingMissingFixtures.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> MessageProcessorScalingMissingFixtureCases() =>
        LoadYamlTheoryData(
            "message_processor_scaling.yaml",
            static tc => s_scalingMissingFixtures.Contains(tc.GetProperty("name").GetString()!)
        );

    public static TheoryData<string, string> MessageProcessorV08DeprecatedCases() =>
        LoadYamlTheoryData("message_processor_v0_8.yaml", static _ => true);

    [Theory]
    [Trait("Category", "Conformance")]
    [Trait("ProtocolVersion", "v0.9")]
    [MemberData(nameof(MessageProcessorV09ProcessMessagesCases))]
    public void ConformanceYaml_MessageProcessorV09_ProcessMessages(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteProcessMessagesCase(doc.RootElement, defaultIsV10: false);
    }

    // Explicit: pending Phase 2+ Core catalog JSON-Schema, topology/DAG validation, and v0.9 bare metadata (#4012) work.
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [Trait("ProtocolVersion", "v0.9")]
    [MemberData(nameof(MessageProcessorV09ProcessMessagesComplianceGapCases))]
    public void ConformanceYaml_MessageProcessorV09_ProcessMessages_ComplianceGaps(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteProcessMessagesCase(doc.RootElement, defaultIsV10: false);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [Trait("ProtocolVersion", "v0.9")]
    [MemberData(nameof(MessageProcessorV09ResolvePathCases))]
    public void ConformanceYaml_MessageProcessorV09_ResolvePath(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        JsonElement tc = doc.RootElement;
        JsonElement args = tc.GetProperty("args");
        string inputPath = args.GetProperty("path").GetString()!;
        string? contextPath =
            args.TryGetProperty("contextPath", out JsonElement ctxEl) && ctxEl.ValueKind == JsonValueKind.String
                ? ctxEl.GetString()
                : null;
        string expectedPath = tc.GetProperty("expect").GetString()!;

        // Exercise real DataModel.ScopePath indirectly via DataModel.Resolve(path, basePath) using a unique sentinel.
        const string Sentinel = "__a2ui_resolved_sentinel__";
        var dm = new DataModel();
        dm.Apply(expectedPath, JsonSerializer.SerializeToElement(Sentinel, A2UiJsonSerializerContext.Default.String));

        string? actual = dm.Resolve(DynamicValue.FromPath(inputPath), contextPath);
        Assert.Equal(Sentinel, actual);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [Trait("ProtocolVersion", "v0.9")]
    [MemberData(nameof(MessageProcessorV09GetRendererDataModelCases))]
    public void ConformanceYaml_MessageProcessorV09_GetRendererDataModel(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteGetRendererDataModelCase(doc.RootElement);
    }

    // Explicit: pending Phase 2+ GetRendererCapabilities(version, includeInlineCatalogs) API in A2Ui.Core.
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [Trait("ProtocolVersion", "v0.9")]
    [MemberData(nameof(MessageProcessorV09GetRendererCapabilitiesCases))]
    public void ConformanceYaml_MessageProcessorV09_GetRendererCapabilities(string name, string testCaseJson)
    {
        _ = testCaseJson;
        Assert.Fail(
            $"Compliance gap ({name}): A2Ui.Core does not provide a GetRendererCapabilities(version, includeInlineCatalogs) API; only DTO records (ClientCapabilities / ClientCapabilitiesV09) exist."
        );
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(MessageProcessorV10ProcessAndValidateCases))]
    public void ConformanceYaml_MessageProcessorV10_ProcessAndValidate(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteProcessMessagesCase(doc.RootElement, defaultIsV10: true);
    }

    // Explicit: pending Phase 2+ Core topology/DAG, expanded-node cap, validationConfig,
    // per-catalog protocolVersion & catalogId resolution, JSON-Schema validation, and bare metadata transition (#1376).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(MessageProcessorV10ProcessAndValidateComplianceGapCases))]
    public void ConformanceYaml_MessageProcessorV10_ProcessAndValidate_ComplianceGaps(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteProcessMessagesCase(doc.RootElement, defaultIsV10: true);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(MessageProcessorV10GetRendererDataModelCases))]
    public void ConformanceYaml_MessageProcessorV10_GetRendererDataModel(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        ExecuteGetRendererDataModelCase(doc.RootElement);
    }

    // Explicit: pending Phase 2+ GetRendererCapabilities(version, includeInlineCatalogs) API in A2Ui.Core.
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(MessageProcessorV10GetRendererCapabilitiesCases))]
    public void ConformanceYaml_MessageProcessorV10_GetRendererCapabilities(string name, string testCaseJson)
    {
        _ = testCaseJson;
        Assert.Fail(
            $"Compliance gap ({name}): A2Ui.Core does not provide a GetRendererCapabilities(version, includeInlineCatalogs) API; only DTO records (RendererCapabilities / RendererCapabilitiesV10) exist."
        );
    }

    [Theory]
    [Trait("Category", "Scaling")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(MessageProcessorScalingCases))]
    public void ConformanceYaml_MessageProcessorScaling_GrowthBound(string name, string testCaseJson)
    {
        ExecuteScalingCase(name, testCaseJson);
    }

    // Explicit: missing upstream fixture conformance/test_data/catalogs/composition_catalog_v1_0.json
    // (also note O(n^2) CompositionValidator.Validate per message in SurfaceManager.HandleUpdateComponents for Phase 2+).
    [Theory(Explicit = true)]
    [Trait("Category", "MissingFixture")]
    [Trait("ProtocolVersion", "1.0")]
    [MemberData(nameof(MessageProcessorScalingMissingFixtureCases))]
    public void ConformanceYaml_MessageProcessorScaling_MissingFixtures(string name, string testCaseJson)
    {
        ExecuteScalingCase(name, testCaseJson);
    }

    private static void ExecuteScalingCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        JsonElement tc = doc.RootElement;

        CatalogSchemaDefinition? compositionSchema = null;
        if (tc.TryGetProperty("catalogPaths", out JsonElement catPathsEl) && catPathsEl.ValueKind == JsonValueKind.Array)
        {
            string repoRoot = FindRepoRoot();
            foreach (JsonElement pathEl in catPathsEl.EnumerateArray())
            {
                string relPath = pathEl.GetString()!;
                string fullPath = Path.Combine(repoRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(fullPath))
                {
                    Assert.Fail(
                        $"Missing upstream conformance fixture '{relPath}' for '{name}' (conformance/test_data/ is not synced in this repository). Note: SurfaceManager.HandleUpdateComponents copies surface.Components and calls CompositionValidator.Validate over all components per message (O(n^2) risk when ComponentConstraints is populated)."
                    );
                }

                using var catDoc = JsonDocument.Parse(File.ReadAllText(fullPath), s_docOptions);
                CatalogSchemaDefinition parsed = CatalogSchemaDefinition.FromJson(catDoc.RootElement);
                if (parsed.Components.Count > 0)
                {
                    compositionSchema = parsed;
                }
            }
        }

        JsonElement payloadParts = tc.GetProperty("payload");
        int[] sizes = [.. tc.GetProperty("sizes").EnumerateArray().Select(static s => s.GetInt32())];
        Assert.Equal(2, sizes.Length);
        double maxRatio = tc.GetProperty("max_ratio").GetDouble();

        string[] msgsSmall = ExpandScalingPayload(payloadParts, sizes[0]);
        string[] msgsLarge = ExpandScalingPayload(payloadParts, sizes[1]);

        bool strictMode =
            tc.TryGetProperty("args", out JsonElement argsEl)
            && argsEl.TryGetProperty("validation_config", out JsonElement vcEl)
            && vcEl.GetString() == "strict";

        // Run each payload once first so that one-time allocations are not measured.
        RunScalingIteration(msgsSmall, strictMode, compositionSchema);
        RunScalingIteration(msgsLarge, strictMode, compositionSchema);

        // Upstream compares times, but the ratio of two runs of a few milliseconds is not repeatable while other
        // tests run in parallel. Allocated bytes are a stable stand-in: they grow with the square of the message
        // count when each message copies the surface. They do not reveal a walk of the surface that allocates nothing.
        long bytesSmall = MeasureAllocatedBytes(msgsSmall, strictMode, compositionSchema);
        long bytesLarge = MeasureAllocatedBytes(msgsLarge, strictMode, compositionSchema);
        double ratio = (double)bytesLarge / bytesSmall;

        Assert.True(
            ratio <= maxRatio,
            $"Allocation scaling ratio for '{name}' exceeded limit: {sizes[1]}/{sizes[0]} ratio={ratio:F2} > max_ratio={maxRatio} (bytesSmall={bytesSmall}, bytesLarge={bytesLarge})."
        );
    }

    [Theory]
    [Trait("Category", "DeprecatedV08")]
    [Trait("ProtocolVersion", "v0.8")]
    [MemberData(nameof(MessageProcessorV08DeprecatedCases))]
    public void ConformanceYaml_MessageProcessorV08_RejectedAsDeprecated(string name, string testCaseJson)
    {
        // Per specification/versions.json, v0.8 has status "deprecated".
        // These legacy cases verify A2Ui.Core rejects v0.8 protocol versions and versionless v0.8 envelopes.
        using var doc = JsonDocument.Parse(testCaseJson, s_docOptions);
        JsonElement tc = doc.RootElement;
        string action = tc.GetProperty("action").GetString()!;

        if (action == "get_renderer_capabilities")
        {
            string version = tc.GetProperty("args").GetProperty("version").GetString()!;
            var ex = Assert.Throws<A2UiMessageValidationException>(() => VersionAdapterFactory.GetAdapter(version));
            Assert.Contains("Unsupported protocol version", ex.Message, StringComparison.Ordinal);
            return;
        }

        if (
            tc.TryGetProperty("catalogs", out JsonElement catsEl)
            && catsEl.ValueKind == JsonValueKind.Array
            && catsEl.GetArrayLength() > 0
            && catsEl[0].TryGetProperty("protocolVersion", out JsonElement catVerEl)
            && catVerEl.GetString() == "v0.8"
        )
        {
            var catEx = Assert.Throws<A2UiMessageValidationException>(() => VersionAdapterFactory.GetAdapter("v0.8"));
            Assert.Contains("Unsupported protocol version", catEx.Message, StringComparison.Ordinal);
            return;
        }

        JsonElement firstMessage = tc.GetProperty("messages")[0];
        var sm = new SurfaceManager();
        var msgEx = Assert.Throws<A2UiMessageValidationException>(() => sm.Process(firstMessage.GetRawText()));

        if (firstMessage.TryGetProperty("version", out _))
        {
            Assert.Contains("Unsupported protocol version", msgEx.Message, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("Missing required 'version' property", msgEx.Message, StringComparison.Ordinal);
        }

        _ = name;
    }

    private static void ExecuteProcessMessagesCase(JsonElement tc, bool defaultIsV10)
    {
        // Upstream conformance defaults strictMode to false unless a case opts into strictMode: true.
        bool strictMode =
            tc.TryGetProperty("strictMode", out JsonElement smEl)
            && smEl.ValueKind is JsonValueKind.True or JsonValueKind.False
            && smEl.GetBoolean();

        HashSet<string>? registeredCatalogs = BuildRegisteredCatalogIds(tc);
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions
            {
                ErrorHandlingMode = strictMode
                    ? A2UiErrorHandlingMode.ThrowOnError
                    : A2UiErrorHandlingMode.Lenient,
                RegisteredCatalogIds = registeredCatalogs,
            }
        );

        var reportedErrors = new List<RendererToAgentMessage>();
        sm.ErrorReported += (_, err) => reportedErrors.Add(err);

        bool caseIsV10 =
            tc.TryGetProperty("protocolVersion", out JsonElement pvEl)
                ? pvEl.GetString() == A2UiProtocol.Version10
                : defaultIsV10;

        if (tc.TryGetProperty("steps", out JsonElement stepsEl))
        {
            var failures = new List<string>();
            int stepIndex = 0;
            foreach (JsonElement step in stepsEl.EnumerateArray())
            {
                if (step.TryGetProperty("validationConfig", out _))
                {
                    failures.Add(
                        $"Step {stepIndex}: SurfaceManager.Process does not support per-call validationConfig overrides."
                    );
                }

                reportedErrors.Clear();
                Exception? stepEx = RunMessageBatch(sm, step.GetProperty("messages"));
                if (step.TryGetProperty("expectError", out JsonElement stepErr))
                {
                    string? errMismatch = CheckExpectedError(stepErr, stepEx, reportedErrors);
                    if (errMismatch is not null)
                    {
                        failures.Add($"Step {stepIndex}: {errMismatch}");
                    }
                }
                else
                {
                    if (stepEx is not null)
                    {
                        failures.Add($"Step {stepIndex}: Unexpected exception: {stepEx.Message}");
                    }
                    else if (step.TryGetProperty("expect", out JsonElement stepExpect))
                    {
                        AssertExpectedState(sm, stepExpect, caseIsV10);
                    }
                }

                stepIndex++;
            }

            Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
            return;
        }

        Exception? thrown = RunMessageBatch(sm, tc.GetProperty("messages"));

        if (tc.TryGetProperty("expectError", out JsonElement expectErr))
        {
            string? mismatch = CheckExpectedError(expectErr, thrown, reportedErrors);
            Assert.True(mismatch is null, mismatch);
            return;
        }

        if (thrown is not null)
        {
            Assert.Fail($"Unexpected exception: {thrown.GetType().Name}: {thrown.Message}");
        }

        if (tc.TryGetProperty("expect", out JsonElement expectEl))
        {
            AssertExpectedState(sm, expectEl, caseIsV10);
        }
    }

    private static void ExecuteGetRendererDataModelCase(JsonElement tc)
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions
            {
                ErrorHandlingMode = A2UiErrorHandlingMode.Lenient,
                RegisteredCatalogIds = BuildRegisteredCatalogIds(tc),
            }
        );

        if (tc.TryGetProperty("steps", out JsonElement stepsEl))
        {
            foreach (JsonElement step in stepsEl.EnumerateArray())
            {
                Exception? stepEx = RunMessageBatch(sm, step.GetProperty("messages"));
                Assert.Null(stepEx);
            }
        }
        else if (tc.TryGetProperty("messages", out JsonElement messagesEl))
        {
            Exception? ex = RunMessageBatch(sm, messagesEl);
            Assert.Null(ex);
        }

        string requestedVersion = tc.GetProperty("args").GetProperty("version").GetString()!;
        var matchingSurfaces = new Dictionary<string, Surface>(StringComparer.Ordinal);
        foreach (Surface surface in sm.GetSurfaces())
        {
            if (surface.SendDataModel && MatchesRequestedProtocolVersion(surface.Version.ToWireString(), requestedVersion))
            {
                matchingSurfaces[surface.SurfaceId] = surface;
            }
        }

        JsonElement expectEl = tc.GetProperty("expect");
        if (expectEl.ValueKind == JsonValueKind.Null)
        {
            Assert.Empty(matchingSurfaces);
            return;
        }

        JsonElement expectedSurfaces = expectEl.GetProperty("surfaces");
        Assert.Equal(expectedSurfaces.EnumerateObject().Count(), matchingSurfaces.Count);
        foreach (JsonProperty prop in expectedSurfaces.EnumerateObject())
        {
            bool hasSurface = matchingSurfaces.TryGetValue(prop.Name, out Surface? actualSurface);
            Assert.True(
                hasSurface,
                $"Expected surface '{prop.Name}' with sendDataModel=true for version '{requestedVersion}'."
            );
            Assert.NotNull(actualSurface);
            using var actualDmDoc = JsonDocument.Parse(actualSurface.DataModel.ToJson(), s_docOptions);
            Assert.True(
                JsonElement.DeepEquals(prop.Value, actualDmDoc.RootElement),
                $"Surface '{prop.Name}' dataModel mismatch. Expected {prop.Value.GetRawText()}, got {actualDmDoc.RootElement.GetRawText()}."
            );
        }
    }

    private static bool MatchesRequestedProtocolVersion(string? surfaceVersion, string requestedVersion)
    {
        if (A2UiProtocol.IsSupportedV09Version(requestedVersion))
        {
            return A2UiProtocol.IsSupportedV09Version(surfaceVersion);
        }

        return string.Equals(surfaceVersion, requestedVersion, StringComparison.Ordinal);
    }

    private static Exception? RunMessageBatch(SurfaceManager sm, JsonElement messagesEl)
    {
        JsonElement listEl = messagesEl;
        if (
            messagesEl.ValueKind == JsonValueKind.Object
            && messagesEl.TryGetProperty("messages", out JsonElement wrappedEl)
        )
        {
            listEl = wrappedEl;
        }

        try
        {
            if (listEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement msg in listEl.EnumerateArray())
                {
                    sm.Process(msg.GetRawText());
                }
            }
            else
            {
                sm.Process(listEl.GetRawText());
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
        List<RendererToAgentMessage> reportedErrors
    )
    {
        RendererError? lastError = reportedErrors.Count > 0 ? reportedErrors[^1].Error : null;
        if (thrown is null && lastError is null)
        {
            return $"Expected error ({expectError.GetRawText()}) but message processing succeeded without exception or ErrorReported.";
        }

        if (expectError.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        string? expectedCode = null;
        string? expectedSurfaceId = null;
        string? expectedVersion = null;

        if (
            expectError.TryGetProperty("rendererError", out JsonElement reEl)
            && reEl.ValueKind == JsonValueKind.Object
        )
        {
            if (reEl.TryGetProperty("version", out JsonElement vEl) && vEl.ValueKind == JsonValueKind.String)
            {
                expectedVersion = vEl.GetString();
            }

            if (reEl.TryGetProperty("error", out JsonElement errEl) && errEl.ValueKind == JsonValueKind.Object)
            {
                if (errEl.TryGetProperty("code", out JsonElement cEl) && cEl.ValueKind == JsonValueKind.String)
                {
                    expectedCode = cEl.GetString();
                }

                if (errEl.TryGetProperty("surfaceId", out JsonElement sEl) && sEl.ValueKind == JsonValueKind.String)
                {
                    expectedSurfaceId = sEl.GetString();
                }
            }
        }

        if (
            expectedCode is null
            && expectError.TryGetProperty("code", out JsonElement topCodeEl)
            && topCodeEl.ValueKind == JsonValueKind.String
        )
        {
            expectedCode = topCodeEl.GetString();
        }

        if (
            expectedSurfaceId is null
            && expectError.TryGetProperty("surfaceId", out JsonElement topSidEl)
            && topSidEl.ValueKind == JsonValueKind.String
        )
        {
            expectedSurfaceId = topSidEl.GetString();
        }

        if (expectedCode is not null && lastError is not null && lastError.Code != expectedCode)
        {
            return $"Expected RendererError code '{expectedCode}', got '{lastError.Code}' (message: {lastError.Message}).";
        }

        if (expectedSurfaceId is not null && lastError is not null && lastError.SurfaceId != expectedSurfaceId)
        {
            return $"Expected RendererError surfaceId '{expectedSurfaceId}', got '{lastError.SurfaceId}'.";
        }

        if (
            expectedVersion is not null
            && reportedErrors.Count > 0
            && !string.Equals(reportedErrors[^1].Version, expectedVersion, StringComparison.Ordinal)
        )
        {
            return $"Expected RendererError version '{expectedVersion}', got '{reportedErrors[^1].Version}'.";
        }

        return null;
    }

    private static void AssertExpectedState(SurfaceManager sm, JsonElement expectEl, bool isV10)
    {
        if (!expectEl.TryGetProperty("surfaces", out JsonElement surfacesEl))
        {
            return;
        }

        foreach (JsonProperty surfaceProp in surfacesEl.EnumerateObject())
        {
            string surfaceId = surfaceProp.Name;
            JsonElement expSurface = surfaceProp.Value;
            Surface? surface = sm.GetSurface(surfaceId);

            if (expSurface.TryGetProperty("exists", out JsonElement existsEl))
            {
                if (!existsEl.GetBoolean())
                {
                    Assert.Null(surface);
                    continue;
                }

                Assert.NotNull(surface);
            }
            else
            {
                Assert.NotNull(surface);
            }

            if (expSurface.TryGetProperty("sendDataModel", out JsonElement sendDmEl))
            {
                Assert.Equal(sendDmEl.GetBoolean(), surface.SendDataModel);
            }

            if (expSurface.TryGetProperty("theme", out JsonElement expTheme))
            {
                Assert.True(surface.Theme.HasValue, $"Surface '{surfaceId}' expected theme.");
                JsonElement actualTheme = surface.Theme.GetValueOrDefault();
                foreach (JsonProperty themeProp in expTheme.EnumerateObject())
                {
                    Assert.True(
                        actualTheme.TryGetProperty(themeProp.Name, out JsonElement actualThemeVal),
                        $"Surface '{surfaceId}' theme missing property '{themeProp.Name}'."
                    );
                    Assert.True(
                        JsonElement.DeepEquals(themeProp.Value, actualThemeVal),
                        $"Surface '{surfaceId}' theme property '{themeProp.Name}' expected {themeProp.Value.GetRawText()}, got {actualThemeVal.GetRawText()}."
                    );
                }
            }

            if (expSurface.TryGetProperty("metadata", out JsonElement expMeta))
            {
                Assert.NotNull(surface.Metadata);
                using JsonDocument actualMetaDoc = JsonSerializer.SerializeToDocument(
                    surface.Metadata,
                    A2UiJsonUtilities.V10Options
                );
                Assert.True(
                    JsonElement.DeepEquals(expMeta, actualMetaDoc.RootElement),
                    $"Surface '{surfaceId}' metadata expected {expMeta.GetRawText()}, got {actualMetaDoc.RootElement.GetRawText()}."
                );
            }

            if (expSurface.TryGetProperty("dataModel", out JsonElement expDm))
            {
                using var actualDmDoc = JsonDocument.Parse(surface.DataModel.ToJson(), s_docOptions);
                Assert.True(
                    JsonElement.DeepEquals(expDm, actualDmDoc.RootElement),
                    $"Surface '{surfaceId}' dataModel expected {expDm.GetRawText()}, got {actualDmDoc.RootElement.GetRawText()}."
                );
            }

            if (expSurface.TryGetProperty("components", out JsonElement expComps))
            {
                if (expComps.ValueKind == JsonValueKind.Array)
                {
                    if (expComps.GetArrayLength() == 0)
                    {
                        Assert.Empty(surface.Components);
                        continue;
                    }

                    foreach (JsonElement expComp in expComps.EnumerateArray())
                    {
                        string compId = expComp.GetProperty("id").GetString()!;
                        Assert.True(
                            surface.Components.TryGetValue(compId, out A2UiComponent? actualComp),
                            $"Surface '{surfaceId}' missing component '{compId}'."
                        );
                        Assert.NotNull(actualComp);
                        AssertExpectedComponent(surfaceId, compId, expComp, actualComp, surface.DataModel, isV10);
                    }
                }
                else if (expComps.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty compProp in expComps.EnumerateObject())
                    {
                        string compId = compProp.Name;
                        Assert.True(
                            surface.Components.TryGetValue(compId, out A2UiComponent? actualComp),
                            $"Surface '{surfaceId}' missing component '{compId}'."
                        );
                        Assert.NotNull(actualComp);
                        AssertExpectedComponent(surfaceId, compId, compProp.Value, actualComp, surface.DataModel, isV10);
                    }
                }
            }
        }
    }

    private static void AssertExpectedComponent(
        string surfaceId,
        string compId,
        JsonElement expComp,
        A2UiComponent actual,
        DataModel dataModel,
        bool isV10
    )
    {
        foreach (JsonProperty prop in expComp.EnumerateObject())
        {
            string key = prop.Name;
            JsonElement expectedVal = prop.Value;

            switch (key)
            {
                case "id":
                    Assert.Equal(expectedVal.GetString(), actual.Id);
                    break;

                case "component":
                    Assert.Equal(expectedVal.GetString(), actual.Component);
                    break;

                case "@metadata":
                    if (expectedVal.ValueKind == JsonValueKind.Null)
                    {
                        Assert.Null(actual.Metadata);
                    }
                    else
                    {
                        Assert.NotNull(actual.Metadata);
                        using JsonDocument actualMetaDoc = JsonSerializer.SerializeToDocument(
                            actual.Metadata,
                            A2UiJsonUtilities.V10Options
                        );
                        Assert.True(
                            JsonElement.DeepEquals(expectedVal, actualMetaDoc.RootElement),
                            $"Component '{surfaceId}.{compId}' @metadata expected {expectedVal.GetRawText()}, got {actualMetaDoc.RootElement.GetRawText()}."
                        );
                    }

                    break;

                case "text":
                    Assert.Equal(expectedVal.GetString(), dataModel.Resolve(actual.Text));
                    break;

                case "label":
                    Assert.Equal(expectedVal.GetString(), dataModel.Resolve(actual.Label));
                    break;

                case "child":
                    Assert.Equal(expectedVal.GetString(), actual.Child);
                    break;

                case "children":
                    string[]? actualIds = actual.Children?.Ids;
                    Assert.NotNull(actualIds);
                    string[] expectedIds = [.. expectedVal.EnumerateArray().Select(static x => x.GetString()!)];
                    Assert.Equal(expectedIds, actualIds);
                    break;

                default:
                    AssertCustomComponentProperty(surfaceId, compId, key, expectedVal, actual, dataModel, isV10);
                    break;
            }
        }
    }

    private static void AssertCustomComponentProperty(
        string surfaceId,
        string compId,
        string key,
        JsonElement expectedVal,
        A2UiComponent actual,
        DataModel dataModel,
        bool isV10
    )
    {
        bool found = false;
        JsonElement actualVal = default;

        if (actual is GenericComponent gen && gen.Properties.TryGetValue(key, out JsonElement propVal))
        {
            found = true;
            actualVal = propVal;
        }
        else if (actual.ExtensionData is not null && actual.ExtensionData.TryGetValue(key, out JsonElement extVal))
        {
            found = true;
            actualVal = extVal;
        }

        Assert.True(
            found,
            $"Component '{surfaceId}.{compId}' ({actual.Component}) does not preserve custom property '{key}'."
        );

        if (
            !isV10
            && actualVal.ValueKind == JsonValueKind.Object
            && actualVal.TryGetProperty("path", out JsonElement pathEl)
            && pathEl.ValueKind == JsonValueKind.String
            && actualVal.EnumerateObject().Count() == 1
        )
        {
            JsonElement? resolved = dataModel.ResolveJsonElement(DynamicValue.FromPath(pathEl.GetString()!));
            Assert.True(resolved.HasValue, $"Component '{surfaceId}.{compId}' property '{key}' failed to resolve binding.");
            actualVal = resolved.GetValueOrDefault();
        }

        Assert.True(
            JsonElement.DeepEquals(expectedVal, actualVal),
            $"Component '{surfaceId}.{compId}' property '{key}' expected {expectedVal.GetRawText()}, got {actualVal.GetRawText()}."
        );
    }

    private static HashSet<string>? BuildRegisteredCatalogIds(JsonElement tc)
    {
        HashSet<string>? ids = null;

        if (tc.TryGetProperty("catalogs", out JsonElement catalogsEl) && catalogsEl.ValueKind == JsonValueKind.Array)
        {
            ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement cat in catalogsEl.EnumerateArray())
            {
                if (cat.TryGetProperty("catalogId", out JsonElement cidEl) && cidEl.ValueKind == JsonValueKind.String)
                {
                    ids.Add(cidEl.GetString()!);
                }
            }
        }

        if (tc.TryGetProperty("catalogPaths", out JsonElement pathsEl) && pathsEl.ValueKind == JsonValueKind.Array)
        {
            ids ??= new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonElement pathEl in pathsEl.EnumerateArray())
            {
                string path = pathEl.GetString() ?? "";
                if (path.EndsWith("basic/v0_9/catalog.json", StringComparison.Ordinal))
                {
                    ids.Add(A2UiProtocol.BasicCatalogIdV09);
                    ids.Add("test-catalog");
                    ids.Add("v09-cat");
                }
                else if (path.EndsWith("basic/v0_9_1/catalog.json", StringComparison.Ordinal))
                {
                    ids.Add(A2UiProtocol.BasicCatalogIdV091);
                    ids.Add("test-catalog");
                    ids.Add("v09-cat");
                }
                else if (path.EndsWith("basic/v1/catalog.json", StringComparison.Ordinal))
                {
                    ids.Add(A2UiProtocol.BasicCatalogIdV10);
                    ids.Add("https://a2ui.org/catalogs/basic/v1/catalog.json");
                    ids.Add("test-catalog-v10");
                    ids.Add("basic");
                }
            }
        }

        return ids is { Count: > 0 } ? ids : null;
    }

    private static string[] ExpandScalingPayload(JsonElement payloadParts, int count)
    {
        var sb = new StringBuilder();
        foreach (JsonElement part in payloadParts.EnumerateArray())
        {
            if (part.ValueKind == JsonValueKind.String)
            {
                sb.Append(part.GetString());
            }
            else if (part.ValueKind == JsonValueKind.Object)
            {
                string repeat = part.GetProperty("repeat").GetString()!;
                string separator = part.GetProperty("separator").GetString()!;
                for (int i = 0; i < count; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(separator);
                    }

                    sb.Append(repeat.Replace("{i}", i.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
                }
            }
        }

        using var doc = JsonDocument.Parse(sb.ToString(), s_docOptions);
        var messages = new List<string>(doc.RootElement.GetArrayLength());
        foreach (JsonElement msg in doc.RootElement.EnumerateArray())
        {
            messages.Add(msg.GetRawText());
        }

        return [.. messages];
    }

    private static long MeasureAllocatedBytes(
        string[] messages,
        bool strictMode,
        CatalogSchemaDefinition? compositionSchema
    )
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        RunScalingIteration(messages, strictMode, compositionSchema);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static void RunScalingIteration(
        string[] messages,
        bool strictMode,
        CatalogSchemaDefinition? compositionSchema
    )
    {
        var sm = new SurfaceManager(
            options: new SurfaceManagerOptions
            {
                ErrorHandlingMode = strictMode
                    ? A2UiErrorHandlingMode.ThrowOnError
                    : A2UiErrorHandlingMode.Lenient,
            }
        );
        if (compositionSchema is not null)
        {
            sm.SurfaceCreated += (_, e) => e.Surface.ComponentConstraints = compositionSchema.Components;
        }

        foreach (string msg in messages)
        {
            sm.Process(msg);
        }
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

    private static TheoryData<string, string> LoadYamlTheoryData(string fileName, Func<JsonElement, bool> predicate)
    {
        var data = new TheoryData<string, string>();
        string path = Path.Combine(FindRepoRoot(), "conformance", "core", fileName);
        var yaml = new YamlStream();
        using var reader = new StringReader(File.ReadAllText(path));
        yaml.Load(reader);

        var rootSeq = (YamlSequenceNode)yaml.Documents[0].RootNode;
        foreach (YamlNode item in rootSeq.Children)
        {
            JsonElement testCase = YamlNodeToJsonElement(item);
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
}
