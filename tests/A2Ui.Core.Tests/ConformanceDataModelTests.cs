using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

/// <summary>
/// Executes all upstream cases in <c>conformance/core/data_model.yaml</c> directly against
/// <see cref="DataModel"/>.
/// </summary>
public sealed class ConformanceDataModelTests
{
    public static TheoryData<string, string> DataModelCases() =>
        ConformanceYamlLoader.LoadCoreTheoryData("data_model.yaml");

    [Theory]
    [MemberData(nameof(DataModelCases))]
    public void DataModel_ConformanceCase_Passes(string caseName, string caseJson)
    {
        using JsonDocument doc = JsonDocument.Parse(caseJson);
        JsonElement tc = doc.RootElement;

        using DataModel model = new();
        if (tc.TryGetProperty("initial", out JsonElement initial) && initial.ValueKind == JsonValueKind.Object)
        {
            model.SetSnapshot(initial);
        }

        List<string> notifications = [];
        List<IDisposable> subscriptions = [];
        if (tc.TryGetProperty("watch", out JsonElement watchEl) && watchEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement pathEl in watchEl.EnumerateArray())
            {
                string watchPath = pathEl.GetString()!;
                subscriptions.Add(model.Subscribe(watchPath, _ => notifications.Add(watchPath)));
            }
        }

        JsonObject? lastMutableInput = null;

