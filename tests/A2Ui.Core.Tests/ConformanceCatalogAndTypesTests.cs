using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Accessibility;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.Core.Versioning;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class ConformanceCatalogAndTypesTests
{
    private enum CaseBucket
    {
        Active,
        MissingFixture,
        ComplianceGap,
    }

    private static readonly string s_repoRoot = FindRepoRoot();

    // Cases blocked by unsynced upstream fixture paths (specification/v0_8/, catalogs/basic/v0_9*,
    // catalogs/minimal/, catalogs/foundation/, catalogs/mcp/, catalogs/vegachart/, conformance/test_data/).
    private static readonly HashSet<string> s_missingFixtureCases = new(StringComparer.Ordinal)
    {
        "test_v08_basic_catalog_from_json",
        "test_v09_basic_catalog_from_json",
        "test_v09_published_basic_catalog_validates_function_calls",
        "test_v09_published_basic_catalog_rejects_function_call_extra_key",
        "test_v09_published_minimal_catalog_is_self_contained",
        "test_v09_published_minimal_catalog_validates_function_calls",
        "test_v09_published_minimal_catalog_rejects_function_call_extra_key",
        "test_v091_published_basic_catalog_is_self_contained",
        "test_v091_published_basic_catalog_validates_function_calls",
        "test_v091_published_basic_catalog_rejects_function_call_extra_key",
        "test_v10_published_foundation_catalog_is_self_contained",
        "test_v10_published_mcp_catalog_is_self_contained",
        "test_v09_published_vegachart_catalog_is_self_contained",
        "test_v10_published_vegachart_catalog_is_self_contained",
        "test_v08_basic_catalog_to_json",
        "test_v09_basic_catalog_to_json",
        "test_v08_basic_catalog_round_trip",
        "test_v09_basic_catalog_round_trip",
        "test_v091_basic_catalog_round_trip",
        "test_v09_minimal_catalog_round_trip",
        "test_mcp_catalog_round_trip",
        "test_v10_mcp_catalog_round_trip",
        "test_v10_custom_catalog_round_trip_function_metadata",
        "test_v08_basic_validation_schema",
        "test_v09_basic_validation_schema",
        "test_v10_basic_validation_schema",
        "test_v09_custom_validation_schema_flattening",
        "test_v10_custom_validation_schema_leaf_defs",
        "test_v10_catalog_derive_keeps_named_entries",
        "test_v10_catalog_derive_adds_and_replaces_entries",
        "test_v10_catalog_derive_keeps_every_entry_of_an_omitted_list",
        "test_v10_catalog_derive_drops_fields_that_describe_the_source",
        "test_v10_catalog_derive_sets_instructions",
        "test_v10_catalog_derive_unknown_component_error",
        "test_v10_catalog_derive_unknown_function_error",
        "test_v10_catalog_from_json_component_metadata",
        "test_v10_catalog_from_json_component_metadata_invalid_uax31_key_error",
        "test_v10_component_metadata_catalog_round_trip",
    };

    // Cases blocked by unimplemented multi-phase A2Ui.Core features (full Catalog JSON-Schema object model,
    // strict common-type converters, schema export, orphan/wording checks, multi-catalog resolution,
    // implicit accessible label inference, and v1.0 legacy bare accessibility dual-read).
    private static readonly HashSet<string> s_complianceGapCases = new(StringComparer.Ordinal)
    {
        // accessibility.yaml (2)
        "test_accessibility_implicit_label_inference",
        "test_accessibility_v1_0_legacy_bare_accessibility_dual_read",
        // catalog.yaml (17)
        "test_catalog_from_json_missing_catalog_id_error",
        "test_catalog_from_json_override_catalog_id",
        "test_v09_catalog_derive_keeps_protocol_version",
        "test_v09_catalog_from_json_user_activation_agent_only_loads",
        "test_v10_basic_catalog_from_json",
        "test_v10_basic_catalog_round_trip",
        "test_v10_basic_catalog_to_json",
        "test_v10_catalog_derive_omits_legacy_theme",
        "test_v10_catalog_from_json_accepts_local_and_common_types_refs",
        "test_v10_catalog_from_json_filters_entries_by_unions",
        "test_v10_catalog_from_json_leaf_defs",
        "test_v10_catalog_from_json_rejects_absolute_uri_ref",
        "test_v10_catalog_from_json_rejects_external_ref_in_function_args",
        "test_v10_catalog_from_json_rejects_ref_to_another_catalog",
        "test_v10_custom_catalog_round_trip_leaf_defs",
        "test_v10_published_basic_catalog_validates_function_calls",
        "test_v10_published_basic_catalog_validates_nested_calls",
        // common_types.yaml (13)
        "test_v09_child_list_is_ids_or_template",
        "test_v09_common_types_schema_matches_specification",
        "test_v09_dynamic_value_branches_are_exclusive",
        "test_v09_function_call_rejects_unknown_keys",
        "test_v091_child_list_is_ids_or_template",
        "test_v091_common_types_schema_matches_specification",
        "test_v091_dynamic_value_branches_are_exclusive",
        "test_v091_function_call_rejects_unknown_keys",
        "test_v10_child_list_is_ids_or_template",
        "test_v10_common_types_schema_matches_specification",
        "test_v10_index_system_function_requires_call",
        "test_v10_surface_component_is_surface",
        "test_v10_surface_rejects_explicit_null",
        // composition_constraints.yaml (4)
        "test_composition_dropped_child_is_reported_as_orphan",
        "test_composition_root_referenced_by_another_component_checked_against_surface",
        "test_composition_unallowed_child_error",
        "test_composition_unallowed_parent_root_error",
        // multi_catalog.yaml (7)
        "test_multi_catalog_cross_catalog_component_composition",
        "test_multi_catalog_explicit_catalog_id_resolution",
        "test_multi_catalog_format_string_index_and_catalog_call_without_default",
        "test_multi_catalog_function_resolution_precedence",
        "test_multi_catalog_surface_default_fallback",
        "test_multi_catalog_unregistered_catalog_error",
        "test_multi_catalog_version_mismatch_error",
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
            bool matches = bucket switch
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

    public static TheoryData<string, string> AccessibilityYamlCases() =>
        LoadYamlTheoryData("accessibility.yaml", CaseBucket.Active);

    public static TheoryData<string, string> AccessibilityComplianceGapCases() =>
        LoadYamlTheoryData("accessibility.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> CatalogYamlCases() =>
        LoadYamlTheoryData("catalog.yaml", CaseBucket.Active);

    public static TheoryData<string, string> CatalogMissingFixtureCases() =>
        LoadYamlTheoryData("catalog.yaml", CaseBucket.MissingFixture);

    public static TheoryData<string, string> CatalogComplianceGapCases() =>
        LoadYamlTheoryData("catalog.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> CommonTypesYamlCases() =>
        LoadYamlTheoryData("common_types.yaml", CaseBucket.Active);

    public static TheoryData<string, string> CommonTypesComplianceGapCases() =>
        LoadYamlTheoryData("common_types.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> CompositionConstraintsYamlCases() =>
        LoadYamlTheoryData("composition_constraints.yaml", CaseBucket.Active);

    public static TheoryData<string, string> CompositionConstraintsComplianceGapCases() =>
        LoadYamlTheoryData("composition_constraints.yaml", CaseBucket.ComplianceGap);

    public static TheoryData<string, string> MultiCatalogYamlCases() =>
        LoadYamlTheoryData("multi_catalog.yaml", CaseBucket.Active);

    public static TheoryData<string, string> MultiCatalogComplianceGapCases() =>
        LoadYamlTheoryData("multi_catalog.yaml", CaseBucket.ComplianceGap);

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(AccessibilityYamlCases))]
    public void ConformanceYaml_Accessibility_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        RunAccessibilityCase(name, testCaseJson);
    }

    // Gap: renderer-side implicit accessible label inference and v1.0 legacy bare `accessibility` dual-read (target: Phase 2 / renderer transition).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(AccessibilityComplianceGapCases))]
    public void ConformanceYaml_Accessibility_ComplianceGaps(string name, string testCaseJson)
    {
        RunAccessibilityCase(name, testCaseJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CatalogYamlCases))]
    public void ConformanceYaml_Catalog_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        RunCatalogCase(name, testCaseJson);
    }

    // Missing upstream fixtures: specification/v0_8/, catalogs/basic/v0_9*, catalogs/minimal/, catalogs/foundation/, catalogs/mcp/, catalogs/vegachart/, conformance/test_data/ (target: future fixture sync).
    [Theory(Explicit = true)]
    [Trait("Category", "MissingFixture")]
    [MemberData(nameof(CatalogMissingFixtureCases))]
    public void ConformanceYaml_Catalog_MissingFixtures(string name, string testCaseJson)
    {
        RunCatalogCase(name, testCaseJson);
    }

    // Gap: full Catalog JSON-Schema object model (FromJson/ToJson/ValidationSchema/Derive, $ref handling, union filtering, leaf $defs, per-function schema checks, v0.9 user-activation rule) (target: Phase 2/3).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(CatalogComplianceGapCases))]
    public void ConformanceYaml_Catalog_ComplianceGaps(string name, string testCaseJson)
    {
        RunCatalogCase(name, testCaseJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CommonTypesYamlCases))]
    public void ConformanceYaml_CommonTypes_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        RunCommonTypesCase(name, testCaseJson);
    }

    // Gap: common_types schema export, $defs/Surface DTO, strict v0.9/v0.9.1/v1.0 ChildList/FunctionCall/DynamicValue/@index key validation (target: Phase 2/3).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(CommonTypesComplianceGapCases))]
    public void ConformanceYaml_CommonTypes_ComplianceGaps(string name, string testCaseJson)
    {
        RunCommonTypesCase(name, testCaseJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CompositionConstraintsYamlCases))]
    public void ConformanceYaml_CompositionConstraints_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        RunCompositionConstraintsCase(name, testCaseJson);
    }

    // Gap: orphan reachability graph validation and exact CompositionValidator diagnostic wording for root/child errors (target: Phase 2).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(CompositionConstraintsComplianceGapCases))]
    public void ConformanceYaml_CompositionConstraints_ComplianceGaps(string name, string testCaseJson)
    {
        RunCompositionConstraintsCase(name, testCaseJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(MultiCatalogYamlCases))]
    public void ConformanceYaml_MultiCatalog_MatchesExpectedOutcome(string name, string testCaseJson)
    {
        RunMultiCatalogCase(name, testCaseJson);
    }

    // Gap: multi-catalog resolution, cross-catalog protocol version checks, and template expansion/@call evaluation on SurfaceManager (target: Phase 2/3).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(MultiCatalogComplianceGapCases))]
    public void ConformanceYaml_MultiCatalog_ComplianceGaps(string name, string testCaseJson)
    {
        RunMultiCatalogCase(name, testCaseJson);
    }

    private static void RunAccessibilityCase(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        var manager = new SurfaceManager();

        if (tc.TryGetProperty("steps", out JsonElement stepsEl))
        {
            foreach (JsonElement step in stepsEl.EnumerateArray())
            {
                foreach (JsonElement msg in step.GetProperty("messages").EnumerateArray())
                {
                    manager.Process(msg);
                }

                AssertAccessibilityAssertions(manager, step.GetProperty("assertions"));
            }

            return;
        }

        foreach (JsonElement msg in tc.GetProperty("messages").EnumerateArray())
        {
            manager.Process(msg);
        }

        AssertAccessibilityAssertions(manager, tc.GetProperty("assertions"));
    }

    private static void RunCatalogCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        string action = tc.GetProperty("action").GetString()!;

        switch (action)
        {
            case "from_json":
                ExecuteCatalogFromJsonCase(name, tc);
                break;

            case "to_json":
                Assert.Fail(
                    $"[{name}] A2Ui.Core does not implement Catalog.ToJson() schema export for '{GetOptionalString(tc, "protocolVersion")}'."
                );
                break;

            case "round_trip":
                Assert.Fail(
                    $"[{name}] A2Ui.Core does not implement Catalog.FromJson()/ToJson() round-trip serialization."
                );
                break;

            case "validation_schema":
                Assert.Fail(
                    $"[{name}] A2Ui.Core does not implement bundled Catalog.ValidationSchema generation."
                );
                break;

            case "derive":
                Assert.Fail(
                    $"[{name}] A2Ui.Core does not implement Catalog.Derive(...) derivation."
                );
                break;

            default:
                Assert.Fail($"[{name}] Unsupported catalog.yaml action '{action}'.");
                break;
        }
    }

    private static void RunCommonTypesCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        string action = tc.GetProperty("action").GetString()!;

        if (action == "common_types_schema")
        {
            string expectFile = tc.GetProperty("expectFile").GetString()!;
            Assert.Fail(
                $"[{name}] A2Ui.Core does not implement common_types schema export matching '{expectFile}'."
            );
            return;
        }

        string protocolVersion = tc.GetProperty("protocolVersion").GetString()!;
        string definition = tc.GetProperty("definition").GetString()!;
        bool isV10 = protocolVersion == A2UiProtocol.Version10;
        JsonElement steps = tc.GetProperty("steps");

        int stepIndex = 0;
        foreach (JsonElement step in steps.EnumerateArray())
        {
            JsonElement value = step.GetProperty("value");
            bool expectError = step.TryGetProperty("expectError", out _);
            ValidateCommonTypeStep(name, stepIndex, definition, isV10, value, expectError);
            stepIndex++;
        }
    }

    private static void RunCompositionConstraintsCase(string name, string testCaseJson)
    {
        _ = name;
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        bool allowOrphans =
            tc.TryGetProperty("validationConfig", out JsonElement vcEl)
            && vcEl.TryGetProperty("allowOrphanComponents", out JsonElement aoEl)
            && aoEl.GetBoolean();

        Dictionary<string, CatalogComponentConstraint> constraints = ExtractCompositionConstraints(tc);
        var manager = new SurfaceManager(
            options: new SurfaceManagerOptions { ReportErrorsOnly = true, StrictMode = !allowOrphans }
        );
        var errors = new List<RendererToAgentMessage>();
        manager.ErrorReported += (_, msg) => errors.Add(msg);

        JsonElement? topExpectError = tc.TryGetProperty("expectError", out JsonElement topErrEl) ? topErrEl : null;

        foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
        {
            JsonElement? stepExpectError = step.TryGetProperty("expectError", out JsonElement stepErrEl)
                ? stepErrEl
                : topExpectError;

            foreach (JsonElement payloadMsg in step.GetProperty("payload").EnumerateArray())
            {
                if (
                    payloadMsg.TryGetProperty("createSurface", out JsonElement csEl)
                    && constraints.Count > 0
                    && csEl.TryGetProperty("components", out JsonElement inlineCompsEl)
                )
                {
                    ProcessCreateSurfaceWithInlineConstraints(manager, csEl, inlineCompsEl, constraints, errors);
                }
                else
                {
                    manager.Process(payloadMsg);
                    if (
                        payloadMsg.TryGetProperty("createSurface", out JsonElement csNoInlineEl)
                        && constraints.Count > 0
                        && manager.GetSurface(csNoInlineEl.GetProperty("surfaceId").GetString()!) is { } created
                    )
                    {
                        created.ComponentConstraints = constraints;
                    }
                }
            }

            if (stepExpectError is { } errEl)
            {
                AssertCompositionError(errors, errEl);
                return;
            }
        }

        Assert.Empty(errors);
        if (tc.TryGetProperty("expect", out JsonElement expectEl) && expectEl.TryGetProperty("surfaces", out JsonElement surfacesEl))
        {
            AssertExpectedSurfaces(manager, surfacesEl);
        }
    }

    private static void RunMultiCatalogCase(string name, string testCaseJson)
    {
        using var doc = JsonDocument.Parse(testCaseJson);
        JsonElement tc = doc.RootElement;
        string action = tc.GetProperty("action").GetString()!;

        if (action == "select_catalog")
        {
            ExecuteSelectCatalogCase(name, tc);
            return;
        }

        if (action == "validate")
        {
            ExecuteMultiCatalogValidateCase(name, tc);
            return;
        }

        Assert.Fail($"[{name}] Unsupported multi_catalog.yaml action '{action}'.");
    }

    private static void AssertAccessibilityAssertions(SurfaceManager manager, JsonElement assertions)
    {
        Surface? surface = manager.GetSurface("a11y_surface");
        Assert.NotNull(surface);

        if (!assertions.TryGetProperty("accessibilityTree", out JsonElement treeEl))
        {
            return;
        }

        foreach (JsonProperty entry in treeEl.EnumerateObject())
        {
            Assert.True(
                surface.Components.TryGetValue(entry.Name, out A2UiComponent? comp),
                $"Expected component '{entry.Name}' on surface 'a11y_surface'."
            );
            Assert.NotNull(comp);

            JsonElement expected = entry.Value;
            AccessibilityAttributes? a11y = comp.Accessibility;

            if (expected.TryGetProperty("label", out JsonElement labelEl))
            {
                string expectedLabel = labelEl.GetString()!;
                if (a11y?.Label is not null)
                {
                    Assert.Equal(expectedLabel, surface.DataModel.Resolve(a11y.Label));
                }
                else
                {
                    Assert.Fail(
                        $"Component '{entry.Name}' has no Accessibility.Label; A2Ui.Core does not infer implicit accessible labels from child text (expected '{expectedLabel}')."
                    );
                }
            }

            if (expected.TryGetProperty("description", out JsonElement descEl))
            {
                Assert.NotNull(a11y);
                Assert.NotNull(a11y.Description);
                Assert.Equal(descEl.GetString(), surface.DataModel.Resolve(a11y.Description));
            }

            if (expected.TryGetProperty("live", out JsonElement liveEl))
            {
                Assert.NotNull(a11y);
                Assert.NotNull(a11y.Live);
                Assert.Equal(liveEl.GetString(), a11y.Live);
            }

            if (expected.TryGetProperty("hidden", out JsonElement hiddenEl))
            {
                Assert.NotNull(a11y);
                Assert.NotNull(a11y.Hidden);
                JsonElement? resolvedHidden = surface.DataModel.ResolveJsonElement(a11y.Hidden);
                Assert.NotNull(resolvedHidden);
                Assert.Equal(hiddenEl.GetBoolean(), resolvedHidden.Value.GetBoolean());
            }

            if (expected.TryGetProperty("checked", out JsonElement checkedEl))
            {
                var cb = Assert.IsType<CheckBoxComponent>(comp);
                JsonElement? resolvedChecked = surface.DataModel.ResolveJsonElement(cb.Value);
                Assert.NotNull(resolvedChecked);
                Assert.Equal(checkedEl.GetBoolean(), resolvedChecked.Value.GetBoolean());
            }
        }
    }

    private static void ExecuteCatalogFromJsonCase(string name, JsonElement tc)
    {
        if (tc.TryGetProperty("catalogPath", out JsonElement catalogPathEl))
        {
            string catalogPath = catalogPathEl.GetString()!;
            string fullPath = Path.Combine(s_repoRoot, catalogPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                Assert.Fail(
                    $"[{name}] Fixture '{catalogPath}' is not present in this repository, and A2Ui.Core has no Catalog.FromJson() API."
                );
            }

            ExecuteExistingCatalogPathCase(name, tc);
            return;
        }

        JsonElement catalog = tc.GetProperty("catalog");
        bool expectError = tc.TryGetProperty("expectError", out _);

        switch (name)
        {
            case "test_v10_catalog_from_json_v1_0_attributes":
                CatalogSchemaDefinition schemaDef = CatalogSchemaDefinition.FromJson(catalog);
                Assert.Equal(tc.GetProperty("expect").GetProperty("catalogId").GetString(), schemaDef.CatalogId);
                Assert.NotNull(schemaDef.Components["CustomCard"].AllowedParents);
                Assert.NotNull(schemaDef.Components["CustomCard"].AllowedChildren);
                Assert.Equal(["Surface", "Row"], schemaDef.Components["CustomCard"].AllowedParents!.ToArray());
                Assert.Equal(["Button"], schemaDef.Components["CustomCard"].AllowedChildren!.ToArray());
                var attrFn = new FunctionDefinition
                {
                    Name = "fetchData",
                    ReturnType = "object",
                    AllowedCallers = AllowedCallers.AgentOnly,
                    RequiresUserActivation = false,
                };
                attrFn.Validate();
                break;

            case "test_v10_catalog_from_json_user_activation_agent_only_error":
            case "test_v10_catalog_from_json_user_activation_renderer_or_agent_error":
            case "test_v10_catalog_from_json_user_activation_renderer_only":
            case "test_v10_catalog_from_json_user_activation_error_in_function_left_out_of_union":
            case "test_v09_catalog_from_json_user_activation_agent_only_loads":
                ExecuteUserActivationCatalogCase(catalog, expectError, tc);
                break;

            case "test_v10_catalog_from_json_uax31_validation":
            case "test_v10_catalog_from_json_rejects_at_prefixed_function_name":
            case "test_v10_catalog_from_json_invalid_uax31_identifier_error":
            case "test_v10_uax31_invalid_component_name":
            case "test_v10_uax31_invalid_property_name":
            case "test_v10_uax31_invalid_function_name":
            case "test_v10_uax31_invalid_argument_name":
            case "test_v10_uax31_valid_non_ascii_identifier":
            case "test_v10_uax31_invalid_en_dash_component_name":
            case "test_v10_uax31_invalid_em_dash_property_name":
            case "test_v10_uax31_invalid_armenian_hyphen_function_name":
                ExecuteUax31CatalogCase(catalog, expectError);
                break;

            case "test_v10_uax31_standard_mixin_property_names_allowed":
            {
                const string CompJson = """
                        {
                          "id": "c1",
                          "component": "ValidComponent",
                          "@catalogId": "custom",
                          "@metadata": {},
                          "@accessibility": {},
                          "@checks": []
                        }
                        """;
                A2UiComponent? comp = JsonSerializer.Deserialize(CompJson, A2UiJsonUtilities.V10Context.A2UiComponent);
                Assert.NotNull(comp);
                Assert.Equal("ValidComponent", comp.Component);
                break;
            }

            case "test_v10_uax31_other_at_property_name_rejected":
            {
                const string BadCompJson = """
                        {
                          "id": "c1",
                          "component": "ValidComponent",
                          "@custom": "value"
                        }
                        """;
                Assert.Throws<JsonException>(
                    () => JsonSerializer.Deserialize(BadCompJson, A2UiJsonUtilities.V10Context.A2UiComponent)
                );
                Assert.Throws<A2UiMessageValidationException>(
                    () => Uax31Validator.ValidateIdentifier("@custom", "Property name")
                );
                break;
            }

            case "test_v09_catalog_from_json_allows_hyphen_identifiers":
            {
                const string V09CompJson = """{"id":"c1","component":"My-Component"}""";
                A2UiComponent? comp = JsonSerializer.Deserialize(V09CompJson, A2UiJsonUtilities.V09Context.A2UiComponent);
                Assert.NotNull(comp);
                Assert.Equal("My-Component", comp.Component);
                break;
            }

            case "test_v10_catalog_from_json_root_metadata_invalid_uax31_key_error":
            {
                JsonElement metadataEl = catalog.GetProperty("metadata");
                ComponentMetadata? meta = JsonSerializer.Deserialize(metadataEl, A2UiJsonUtilities.V10Context.ComponentMetadata);
                Assert.NotNull(meta);
                Assert.Throws<A2UiMessageValidationException>(() => meta.Validate());
                break;
            }

            case "test_v10_catalog_from_json_root_metadata_unrecognized_field_error":
            {
                JsonElement metadataEl = catalog.GetProperty("metadata");
                Assert.Throws<JsonException>(
                    () => JsonSerializer.Deserialize(metadataEl, A2UiJsonUtilities.V10Context.ComponentMetadata)
                );
                break;
            }

            default:
                Assert.Fail(
                    $"[{name}] A2Ui.Core does not implement Catalog.FromJson() (missing catalogId check, $ref resolution/rejection, union filtering, or leaf $defs validation)."
                );
                break;
        }
    }

    private static void ExecuteExistingCatalogPathCase(string name, JsonElement tc)
    {
        JsonElement expect = tc.GetProperty("expect");
        var adapter = new V10VersionAdapter();

        if (name is "test_v10_basic_catalog_from_json")
        {
            Assert.Fail(
                $"[{name}] A2Ui.Core does not implement Catalog.FromJson() or self-contained $ref localization for catalogs/basic/v1/catalog.json."
            );
            return;
        }

        if (expect.TryGetProperty("validComponents", out JsonElement validComps))
        {
            foreach (JsonElement comp in validComps.EnumerateArray())
            {
                string envelope = WrapCreateSurfaceV10(comp);
                InternalOperation op = adapter.AdaptAgentToRenderer(envelope);
                Assert.NotNull(op);
            }
        }

        if (expect.TryGetProperty("invalidComponents", out JsonElement invalidComps))
        {
            foreach (JsonElement comp in invalidComps.EnumerateArray())
            {
                string envelope = WrapCreateSurfaceV10(comp);
                string compId = comp.GetProperty("id").GetString()!;
                Exception? ex = Record.Exception(() => adapter.AdaptAgentToRenderer(envelope));
                Assert.True(
                    ex is A2UiMessageValidationException,
                    $"[{name}] Expected A2UiMessageValidationException for invalid component '{compId}', got {(ex is null ? "no exception (A2Ui.Core does not validate component function calls against catalog JSON schemas)" : ex.GetType().Name + ": " + ex.Message)}."
                );
            }
        }
    }

    private static string WrapCreateSurfaceV10(JsonElement component) =>
        $$"""{"version":"1.0","createSurface":{"surfaceId":"s1","catalogId":"{{A2UiProtocol.BasicCatalogIdV10}}","components":[{{component.GetRawText()}}] } }""";

    private static void ExecuteUserActivationCatalogCase(
        JsonElement catalog,
        bool expectError,
        JsonElement tc
    )
    {
        var defs = new List<FunctionDefinition>();
        foreach (JsonProperty fnProp in catalog.GetProperty("functions").EnumerateObject())
        {
            AllowedCallers callers = GetOptionalString(fnProp.Value, "allowedCallers") switch
            {
                "agentOnly" => AllowedCallers.AgentOnly,
                "rendererOrAgent" => AllowedCallers.RendererOrAgent,
                _ => AllowedCallers.RendererOnly,
            };
            bool reqActivation =
                fnProp.Value.TryGetProperty("requiresUserActivation", out JsonElement ruaEl)
                && ruaEl.GetBoolean();
            defs.Add(
                new FunctionDefinition
                {
                    Name = fnProp.Name,
                    ReturnType = GetOptionalString(fnProp.Value, "returnType"),
                    AllowedCallers = callers,
                    RequiresUserActivation = reqActivation,
                }
            );
        }

        if (expectError)
        {
            var ex = Assert.Throws<A2UiMessageValidationException>(() =>
            {
                foreach (FunctionDefinition def in defs)
                {
                    def.Validate();
                }
            });
            if (tc.GetProperty("expectError").TryGetProperty("message", out JsonElement msgEl))
            {
                Assert.Contains(msgEl.GetString()!, ex.Message, StringComparison.OrdinalIgnoreCase);
            }

            return;
        }

        foreach (FunctionDefinition def in defs)
        {
            def.Validate();
        }
    }

    private static void ExecuteUax31CatalogCase(JsonElement catalog, bool expectError)
    {
        void ValidateAll()
        {
            if (catalog.TryGetProperty("components", out JsonElement compsEl))
            {
                foreach (JsonProperty compProp in compsEl.EnumerateObject())
                {
                    Uax31Validator.ValidateComponentName(compProp.Name);
                    if (compProp.Value.TryGetProperty("properties", out JsonElement propsEl))
                    {
                        foreach (JsonProperty p in propsEl.EnumerateObject())
                        {
                            Uax31Validator.ValidateIdentifier(p.Name, "Property name");
                        }
                    }
                }
            }

            if (catalog.TryGetProperty("functions", out JsonElement funcsEl))
            {
                foreach (JsonProperty fnProp in funcsEl.EnumerateObject())
                {
                    Uax31Validator.ValidateIdentifier(fnProp.Name, "Function name");
                    if (
                        fnProp.Value.TryGetProperty("properties", out JsonElement fnPropsEl)
                        && fnPropsEl.TryGetProperty("args", out JsonElement argsObj)
                        && argsObj.TryGetProperty("properties", out JsonElement argPropsEl)
                    )
                    {
                        foreach (JsonProperty argProp in argPropsEl.EnumerateObject())
                        {
                            Uax31Validator.ValidateIdentifier(argProp.Name, "Argument name");
                        }
                    }
                }
            }
        }

        if (expectError)
        {
            Assert.Throws<A2UiMessageValidationException>(ValidateAll);
            return;
        }

        ValidateAll();
    }

    private static void ValidateCommonTypeStep(
        string caseName,
        int stepIndex,
        string definition,
        bool isV10,
        JsonElement value,
        bool expectError
    )
    {
        switch (definition)
        {
            case "Extensions":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        foreach (JsonProperty prop in value.EnumerateObject())
                        {
                            Uax31Validator.ValidateExtensionKey(prop.Name);
                        }
                    }
                );
                break;

            case "ComponentId":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () => Uax31Validator.ValidateIdentifier(value.GetString(), "ComponentId")
                );
                break;

            case "ComponentCommon":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        if (value.TryGetProperty("@metadata", out JsonElement metaEl))
                        {
                            ComponentMetadata? meta = JsonSerializer.Deserialize(
                                metaEl,
                                A2UiJsonUtilities.V10Context.ComponentMetadata
                            );
                            meta?.Validate();
                        }

                        if (value.TryGetProperty("@catalogId", out _))
                        {
                            string syntheticComp =
                                $$"""{"component":"Text","id":"{{value.GetProperty("id").GetString()}}","@catalogId":{{value.GetProperty("@catalogId").GetRawText()}}}""";
                            _ = JsonSerializer.Deserialize(syntheticComp, A2UiJsonUtilities.V10Context.A2UiComponent);
                        }
                    }
                );
                break;

            case "FunctionResponse":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        FunctionResponse response = JsonSerializer.Deserialize(
                            value,
                            A2UiJsonUtilities.V10Context.FunctionResponse
                        )!;
                        response.Validate();
                        string roundTrip = JsonSerializer.Serialize(
                            response,
                            A2UiJsonUtilities.V10Context.FunctionResponse
                        );
                        using var rtDoc = JsonDocument.Parse(roundTrip);
                        AssertJsonElementsEquivalent(value, rtDoc.RootElement);
                    }
                );
                break;

            case "IndexSystemFunction":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        FunctionCallValue call = JsonSerializer.Deserialize(
                            value,
                            A2UiJsonUtilities.V10Context.FunctionCallValue
                        )!;
                        if (call.Call != "@index")
                        {
                            throw new JsonException($"Expected '@call' to be '@index', got '{call.Call}'.");
                        }

                        string roundTrip = JsonSerializer.Serialize(
                            call,
                            A2UiJsonUtilities.V10Context.FunctionCallValue
                        );
                        using var rtDoc = JsonDocument.Parse(roundTrip);
                        AssertJsonElementsEquivalent(value, rtDoc.RootElement);
                    }
                );
                break;

            case "FunctionCall":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        var typeInfo = isV10
                            ? A2UiJsonUtilities.V10Context.FunctionCallValue
                            : A2UiJsonUtilities.V09Context.FunctionCallValue;
                        FunctionCallValue call = JsonSerializer.Deserialize(value, typeInfo)!;
                        string roundTrip = JsonSerializer.Serialize(call, typeInfo);
                        using var rtDoc = JsonDocument.Parse(roundTrip);
                        AssertJsonElementsEquivalent(value, rtDoc.RootElement);
                    }
                );
                break;

            case "DynamicValue":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        var typeInfo = isV10
                            ? A2UiJsonUtilities.V10Context.DynamicValue
                            : A2UiJsonUtilities.V09Context.DynamicValue;
                        DynamicValue dv = JsonSerializer.Deserialize(value, typeInfo)!;
                        string roundTrip = JsonSerializer.Serialize(dv, typeInfo);
                        using var rtDoc = JsonDocument.Parse(roundTrip);
                        AssertJsonElementsEquivalent(value, rtDoc.RootElement);
                    }
                );
                break;

            case "ChildList":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        var typeInfo = isV10
                            ? A2UiJsonUtilities.V10Context.ChildList
                            : A2UiJsonUtilities.V09Context.ChildList;
                        ChildList childList = JsonSerializer.Deserialize(value, typeInfo)!;
                        string roundTrip = JsonSerializer.Serialize(childList, typeInfo);
                        using var rtDoc = JsonDocument.Parse(roundTrip);
                        AssertJsonElementsEquivalent(value, rtDoc.RootElement);
                    }
                );
                break;

            case "Action":
                AssertCommonTypeAction(
                    caseName,
                    stepIndex,
                    expectError,
                    () =>
                    {
                        var typeInfo = isV10
                            ? A2UiJsonUtilities.V10Context.ComponentAction
                            : A2UiJsonUtilities.V09Context.ComponentAction;
                        ComponentAction action = JsonSerializer.Deserialize(value, typeInfo)!;
                        action.Validate();
                    }
                );
                break;

            case "Surface":
                Assert.Fail(
                    $"[{caseName}] step {stepIndex}: A2Ui.Core does not expose a JSON-schema DTO matching common_types.json#/$defs/Surface (Surfaces.Surface is a runtime state object)."
                );
                break;

            default:
                Assert.Fail($"[{caseName}] Unsupported common type definition '{definition}'.");
                break;
        }
    }

    private static void AssertCommonTypeAction(string caseName, int stepIndex, bool expectError, Action action)
    {
        if (expectError)
        {
            Exception? caught = null;
            try
            {
                action();
            }
            catch (Exception ex) when (ex is JsonException or A2UiMessageValidationException)
            {
                caught = ex;
            }

            Assert.True(
                caught is not null,
                $"[{caseName}] step {stepIndex}: Expected validation/deserialization error, but value was accepted."
            );
            return;
        }

        action();
    }

    private static Dictionary<string, CatalogComponentConstraint> ExtractCompositionConstraints(JsonElement tc)
    {
        if (!tc.TryGetProperty("catalog", out JsonElement catalogEl))
        {
            return new Dictionary<string, CatalogComponentConstraint>(StringComparer.Ordinal);
        }

        if (catalogEl.TryGetProperty("catalogSchema", out JsonElement nestedSchema))
        {
            return CatalogSchemaDefinition.FromJson(nestedSchema).Components;
        }

        return CatalogSchemaDefinition.FromJson(catalogEl).Components;
    }

    private static void ProcessCreateSurfaceWithInlineConstraints(
        SurfaceManager manager,
        JsonElement csEl,
        JsonElement inlineCompsEl,
        Dictionary<string, CatalogComponentConstraint> constraints,
        List<RendererToAgentMessage> errors
    )
    {
        string surfaceId = csEl.GetProperty("surfaceId").GetString()!;
        string? catalogId = GetOptionalString(csEl, "catalogId");
        var compList = new List<A2UiComponent>();
        foreach (JsonElement compEl in inlineCompsEl.EnumerateArray())
        {
            compList.Add(JsonSerializer.Deserialize(compEl, A2UiJsonUtilities.V10Context.A2UiComponent)!);
        }

        A2UiComponent[] comps = [.. compList];
        IReadOnlyList<RendererError> violations = CompositionValidator.Validate(surfaceId, comps, constraints);

        if (violations.Count > 0)
        {
            errors.Add(new RendererToAgentMessage { Version = A2UiProtocol.Version10, Error = violations[0] });
            return;
        }

        var createOnly = new AgentToRendererMessage
        {
            Version = A2UiProtocol.Version10,
            CreateSurface = new CreateSurface { SurfaceId = surfaceId, CatalogId = catalogId },
        };
        manager.Process(createOnly);
        Surface? surface = manager.GetSurface(surfaceId);
        Assert.NotNull(surface);
        surface.ComponentConstraints = constraints;
        manager.Process(
            new AgentToRendererMessage
            {
                Version = A2UiProtocol.Version10,
                UpdateComponents = new UpdateComponents { SurfaceId = surfaceId, Components = comps },
            }
        );
    }

    private static void AssertCompositionError(List<RendererToAgentMessage> errors, JsonElement errEl)
    {
        Assert.True(
            errors.Count > 0,
            $"Expected composition/integrity error '{GetOptionalString(errEl, "message")}', but no error was reported."
        );
        RendererError actual = errors[0].Error!;

        if (errEl.TryGetProperty("code", out JsonElement codeEl))
        {
            Assert.Equal(codeEl.GetString(), actual.Code);
        }

        if (errEl.TryGetProperty("surfaceId", out JsonElement sidEl))
        {
            Assert.Equal(sidEl.GetString(), actual.SurfaceId);
        }

        if (errEl.TryGetProperty("path", out JsonElement pathEl))
        {
            Assert.Equal(pathEl.GetString(), actual.Path);
        }

        if (errEl.TryGetProperty("message", out JsonElement msgEl))
        {
            Assert.Contains(msgEl.GetString()!, actual.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void AssertExpectedSurfaces(SurfaceManager manager, JsonElement surfacesEl)
    {
        foreach (JsonProperty surfaceProp in surfacesEl.EnumerateObject())
        {
            Surface? surface = manager.GetSurface(surfaceProp.Name);
            Assert.NotNull(surface);

            if (surfaceProp.Value.TryGetProperty("components", out JsonElement compsEl))
            {
                foreach (JsonProperty compProp in compsEl.EnumerateObject())
                {
                    Assert.True(
                        surface.Components.TryGetValue(compProp.Name, out A2UiComponent? comp),
                        $"Expected component '{compProp.Name}' on surface '{surfaceProp.Name}'."
                    );
                    Assert.NotNull(comp);
                    if (compProp.Value.TryGetProperty("component", out JsonElement typeEl))
                    {
                        Assert.Equal(typeEl.GetString(), comp.Component);
                    }

                    if (compProp.Value.TryGetProperty("children", out JsonElement childrenEl))
                    {
                        string[] expectedIds = [.. childrenEl.EnumerateArray().Select(c => c.GetString()!)];
                        Assert.Equal(expectedIds, comp.Children?.Ids ?? []);
                    }

                    if (compProp.Value.TryGetProperty("text", out JsonElement textEl))
                    {
                        Assert.Equal(textEl.GetString(), surface.DataModel.Resolve(comp.Text));
                    }
                }
            }
        }
    }

    private static void ExecuteSelectCatalogCase(string name, JsonElement tc)
    {
        JsonElement args = tc.GetProperty("args");
        JsonElement surfaceEl = args.GetProperty("surface");
        var surface = new Surface(
            surfaceEl.GetProperty("id").GetString()!,
            GetOptionalString(surfaceEl, "defaultCatalogId")
        )
        {
            SupportedCatalogIds =
            [
                .. surfaceEl.GetProperty("supportedCatalogIds").EnumerateArray().Select(x => x.GetString()!),
            ],
            ProtocolVersion = tc.GetProperty("catalog").GetProperty("protocolVersion").GetString(),
        };

        Assert.Fail(
            $"[{name}] A2Ui.Core Surface '{surface.SurfaceId}' stores DefaultCatalogId/SupportedCatalogIds/ProtocolVersion but does not implement multi-catalog resolution or cross-catalog protocol version validation."
        );
    }

    private static void ExecuteMultiCatalogValidateCase(string name, JsonElement tc)
    {
        var manager = new SurfaceManager();
        foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
        {
            foreach (JsonElement msg in step.GetProperty("payload").EnumerateArray())
            {
                manager.Process(msg);
            }
        }

        if (tc.TryGetProperty("expect", out JsonElement expectEl) && expectEl.TryGetProperty("surfaces", out JsonElement surfacesEl))
        {
            foreach (JsonProperty surfaceProp in surfacesEl.EnumerateObject())
            {
                Surface? surface = manager.GetSurface(surfaceProp.Name);
                Assert.NotNull(surface);
                if (surfaceProp.Value.TryGetProperty("components", out JsonElement compsEl))
                {
                    foreach (JsonProperty compProp in compsEl.EnumerateObject())
                    {
                        Assert.True(
                            surface.Components.TryGetValue(compProp.Name, out A2UiComponent? comp),
                            $"[{name}] Expected component '{compProp.Name}' on surface '{surfaceProp.Name}'; A2Ui.Core does not expand template children or evaluate @call bindings inside SurfaceManager."
                        );
                        Assert.NotNull(comp);
                        string expectedText = compProp.Value.GetProperty("text").GetString()!;
                        string? resolvedText = EvaluateTextBinding(comp.Text, surface.DataModel);
                        Assert.Equal(expectedText, resolvedText);
                    }
                }
            }
        }
    }

    private static string? EvaluateTextBinding(DynamicValue? value, DataModel dataModel)
    {
        if (value is DynamicValue.FunctionValue fv)
        {
            var registry = FunctionRegistry.CreateDefault();
            var args = new Dictionary<string, string?>(StringComparer.Ordinal);
            if (fv.Call.Args is not null)
            {
                foreach (KeyValuePair<string, JsonElement> kvp in fv.Call.Args)
                {
                    args[kvp.Key] = kvp.Value.ValueKind == JsonValueKind.String
                        ? kvp.Value.GetString()
                        : kvp.Value.GetRawText();
                }
            }

            return registry.Evaluate(fv.Call.Call, args);
        }

        return dataModel.Resolve(value);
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
