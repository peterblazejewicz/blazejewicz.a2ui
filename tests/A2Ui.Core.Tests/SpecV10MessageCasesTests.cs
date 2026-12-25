using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Capabilities;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Versioning;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class SpecV10MessageCasesTests
{
    private static readonly HashSet<string> s_callAgentFunctionGapDescriptions = new(StringComparer.Ordinal)
    {
        "CallAgentFunctionMessage: Valid message",
    };

    private static readonly HashSet<string> s_callFunctionGapDescriptions = new(StringComparer.Ordinal)
    {
        "CallRendererFunctionMessage: Invalid args (nested object in a single value)",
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

    private static RendererToAgentMessage DeserializeAndValidateRendererMessage(string payloadJson)
    {
        RendererToAgentMessage message =
            JsonSerializer.Deserialize<RendererToAgentMessage>(payloadJson, A2UiJsonUtilities.DefaultOptions)
            ?? throw new JsonException("Failed to deserialize RendererToAgentMessage from JSON.");
        message.Validate();
        return message;
    }

    private static void AssertRendererMessageOutcome(bool expectedValid, string payloadJson, Action<RendererToAgentMessage> assertPayload)
    {
        if (expectedValid)
        {
            RendererToAgentMessage message = DeserializeAndValidateRendererMessage(payloadJson);
            assertPayload(message);
            return;
        }

        Exception ex = Assert.ThrowsAny<Exception>(() => DeserializeAndValidateRendererMessage(payloadJson));
        Assert.True(
            ex is JsonException or A2UiMessageValidationException,
            $"Expected JsonException or A2UiMessageValidationException, got {ex.GetType().FullName}: {ex.Message}"
        );
    }

    private static void AssertCallFunctionMessageOutcome(bool expectedValid, string payloadJson)
    {
        V10VersionAdapter adapter = new();

        if (expectedValid)
        {
            InternalOperation op = adapter.AdaptAgentToRenderer(payloadJson);
            Assert.IsType<CallRendererFunctionOp>(op);
            return;
        }

        Assert.Throws<A2UiMessageValidationException>(() => adapter.AdaptAgentToRenderer(payloadJson));
    }

    public static TheoryData<string, bool, string> AgentCapabilitiesCases() =>
        LoadCases("agent_capabilities.json");

    public static TheoryData<string, bool, string> RendererMessagesCases() =>
        LoadCases("renderer_messages.json");

    public static TheoryData<string, bool, string> CallAgentFunctionMessageCases() =>
        LoadCases("call_agent_function_message.json", s_callAgentFunctionGapDescriptions, includeGaps: false);

    public static TheoryData<string, bool, string> CallAgentFunctionMessageGapCases() =>
        LoadCases("call_agent_function_message.json", s_callAgentFunctionGapDescriptions, includeGaps: true);

    public static TheoryData<string, bool, string> CallFunctionMessageCases() =>
        LoadCases("call_function_message.json", s_callFunctionGapDescriptions, includeGaps: false);

    public static TheoryData<string, bool, string> CallFunctionMessageGapCases() =>
        LoadCases("call_function_message.json", s_callFunctionGapDescriptions, includeGaps: true);

    public static TheoryData<string, bool, string> FunctionResponseCases() =>
        LoadCases("function_response.json");

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(AgentCapabilitiesCases))]
    public void SpecCases_AgentCapabilities_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;

        if (expectedValid)
        {
            AgentCapabilities? caps = JsonSerializer.Deserialize<AgentCapabilities>(
                payloadJson,
                A2UiJsonUtilities.DefaultOptions
            );
            Assert.NotNull(caps);
            Assert.NotNull(caps.V10);
            return;
        }

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<AgentCapabilities>(payloadJson, A2UiJsonUtilities.DefaultOptions)
        );
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(RendererMessagesCases))]
    public void SpecCases_RendererMessages_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;

        AssertRendererMessageOutcome(
            expectedValid,
            payloadJson,
            static msg => Assert.True(msg.Action is not null || msg.Error is not null)
        );
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CallAgentFunctionMessageCases))]
    public void SpecCases_CallAgentFunctionMessage_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;

        AssertRendererMessageOutcome(
            expectedValid,
            payloadJson,
            static msg => Assert.NotNull(msg.CallAgentFunction)
        );
    }

    // Gap: prose-vs-schema divergence in renderer_to_agent.json — schema omits 'catalogId' from required on
    // callAgentFunction.callFunction while prose and CallAgentFunction.Validate() mandate it (target: upstream spec alignment / Phase 2).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(CallAgentFunctionMessageGapCases))]
    public void SpecCases_CallAgentFunctionMessage_ComplianceGaps(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;

        AssertRendererMessageOutcome(
            expectedValid,
            payloadJson,
            static msg => Assert.NotNull(msg.CallAgentFunction)
        );
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(CallFunctionMessageCases))]
    public void SpecCases_CallFunctionMessage_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertCallFunctionMessageOutcome(expectedValid, payloadJson);
    }

    // Gap: Catalog JSON-Schema validation — per-function argument schema validation (required.args.value rejects plain objects)
    // is not yet enforced by A2Ui.Core DTOs/converters (target: Phase 2 catalog schema validator).
    [Theory(Explicit = true)]
    [Trait("Category", "ComplianceGap")]
    [MemberData(nameof(CallFunctionMessageGapCases))]
    public void SpecCases_CallFunctionMessage_ComplianceGaps(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;
        AssertCallFunctionMessageOutcome(expectedValid, payloadJson);
    }

    [Theory]
    [Trait("Category", "Conformance")]
    [MemberData(nameof(FunctionResponseCases))]
    public void SpecCases_FunctionResponse_MatchesExpectedOutcome(
        string description,
        bool expectedValid,
        string payloadJson
    )
    {
        _ = description;

        AssertRendererMessageOutcome(
            expectedValid,
            payloadJson,
            static msg => Assert.NotNull(msg.RendererFunctionResponse)
        );
    }

    [Fact]
    [Trait("Category", "Conformance")]
    public void SpecCases_FunctionResponse_PreservesExplicitNullValue()
    {
        string path = Path.Combine(FindRepoRoot(), "specification", "v1_0", "test", "cases", "function_response.json");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));

        JsonElement nullCase = default;
        bool found = false;
        foreach (JsonElement test in doc.RootElement.GetProperty("tests").EnumerateArray())
        {
            if (test.GetProperty("description").GetString() == "rendererFunctionResponse: Valid (scalar null value)")
            {
                nullCase = test.GetProperty("data");
                found = true;
                break;
            }
        }

        Assert.True(found);
        RendererToAgentMessage message = DeserializeAndValidateRendererMessage(nullCase.GetRawText());
        Assert.NotNull(message.RendererFunctionResponse);
        Assert.True(message.RendererFunctionResponse.Value is { ValueKind: JsonValueKind.Null });
        Assert.Null(message.RendererFunctionResponse.Error);
    }
}