        try
        {
            int stepIndex = 0;
            foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
            {
                string op = step.GetProperty("op").GetString()!;
                notifications.Clear();
                string stepContext = $"[{caseName}] step {stepIndex} ({op})";

                bool expectError = step.TryGetProperty("expect_error", out JsonElement errorSpec);
                Exception? caught = null;

                try
                {
                    switch (op)
                    {
                        case "get":
                            ExecuteGet(model, step, expectError, stepContext);
                            break;

                        case "set":
                        {
                            string path = step.GetProperty("path").GetString()!;
                            JsonElement rawValue = step.GetProperty("value");
                            JsonElement valueToApply;
                            if (rawValue.ValueKind == JsonValueKind.Object)
                            {
                                lastMutableInput = JsonNode.Parse(rawValue.GetRawText())!.AsObject();
                                valueToApply = ParseElement(lastMutableInput.ToJsonString());
                            }
                            else
                            {
                                valueToApply = rawValue;
                            }

                            model.Apply(path, valueToApply, deleteOnNull: false);
                            break;
                        }

                        case "delete":
                        {
                            string path = step.GetProperty("path").GetString()!;
                            model.Delete(path);
                            break;
                        }

                        case "dispose":
                            model.Dispose();
                            break;

                        case "mutate_input":
                        {
                            Assert.True(lastMutableInput is not null, $"{stepContext}: mutate_input called before any object set.");
                            string relPath = step.GetProperty("path").GetString()!;
                            string key = relPath.TrimStart('/');
                            JsonElement newVal = step.GetProperty("value");
                            lastMutableInput![key] = JsonNode.Parse(newVal.GetRawText());
                            break;
                        }

                        default:
                            Assert.Fail($"{stepContext}: unsupported op '{op}'.");
                            break;
                    }
                }
                catch (Exception ex) when (expectError)
                {
                    caught = ex;
                }

                if (expectError)
                {
                    Assert.True(caught is not null, $"{stepContext}: expected error {errorSpec.GetRawText()}, but operation succeeded.");
                    Assert.IsType<JsonException>(caught);
                    if (errorSpec.TryGetProperty("message", out JsonElement msgEl) && msgEl.ValueKind == JsonValueKind.String)
                    {
                        string expectedSubstr = msgEl.GetString()!;
                        Assert.Contains(expectedSubstr, caught!.Message, StringComparison.OrdinalIgnoreCase);
                    }
                }

                if (step.TryGetProperty("expect_notified", out JsonElement expectedNotifiedEl))
                {
                    List<string> expectedNotified = [.. expectedNotifiedEl.EnumerateArray().Select(static e => e.GetString()!)];
                    Assert.Equal(expectedNotified, notifications);
                }

                if (step.TryGetProperty("expect_values", out JsonElement expectedValuesEl))
                {
                    foreach (JsonProperty prop in expectedValuesEl.EnumerateObject())
                    {
                        bool found = model.TryGetValue(prop.Name, out JsonElement actualVal);
                        Assert.True(found, $"{stepContext}: expected watched path '{prop.Name}' to be present.");
                        AssertJsonEquals(prop.Value, actualVal, $"{stepContext} expect_values[{prop.Name}]");
                    }
                }

                stepIndex++;
            }
        }
        finally
        {
            foreach (IDisposable sub in subscriptions)
            {
                sub.Dispose();
            }
        }
    }

    private static void ExecuteGet(DataModel model, JsonElement step, bool expectError, string stepContext)
    {
        string path = step.GetProperty("path").GetString()!;
        bool found = model.TryGetValue(path, out JsonElement actual);
        if (expectError)
        {
            return;
        }

        if (step.TryGetProperty("expect_absent", out JsonElement absentEl) && absentEl.GetBoolean())
        {
            Assert.False(found, $"{stepContext}: expected path '{path}' to be absent, got {(found ? actual.GetRawText() : "<absent>")}.");
            return;
        }

        Assert.True(found, $"{stepContext}: expected path '{path}' to be present.");

        if (step.TryGetProperty("expect_type", out JsonElement typeEl))
        {
            string expectedType = typeEl.GetString()!;
            JsonValueKind expectedKind = expectedType switch
            {
                "list" => JsonValueKind.Array,
                "object" => JsonValueKind.Object,
                _ => throw new InvalidOperationException($"{stepContext}: unsupported expect_type '{expectedType}'."),
            };
            Assert.Equal(expectedKind, actual.ValueKind);
            return;
        }

        if (step.TryGetProperty("expect", out JsonElement expected))
        {
            AssertJsonEquals(expected, actual, stepContext);
        }
    }

    private static void AssertJsonEquals(JsonElement expected, JsonElement actual, string context)
    {
        JsonNode? expectedNode = JsonNode.Parse(expected.GetRawText());
        JsonNode? actualNode = JsonNode.Parse(actual.GetRawText());
        Assert.True(
            JsonNode.DeepEquals(expectedNode, actualNode),
            $"{context}: expected {expected.GetRawText()}, got {actual.GetRawText()}."
        );
    }

    private static JsonElement ParseElement(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    [Fact]
    public void Subscribe_DisposeSingleHandle_DetachesOnlyThatListener()
    {
        using DataModel model = new();
        int firstCount = 0;
        int secondCount = 0;

        using IDisposable first = model.Subscribe("/name", _ => firstCount++);
        using IDisposable second = model.Subscribe("/name", _ => secondCount++);

        model.Apply("/name", ParseElement("\"Ada\""));
        Assert.Equal(1, firstCount);
        Assert.Equal(1, secondCount);

        first.Dispose();
        model.Apply("/name", ParseElement("\"Grace\""));
        Assert.Equal(1, firstCount);
        Assert.Equal(2, secondCount);
    }

    [Theory]
    [InlineData("/__proto__/x")]
    [InlineData("/constructor/x")]
    [InlineData("/prototype/x")]
    public void DeleteAndSubscribe_RejectForbiddenSegments(string path)
    {
        using DataModel model = new();
        JsonException deleteEx = Assert.Throws<JsonException>(() => model.Delete(path));
        Assert.Contains("Forbidden path segment", deleteEx.Message, StringComparison.Ordinal);

        JsonException subEx = Assert.Throws<JsonException>(() => model.Subscribe(path, static _ => { }));
        Assert.Contains("Forbidden path segment", subEx.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Subscribe_NullListener_ThrowsArgumentNullException()
    {
        using DataModel model = new();
        Assert.Throws<ArgumentNullException>(() => model.Subscribe("/name", null!));
    }

    [Fact]
    public void SetSnapshotAndDeleteRoot_NotifyActiveSubscribers()
    {
        using DataModel model = new();
        List<string> notifications = [];
        using IDisposable nameSub = model.Subscribe("/name", _ => notifications.Add("/name"));
        using IDisposable rootSub = model.Subscribe("/", _ => notifications.Add("/"));

        model.SetSnapshot(ParseElement("""{"name":"Ada"}"""));
        Assert.Equal(["/name", "/"], notifications);

        notifications.Clear();
        model.Delete("/");
        Assert.Equal(["/name", "/"], notifications);
    }

    [Fact]
    public void Dispose_CalledInsideListener_StopsRemainingListenersFromFiring()
    {
        using DataModel model = new();
        List<string> notifications = [];
        using IDisposable first = model.Subscribe("/name", _ =>
        {
            notifications.Add("first");
            model.Dispose();
        });
        using IDisposable second = model.Subscribe("/name", _ => notifications.Add("second"));

        model.SetSnapshot(ParseElement("""{"name":"Ada"}"""));
        Assert.Equal(["first"], notifications);
    }
}
