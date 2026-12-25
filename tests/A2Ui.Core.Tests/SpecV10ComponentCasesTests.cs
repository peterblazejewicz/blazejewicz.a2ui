using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Versioning;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class SpecV10ComponentCasesTests
{
    private static readonly HashSet<string> s_checkableComponentsGapDescriptions = new(StringComparer.Ordinal)
    {
        "TextField with invalid function returnType in check",
    };

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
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

    private static TheoryData<string, bool, string> LoadCases(
        string fileName,
        HashSet<string>? gapDescriptions = null,
        bool includeGaps = false
    )
    {
        TheoryData<string, bool, string> data = new();
        string path = Path.Combine(FindRepoRoot(), "specification", "v1_0", "test", "cases", fileName);
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));

        foreach (JsonElement test in doc.RootElement.GetProperty("tests").EnumerateArray())
        {
            string description = test.GetProperty("description").GetString()!;
            if (gapDescriptions is not null && gapDescriptions.Contains(description) != includeGaps)
            {
                continue;
            }

            bool valid = test.GetProperty("valid").GetBoolean();
            string rawData = test.GetProperty("data").GetRawText();
            data.Add(description, valid, rawData);
        }

        return data;
    }

    private static void AssertUpdateComponentsOutcome(bool expectedValid, string payloadJson)
    {
        V10VersionAdapter adapter = new();

        if (expectedValid)
        {
            InternalOperation op = adapter.AdaptAgentToRenderer(payloadJson);
            Assert.IsType<UpdateComponentsOp>(op);
            return;
        }

        Assert.Throws<A2UiMessageValidationException>(() => adapter.AdaptAgentToRenderer(payloadJson));
    }

    public static TheoryData<string, bool, string> ButtonChecksCases() =>
        LoadCases("button_checks.json");

    public static TheoryData<string, bool, string> CheckableComponentsCases() =>
        LoadCases("checkable_components.json", s_checkableComponentsGapDescriptions, includeGaps: false);

    public static TheoryData<string, bool, string> CheckableComponentsGapCases() =>
        LoadCases("checkable_components.json", s_checkableComponentsGapDescriptions, includeGaps: true);

    public static TheoryData<string, bool, string> IconChecksCases() =>
        LoadCases("icon_checks.json");

    public static TheoryData<string, bool, string> TabsChecksCases() =>
        LoadCases("tabs_checks.json");

    public static TheoryData<string, bool, string> TextVariantsCases() =>
        LoadCases("text_variants.json");

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(ButtonChecksCases))]
    public void SpecCases_ButtonChecks_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertUpdateComponentsOutcome(expectedValid, payloadJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CheckableComponentsCases))]
    public void SpecCases_CheckableComponents_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertUpdateComponentsOutcome(expectedValid, payloadJson);
    }

    // Gap: Catalog JSON-Schema validation — per-function returnType compatibility inside @checks
    // (formatString returning 'string' in a boolean check condition) is not yet enforced in Core (target: Phase 2 catalog schema validator).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(CheckableComponentsGapCases))]
    public void SpecCases_CheckableComponents_ComplianceGaps(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertUpdateComponentsOutcome(expectedValid, payloadJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(IconChecksCases))]
    public void SpecCases_IconChecks_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertUpdateComponentsOutcome(expectedValid, payloadJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(TabsChecksCases))]
    public void SpecCases_TabsChecks_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertUpdateComponentsOutcome(expectedValid, payloadJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(TextVariantsCases))]
    public void SpecCases_TextVariants_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertUpdateComponentsOutcome(expectedValid, payloadJson);
    }
}
