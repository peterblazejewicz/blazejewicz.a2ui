using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

/// <summary>
/// Executes all upstream cases in <c>conformance/core/adapter_conformance.yaml</c> directly
/// against the shared <c>Blazejewicz.A2Ui.Core</c> surface, evaluation, action, check,
/// accessibility, and RPC pipeline.
/// </summary>
public sealed class ConformanceAdapterTests
{
    private const string DefaultSurfaceId = "adapter_surface";

    private static readonly HashSet<string> s_bareDraftMixins = new(StringComparer.Ordinal)
    {
        "catalogId",
        "checks",
        "accessibility",
    };

    public static TheoryData<string, string> AdapterConformanceCases() =>
        ConformanceYamlLoader.LoadCoreTheoryData("adapter_conformance.yaml");

    [Theory]
    [MemberData(nameof(AdapterConformanceCases))]
    public void AdapterConformance_Case_Passes(string caseName, string caseJson)
    {
        using JsonDocument doc = JsonDocument.Parse(caseJson);
        JsonElement tc = doc.RootElement;

        bool strictMode = !tc.TryGetProperty("strictMode", out JsonElement strictEl) || strictEl.GetBoolean();
        using var harness = new HeadlessAdapterHarness(strictMode, tc);

        int stepIndex = 0;
        foreach (JsonElement step in tc.GetProperty("steps").EnumerateArray())
        {
            string op = step.GetProperty("op").GetString()!;
            string ctx = $"[{caseName}] step {stepIndex} ({op})";
            harness.ClearStepEvents();

            switch (op)
            {
                case "process_messages":
                    harness.ProcessMessages(step.GetProperty("messages"));
                    break;

                case "user_input":
                    harness.UserInput(
                        step.GetProperty("targetNode").GetString()!,
                        step.GetProperty("inputValue")
                    );
                    break;

                case "user_gesture":
                {
                    bool activation = !step.TryGetProperty("userActivation", out JsonElement actEl) || actEl.GetBoolean();
                    harness.InvokeAction(step.GetProperty("targetNode").GetString()!, activation);
                    break;
                }

                case "programmatic_invoke":
                {
                    bool activation = step.TryGetProperty("userActivation", out JsonElement actEl) && actEl.GetBoolean();
                    harness.InvokeAction(step.GetProperty("targetNode").GetString()!, activation);
                    break;
                }

                case "unmount_surface":
                    harness.Unmount();
                    break;

                default:
                    Assert.Fail($"{ctx}: unsupported op '{op}'.");
                    break;
            }

            AssertStepExpectations(harness, step, ctx);
            stepIndex++;
        }
    }

    private static void AssertStepExpectations(HeadlessAdapterHarness harness, JsonElement step, string ctx)
    {
        if (step.TryGetProperty("expectViewTree", out JsonElement expectedTree))
        {
            AdapterNode? root = harness.RootNode;
            Assert.True(root is not null, $"{ctx}: expected a mounted root node.");
            AssertNodeMatches(expectedTree, root!, ctx);
        }

        if (step.TryGetProperty("expectDataModel", out JsonElement expectedDm))
        {
            Surface? surface = harness.ActiveSurface;
            Assert.True(surface is not null, $"{ctx}: expected active surface for expectDataModel.");
            JsonNode? actualNode = JsonNode.Parse(surface!.DataModel.ToJson());
            JsonNode? expectedNode = JsonNode.Parse(expectedDm.GetRawText());
            Assert.True(
                JsonNode.DeepEquals(expectedNode, actualNode),
                $"{ctx}: DataModel mismatch. Expected {expectedDm.GetRawText()}, got {surface.DataModel.ToJson()}."
            );
        }

        if (step.TryGetProperty("expectActions", out JsonElement expectedActions))
        {
            Assert.Equal(expectedActions.GetArrayLength(), harness.StepActions.Count);
            int idx = 0;
            foreach (JsonElement exp in expectedActions.EnumerateArray())
            {
                UserActionEventArgs act = harness.StepActions[idx++];
                Assert.Equal(exp.GetProperty("name").GetString(), act.ActionName);
                Assert.Equal(exp.GetProperty("surfaceId").GetString(), act.SurfaceId);
                Assert.Equal(exp.GetProperty("sourceComponentId").GetString(), act.ComponentId);
                if (exp.TryGetProperty("context", out JsonElement expCtx))
                {
                    JsonObject actualCtx = [];
                    foreach ((string k, JsonElement v) in act.Context)
                    {
                        actualCtx[k] = JsonNode.Parse(v.GetRawText());
                    }

                    Assert.True(
                        JsonNode.DeepEquals(JsonNode.Parse(expCtx.GetRawText()), actualCtx),
                        $"{ctx}: action context mismatch. Expected {expCtx.GetRawText()}, got {actualCtx.ToJsonString()}."
                    );
                }
            }
        }

        if (step.TryGetProperty("expectErrors", out JsonElement expectedErrors))
        {
            Assert.Equal(expectedErrors.GetArrayLength(), harness.StepErrors.Count);
            int idx = 0;
            foreach (JsonElement exp in expectedErrors.EnumerateArray())
            {
                RendererError err = harness.StepErrors[idx++];
                if (exp.TryGetProperty("code", out JsonElement codeEl))
                {
                    Assert.Equal(codeEl.GetString(), err.Code);
                }

                if (exp.TryGetProperty("surfaceId", out JsonElement sidEl))
                {
                    string? actualSurfaceId = err.SurfaceId ?? harness.GetSurfaceIdForFunctionCall(err.FunctionCallId);
                    Assert.Equal(sidEl.GetString(), actualSurfaceId);
                }

                if (exp.TryGetProperty("message", out JsonElement msgEl))
                {
                    Assert.Contains(msgEl.GetString()!, err.Message, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        if (step.TryGetProperty("expectOutbound", out JsonElement expectedOutbound))
        {
            Assert.Equal(expectedOutbound.GetArrayLength(), harness.StepOutbound.Count);
            int idx = 0;
            foreach (JsonElement exp in expectedOutbound.EnumerateArray())
            {
                JsonElement act = harness.StepOutbound[idx++];
                AssertPatternMatches(exp, act, $"{ctx} expectOutbound[{idx - 1}]");
            }
        }

        if (step.TryGetProperty("expectSameViewIdentity", out JsonElement sameIds))
        {
            foreach (JsonElement pathEl in sameIds.EnumerateArray())
            {
                string nodePath = pathEl.GetString()!;
                Assert.True(
                    harness.PreviousIdentities.TryGetValue(nodePath, out object? before),
                    $"{ctx}: no prior identity recorded for '{nodePath}'."
                );
                AdapterNode? current = harness.ResolveNodePath(nodePath);
                Assert.True(current is not null, $"{ctx}: current node '{nodePath}' not found.");
                Assert.Same(before, current!.ViewIdentity);
            }
        }

        if (step.TryGetProperty("expectNewViewIdentity", out JsonElement newIds))
        {
            foreach (JsonElement pathEl in newIds.EnumerateArray())
            {
                string nodePath = pathEl.GetString()!;
                Assert.True(
                    harness.PreviousIdentities.TryGetValue(nodePath, out object? before),
                    $"{ctx}: no prior identity recorded for '{nodePath}'."
                );
                AdapterNode? current = harness.ResolveNodePath(nodePath);
                Assert.True(current is not null, $"{ctx}: current node '{nodePath}' not found.");
                Assert.NotSame(before, current!.ViewIdentity);
            }
        }

        if (step.TryGetProperty("expectAccessibilityTree", out JsonElement a11yMap))
        {
            foreach (JsonProperty prop in a11yMap.EnumerateObject())
            {
                AdapterNode? node = harness.FindNodeById(prop.Name);
                Assert.True(node is not null, $"{ctx}: accessibility node '{prop.Name}' not found.");
                JsonElement spec = prop.Value;
                if (spec.TryGetProperty("label", out JsonElement labelEl))
                {
                    Assert.Equal(labelEl.GetString(), node!.Accessibility.Label);
                }

                if (spec.TryGetProperty("description", out JsonElement descEl))
                {
                    Assert.Equal(descEl.GetString(), node!.Accessibility.Description);
                }

                if (spec.TryGetProperty("role", out JsonElement roleEl))
                {
                    Assert.Equal(roleEl.GetString(), node!.Role);
                }

                if (spec.TryGetProperty("live", out JsonElement liveEl))
                {
                    Assert.Equal(liveEl.GetString(), node!.Accessibility.Live);
                }

                if (spec.TryGetProperty("hidden", out JsonElement hiddenEl))
                {
                    Assert.Equal(hiddenEl.GetBoolean(), node!.Accessibility.IsHidden);
                }
            }
        }

        if (step.TryGetProperty("expectThemeAbsent", out JsonElement themeAbsentEl) && themeAbsentEl.GetBoolean())
        {
            Assert.True(harness.ActiveSurface is not null, $"{ctx}: expected active surface for expectThemeAbsent.");
            Assert.True(harness.ActiveSurface!.Theme is null, $"{ctx}: expected Theme to be null in permissive mode.");
        }

        if (step.TryGetProperty("expectSurfaceRemoved", out JsonElement removedEl) && removedEl.GetBoolean())
        {
            Assert.True(harness.ActiveSurface is null, $"{ctx}: expected surface to be removed.");
            Assert.True(harness.RootNode is null, $"{ctx}: expected view tree to be unmounted.");
        }

        if (step.TryGetProperty("expectActiveSubscriptions", out JsonElement subCountEl))
        {
            Assert.Equal(subCountEl.GetInt32(), harness.ActiveSubscriptionCount);
        }

        if (step.TryGetProperty("expectDisposedNodes", out JsonElement disposedEl))
        {
            foreach (JsonElement idEl in disposedEl.EnumerateArray())
            {
                string id = idEl.GetString()!;
                Assert.Contains(id, harness.DisposedNodeIds);
            }
        }
    }

    private static void AssertNodeMatches(JsonElement expected, AdapterNode actual, string ctx)
    {
        Assert.Equal(expected.GetProperty("id").GetString(), actual.Id);
        if (expected.TryGetProperty("type", out JsonElement typeEl))
        {
            Assert.Equal(typeEl.GetString(), actual.Type);
        }

        if (expected.TryGetProperty("state", out JsonElement stateEl))
        {
            Assert.Equal(stateEl.GetString(), actual.State);
        }

        if (expected.TryGetProperty("occupiesLayout", out JsonElement layoutEl))
        {
            Assert.Equal(layoutEl.GetBoolean(), actual.OccupiesLayout);
        }

        if (expected.TryGetProperty("text", out JsonElement textEl))
        {
            Assert.Equal(textEl.GetString(), actual.Text);
        }

        if (expected.TryGetProperty("badgeText", out JsonElement badgeEl))
        {
            Assert.Equal(badgeEl.GetString(), actual.BadgeText);
        }

        if (expected.TryGetProperty("url", out JsonElement urlEl))
        {
            Assert.Equal(urlEl.GetString(), actual.Url);
        }

        if (expected.TryGetProperty("name", out JsonElement nameEl))
        {
            Assert.Equal(nameEl.GetString(), actual.Name);
        }

        if (expected.TryGetProperty("axis", out JsonElement axisEl))
        {
            Assert.Equal(axisEl.GetString(), actual.Axis);
        }

        if (expected.TryGetProperty("value", out JsonElement valueEl))
        {
            JsonNode? expNode = JsonNode.Parse(valueEl.GetRawText());
            JsonNode? actNode = actual.Value is { } v ? JsonNode.Parse(v.GetRawText()) : null;
            Assert.True(
                JsonNode.DeepEquals(expNode, actNode),
                $"{ctx} node '{actual.Id}': value mismatch. Expected {valueEl.GetRawText()}, got {actual.Value?.GetRawText() ?? "<null>"}."
            );
        }

        if (expected.TryGetProperty("isValid", out JsonElement validEl))
        {
            Assert.Equal(validEl.GetBoolean(), actual.IsValid);
        }

        if (expected.TryGetProperty("validationErrors", out JsonElement errsEl))
        {
            List<string> expectedErrs = [.. errsEl.EnumerateArray().Select(static e => e.GetString()!)];
            Assert.Equal(expectedErrs, actual.ValidationErrors);
        }

        if (expected.TryGetProperty("validationResults", out JsonElement resultsEl))
        {
            Assert.Equal(resultsEl.GetArrayLength(), actual.ValidationResults.Count);
            int idx = 0;
            foreach (JsonElement exp in resultsEl.EnumerateArray())
            {
                CheckEvaluationResult act = actual.ValidationResults[idx++];
                Assert.Equal(exp.GetProperty("valid").GetBoolean(), act.IsValid);
                if (exp.TryGetProperty("code", out JsonElement codeEl))
                {
                    Assert.Equal(codeEl.GetString(), act.Code);
                }

                if (exp.TryGetProperty("message", out JsonElement msgEl))
                {
                    Assert.Equal(msgEl.GetString(), act.Message);
                }

                if (exp.TryGetProperty("severity", out JsonElement sevEl))
                {
                    Assert.Equal(sevEl.GetString(), act.Severity);
                }
            }
        }

        if (expected.TryGetProperty("hints", out JsonElement hintsEl))
        {
            List<string> expectedHints = [.. hintsEl.EnumerateArray().Select(static e => e.GetString()!)];
            Assert.Equal(expectedHints, actual.Hints);
        }

        if (expected.TryGetProperty("children", out JsonElement childrenEl))
        {
            Assert.Equal(childrenEl.GetArrayLength(), actual.Children.Count);
            int idx = 0;
            foreach (JsonElement childExp in childrenEl.EnumerateArray())
            {
                AssertNodeMatches(childExp, actual.Children[idx], $"{ctx}/{actual.Id}[{idx}]");
                idx++;
            }
        }
    }

    private static void AssertPatternMatches(JsonElement expected, JsonElement actual, string ctx)
    {
        if (
            expected.ValueKind == JsonValueKind.Object
            && expected.TryGetProperty("$match", out JsonElement matchEl)
            && matchEl.GetString() == "any"
        )
        {
            Assert.NotEqual(JsonValueKind.Undefined, actual.ValueKind);
            return;
        }

        if (expected.ValueKind == JsonValueKind.Object)
        {
            Assert.Equal(JsonValueKind.Object, actual.ValueKind);
            foreach (JsonProperty prop in expected.EnumerateObject())
            {
                Assert.True(actual.TryGetProperty(prop.Name, out JsonElement actualProp), $"{ctx}: missing property '{prop.Name}' in {actual.GetRawText()}.");
                AssertPatternMatches(prop.Value, actualProp, $"{ctx}.{prop.Name}");
            }

            return;
        }

        if (expected.ValueKind == JsonValueKind.Array)
        {
            Assert.Equal(JsonValueKind.Array, actual.ValueKind);
            Assert.Equal(expected.GetArrayLength(), actual.GetArrayLength());
            for (int i = 0; i < expected.GetArrayLength(); i++)
            {
                AssertPatternMatches(expected[i], actual[i], $"{ctx}[{i}]");
            }

            return;
        }

        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(expected.GetRawText()), JsonNode.Parse(actual.GetRawText())),
            $"{ctx}: expected {expected.GetRawText()}, got {actual.GetRawText()}."
        );
    }

    private sealed class AdapterNode
    {
        public required string Id { get; init; }
        public string? Type { get; set; }
        public string State { get; set; } = "resolved";
        public bool OccupiesLayout { get; set; } = true;
        public object ViewIdentity { get; } = new();
        public string? Text { get; set; }
        public string? BadgeText { get; set; }
        public string? Url { get; set; }
        public string? Name { get; set; }
        public string? Axis { get; set; }
        public JsonElement? Value { get; set; }
        public bool IsValid { get; set; } = true;
        public List<string> ValidationErrors { get; } = [];
        public List<CheckEvaluationResult> ValidationResults { get; } = [];
        public List<string> Hints { get; } = [];
        public AccessibilityProjectionResult Accessibility { get; set; }
        public string? Role { get; set; }
        public List<AdapterNode> Children { get; } = [];
        public int ActiveTabIndex { get; set; }
        public bool ModalOpen { get; set; }
        public List<IDisposable> Subscriptions { get; } = [];
    }

    private sealed class HeadlessAdapterHarness : IDisposable
    {
        private readonly SurfaceManager _surfaceManager;
        private readonly FunctionRegistry _functions;
        private readonly RpcHandler _rpcHandler;
        private readonly HashSet<string> _knownComponentTypes;
        private readonly Dictionary<string, Dictionary<string, string>> _customCatalogComponents = new(StringComparer.Ordinal);
        private readonly Dictionary<string, AdapterNode> _nodeCache = new(StringComparer.Ordinal);
        private readonly HashSet<string> _emittedDiagnostics = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _callIdToSurface = new(StringComparer.Ordinal);
        private readonly List<IDisposable> _modelSubscriptions = [];
        private TaskCompletionSource<bool>? _pendingErrorTcs;
        private string? _lastCallId;
        private bool _unmounted;

        public HeadlessAdapterHarness(bool strictMode, JsonElement testCase)
        {
            this._surfaceManager = new SurfaceManager(
                options: new SurfaceManagerOptions
                {
                    StrictMode = strictMode,
                    ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError,
                }
            );

            this._knownComponentTypes = new HashSet<string>(StringComparer.Ordinal)
            {
                "Text", "Image", "Icon", "Video", "AudioPlayer", "Divider",
                "Row", "Column", "List", "Card", "Tabs", "Modal",
                "Button", "TextField", "CheckBox", "ChoicePicker", "DateTimeInput", "Slider",
            };

            this._functions = new FunctionRegistryBuilder()
                .RegisterBasicCatalog()
                .Register("incrementCounter", args =>
                {
                    Surface? surface = this.ActiveSurface;
                    if (surface is null)
                    {
                        return null;
                    }

                    string path = args.TryGetValue("path", out string? p) && p is not null ? p : "/counter";
                    double step = 1;
                    if (
                        args.TryGetValue("step", out string? s)
                        && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                    )
                    {
                        step = parsed;
                    }

                    double current = 0;
                    if (surface.DataModel.TryGetValue(path, out JsonElement curEl) && curEl.ValueKind == JsonValueKind.Number)
                    {
                        current = curEl.GetDouble();
                    }

                    double updated = current + step;
                    surface.DataModel.Apply(path, InputValueCodec.SerializeNumber(updated));
                    return updated.ToString(CultureInfo.InvariantCulture);
                })
                .Build();

            this._rpcHandler = new RpcHandler(functionRegistry: this._functions);
            this._rpcHandler.MessageOutbound += msg =>
            {
                if (msg.CallAgentFunction is { } caf)
                {
                    this._lastCallId = caf.FunctionCallId;
                    this._callIdToSurface[caf.FunctionCallId] = caf.SurfaceId;
                    this._pendingErrorTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }

                string raw = JsonSerializer.Serialize(msg, A2UiJsonUtilities.V10Context.RendererToAgentMessage);
                using var doc = JsonDocument.Parse(raw);
                this.StepOutbound.Add(doc.RootElement.Clone());
            };

            if (testCase.TryGetProperty("catalogs", out JsonElement catalogsEl) && catalogsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement cat in catalogsEl.EnumerateArray())
                {
                    string catId = cat.GetProperty("catalogId").GetString()!;
                    if (cat.TryGetProperty("components", out JsonElement compsEl) && compsEl.ValueKind == JsonValueKind.Object)
                    {
                        Dictionary<string, string> compMap = new(StringComparer.Ordinal);
                        foreach (JsonProperty prop in compsEl.EnumerateObject())
                        {
                            compMap[prop.Name] = catId;
                        }

                        this._customCatalogComponents[catId] = compMap;
                    }

                    if (cat.TryGetProperty("functions", out JsonElement funcsEl) && funcsEl.ValueKind == JsonValueKind.Object)
                    {
                        foreach (JsonProperty prop in funcsEl.EnumerateObject())
                        {
                            this._rpcHandler.RegisterFunction(
                                new FunctionDefinition
                                {
                                    Name = prop.Name,
                                    CatalogId = catId,
                                    AllowedCallers = AllowedCallers.RendererOrAgent,
                                    ReturnType = prop.Value.TryGetProperty("returnType", out JsonElement rtEl)
                                        ? rtEl.GetString()
                                        : "string",
                                }
                            );
                        }
                    }
                }
            }

            this._surfaceManager.SurfaceDeleted += (_, e) => this.TeardownSurface(e.Surface);
            this._surfaceManager.AgentFunctionResponseReceived += (_, op) =>
            {
                var resp = new FunctionResponse
                {
                    FunctionCallId = op.FunctionCallId,
                    Value = op.Value,
                    Error = op.Error,
                };
                this._rpcHandler.HandleAgentFunctionResponse(resp);
                if (this._pendingErrorTcs is { } tcs)
                {
                    Assert.True(tcs.Task.Wait(TimeSpan.FromSeconds(5)), "Timed out waiting for async RPC error callback.");
                    this._pendingErrorTcs = null;
                }
            };
        }

        public Surface? ActiveSurface => this._surfaceManager.GetSurface(DefaultSurfaceId);
        public AdapterNode? RootNode { get; private set; }
        public List<UserActionEventArgs> StepActions { get; } = [];
        public List<RendererError> StepErrors { get; } = [];
        public List<JsonElement> StepOutbound { get; } = [];
        public Dictionary<string, object> PreviousIdentities { get; } = new(StringComparer.Ordinal);
        public HashSet<string> DisposedNodeIds { get; } = new(StringComparer.Ordinal);
        public int ActiveSubscriptionCount =>
            this._modelSubscriptions.Count + this.CountNodeSubscriptions(this.RootNode);

        public string? GetSurfaceIdForFunctionCall(string? functionCallId) =>
            functionCallId is not null && this._callIdToSurface.TryGetValue(functionCallId, out string? sid)
                ? sid
                : null;

        public void ClearStepEvents()
        {
            this.StepActions.Clear();
            this.StepErrors.Clear();
            this.StepOutbound.Clear();
            this.DisposedNodeIds.Clear();
            this.PreviousIdentities.Clear();
            if (this.RootNode is not null)
            {
                RecordIdentities(this.RootNode, this.RootNode.Id, this.PreviousIdentities);
            }
        }

        public void ProcessMessages(JsonElement messages)
        {
            bool hadSurface = this.ActiveSurface is not null;
            foreach (JsonElement rawMsg in messages.EnumerateArray())
            {
                JsonElement normalized = NormalizeDraftMessage(rawMsg, this._lastCallId);
                this._surfaceManager.Process(normalized);
            }

            if (this.ActiveSurface is { } surface && !this._unmounted)
            {
                if (!hadSurface)
                {
                    this._modelSubscriptions.Add(surface.DataModel.Subscribe("/", _ => { }));
                }

                this.RebuildTree(surface);
            }
        }

        public void UserInput(string targetNodeId, JsonElement inputValue)
        {
            Surface? surface = this.ActiveSurface;
            Assert.True(surface is not null, "No active surface for user_input.");
            AdapterNode? node = this.FindNodeById(targetNodeId);
            Assert.True(node is not null, $"Target node '{targetNodeId}' not found.");
            A2UiComponent comp = surface!.Components[targetNodeId];

            if (comp is TabsComponent && inputValue.ValueKind == JsonValueKind.Number)
            {
                node!.ActiveTabIndex = inputValue.GetInt32();
                this.RebuildTree(surface);
                return;
            }

            string? path = comp switch
            {
                TextFieldComponent tf => tf.Value?.AsPath?.DataPath,
                CheckBoxComponent cb => cb.Value?.AsPath?.DataPath,
                ChoicePickerComponent cp => cp.Value?.AsPath?.DataPath,
                SliderComponent sl => sl.Value?.AsPath?.DataPath,
                DateTimeInputComponent dt => dt.Value?.AsPath?.DataPath,
                _ => null,
            };

            Assert.True(!string.IsNullOrEmpty(path), $"Component '{targetNodeId}' has no writable @path binding.");
            surface.DataModel.Apply(path, inputValue.Clone());
            this.RebuildTree(surface);
        }

        public void InvokeAction(string targetNodeId, bool userActivation)
        {
            Surface? surface = this.ActiveSurface;
            Assert.True(surface is not null, "No active surface for action.");
            A2UiComponent comp = surface!.Components[targetNodeId];
            if (comp is not ButtonComponent { Action: { } action })
            {
                Assert.Fail($"Component '{targetNodeId}' is not a Button with an action.");
                return;
            }

            // If this button is the trigger of a Modal, mark that Modal open on user gesture.
            foreach (A2UiComponent other in surface.Components.Values)
            {
                if (
                    other is ModalComponent modal
                    && modal.Trigger == targetNodeId
                    && this._nodeCache.TryGetValue(modal.Id, out AdapterNode? modalNode)
                )
                {
                    modalNode.ModalOpen = true;
                }
            }

            var session = this.CreateSession(surface);
            ActionDispatcher.Dispatch(comp, action, session, userActivation);
            this.RebuildTree(surface);
        }

        public void Unmount()
        {
            this._unmounted = true;
            if (this.ActiveSurface is { } surface)
            {
                this.TeardownSurface(surface);
            }
        }

        public AdapterNode? ResolveNodePath(string path)
        {
            if (this.RootNode is null)
            {
                return null;
            }

            string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || parts[0] != this.RootNode.Id)
            {
                return null;
            }

            AdapterNode current = this.RootNode;
            for (int i = 1; i < parts.Length; i++)
            {
                if (parts[i] == "children" && i + 1 < parts.Length)
                {
                    int idx = int.Parse(parts[i + 1], CultureInfo.InvariantCulture);
                    if (idx < 0 || idx >= current.Children.Count)
                    {
                        return null;
                    }

                    current = current.Children[idx];
                    i++;
                }
                else
                {
                    return null;
                }
            }

            return current;
        }

        public AdapterNode? FindNodeById(string id) =>
            this.RootNode is null ? null : FindNodeRecursive(this.RootNode, id);

        public void Dispose()
        {
            foreach (IDisposable sub in this._modelSubscriptions)
            {
                sub.Dispose();
            }

            this._modelSubscriptions.Clear();
            foreach (AdapterNode node in this._nodeCache.Values)
            {
                DisposeNodeSubscriptions(node);
            }

            this._nodeCache.Clear();
        }

        private SurfaceEvaluationSession CreateSession(Surface surface) =>
            new(
                surface,
                this._functions,
                rpcHandler: this._rpcHandler,
                onUserAction: args =>
                {
                    this.StepActions.Add(args);
                    var outbound = new RendererToAgentMessage
                    {
                        Version = A2UiProtocol.Version10,
                        Action = new RendererAction
                        {
                            Name = args.ActionName,
                            SurfaceId = args.SurfaceId,
                            SourceComponentId = args.ComponentId ?? "",
                            Timestamp = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                            Context = args.Context.Count > 0
                                ? new Dictionary<string, JsonElement>(args.Context, StringComparer.Ordinal)
                                : null,
                        },
                    };
                    string raw = JsonSerializer.Serialize(outbound, A2UiJsonUtilities.V10Context.RendererToAgentMessage);
                    using var doc = JsonDocument.Parse(raw);
                    this.StepOutbound.Add(doc.RootElement.Clone());
                },
                onRendererError: err => this.RecordError(err)
            );

        private void RecordError(RendererError error)
        {
            this.StepErrors.Add(error);
            var outbound = new RendererToAgentMessage
            {
                Version = A2UiProtocol.Version10,
                Error = error,
            };
            string raw = JsonSerializer.Serialize(outbound, A2UiJsonUtilities.V10Context.RendererToAgentMessage);
            using var doc = JsonDocument.Parse(raw);
            this.StepOutbound.Add(doc.RootElement.Clone());
            this._pendingErrorTcs?.TrySetResult(true);
        }

        private void TeardownSurface(Surface surface)
        {
            foreach (IDisposable sub in this._modelSubscriptions)
            {
                sub.Dispose();
            }

            this._modelSubscriptions.Clear();
            foreach (AdapterNode node in this._nodeCache.Values)
            {
                DisposeNodeSubscriptions(node);
                this.DisposedNodeIds.Add(node.Id);
            }

            this._nodeCache.Clear();
            this.RootNode = null;
            surface.DataModel.Dispose();
        }

        private void RebuildTree(Surface surface)
        {
            if (!surface.Components.ContainsKey("root"))
            {
                return;
            }

            var liveNodes = new HashSet<string>(StringComparer.Ordinal);
            var session = this.CreateSession(surface);
            var ancestors = new HashSet<string>(StringComparer.Ordinal);
            this.RootNode = this.BuildNode(surface, "root", session, ancestors, liveNodes, cacheKey: "root", isTemplateItem: false);

            foreach (string existingKey in this._nodeCache.Keys.ToArray())
            {
                if (!liveNodes.Contains(existingKey))
                {
                    AdapterNode removed = this._nodeCache[existingKey];
                    DisposeNodeSubscriptions(removed);
                    this._nodeCache.Remove(existingKey);
                    this.DisposedNodeIds.Add(removed.Id);
                }
            }
        }

        private AdapterNode BuildNode(
            Surface surface,
            string id,
            SurfaceEvaluationSession session,
            HashSet<string> ancestors,
            HashSet<string> liveNodes,
            string cacheKey,
            bool isTemplateItem
        )
        {
            if (ancestors.Contains(id))
            {
                string diagKey = $"cyclic:{id}";
                if (this._emittedDiagnostics.Add(diagKey))
                {
                    this.RecordError(
                        new RendererError
                        {
                            Code = A2UiErrorCodes.CyclicReference,
                            SurfaceId = surface.SurfaceId,
                            Message = $"Cyclic reference detected for component '{id}'.",
                        }
                    );
                }

                return new AdapterNode
                {
                    Id = id,
                    State = "cyclic",
                    OccupiesLayout = false,
                };
            }

            if (!surface.Components.TryGetValue(id, out A2UiComponent? comp))
            {
                return this.GetOrCreateNode(cacheKey, id, type: null, state: "pending", occupiesLayout: false, liveNodes);
            }

            bool isKnown = this._knownComponentTypes.Contains(comp.Component)
                || (
                    !string.IsNullOrEmpty(comp.CatalogId)
                    && this._customCatalogComponents.TryGetValue(comp.CatalogId, out Dictionary<string, string>? catMap)
                    && catMap.ContainsKey(comp.Component)
                );

            if (!isKnown)
            {
                string diagKey = $"unknown:{id}:{comp.Component}";
                if (this._emittedDiagnostics.Add(diagKey))
                {
                    this.RecordError(
                        new RendererError
                        {
                            Code = A2UiErrorCodes.UnknownComponentType,
                            SurfaceId = surface.SurfaceId,
                            Message = $"Unknown component type '{comp.Component}' for '{id}'.",
                        }
                    );
                }

                return this.GetOrCreateNode(cacheKey, id, comp.Component, state: "unknown-type", occupiesLayout: false, liveNodes);
            }

            AdapterNode node = this.GetOrCreateNode(cacheKey, id, comp.Component, state: "resolved", occupiesLayout: true, liveNodes);
            DisposeNodeSubscriptions(node);
            node.Children.Clear();
            node.ValidationErrors.Clear();
            node.ValidationResults.Clear();
            node.Hints.Clear();
            node.IsValid = true;
            node.Role = comp is ButtonComponent ? "button" : null;
            node.Accessibility = AccessibilityProjection.Project(comp, session);

            using (session.BeginReadTracking(path => node.Subscriptions.Add(surface.DataModel.Subscribe(path, _ => { }))))
            {
                this.PopulateComponentProperties(node, comp, session);
                if (comp.Checks is { Length: > 0 })
                {
                    foreach (CheckEvaluationResult res in CheckEvaluator.EvaluateAll(comp, session))
                    {
                        node.ValidationResults.Add(res);
                        if (!res.IsValid)
                        {
                            if (string.Equals(res.Severity, "error", StringComparison.OrdinalIgnoreCase))
                            {
                                node.IsValid = false;
                                if (!string.IsNullOrEmpty(res.Message))
                                {
                                    node.ValidationErrors.Add(res.Message);
                                }
                            }
                            else if (string.Equals(res.Severity, "info", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(res.Message))
                            {
                                node.Hints.Add(res.Message);
                            }
                        }
                    }
                }
            }

            ancestors.Add(id);
            try
            {
                this.PopulateChildren(surface, comp, node, session, ancestors, liveNodes, cacheKey, isTemplateItem);
            }
            finally
            {
                ancestors.Remove(id);
            }

            return node;
        }

        private void PopulateComponentProperties(AdapterNode node, A2UiComponent comp, SurfaceEvaluationSession session)
        {
            switch (comp)
            {
                case TextComponent tc:
                    node.Text = session.Resolve(tc.Text);
                    break;
                case ImageComponent ic:
                    node.Url = session.Resolve(ic.Url);
                    break;
                case VideoComponent vc:
                    node.Url = session.Resolve(vc.Url);
                    break;
                case AudioPlayerComponent ac:
                    node.Url = session.Resolve(ac.Url);
                    break;
                case IconComponent icon:
                    node.Name = session.Resolve(icon.Name);
                    break;
                case DividerComponent dc:
                    node.Axis = dc.Axis;
                    break;
                case TextFieldComponent tf:
                    node.Value = session.ResolveJsonElement(tf.Value);
                    break;
                case CheckBoxComponent cb:
                    node.Value = session.ResolveJsonElement(cb.Value);
                    break;
                case ChoicePickerComponent cp:
                    node.Value = session.ResolveJsonElement(cp.Value);
                    break;
                case SliderComponent sl:
                    node.Value = session.ResolveJsonElement(sl.Value);
                    break;
                case DateTimeInputComponent dt:
                    node.Value = session.ResolveJsonElement(dt.Value);
                    break;
                case GenericComponent gc when gc.Properties.TryGetValue("badgeText", out JsonElement badgeEl):
                {
                    DynamicValue? dv = JsonSerializer.Deserialize(badgeEl, A2UiJsonUtilities.V10Context.DynamicValue);
                    node.BadgeText = session.Resolve(dv);
                    break;
                }
            }
        }

        private void PopulateChildren(
            Surface surface,
            A2UiComponent comp,
            AdapterNode node,
            SurfaceEvaluationSession session,
            HashSet<string> ancestors,
            HashSet<string> liveNodes,
            string cacheKey,
            bool isTemplateItem
        )
        {
            if (comp is TabsComponent tabs && tabs.Tabs is { Length: > 0 })
            {
                int activeIdx = Math.Clamp(node.ActiveTabIndex, 0, tabs.Tabs.Length - 1);
                string childId = tabs.Tabs[activeIdx].Child;
                node.Children.Add(this.BuildNode(surface, childId, session, ancestors, liveNodes, childId, isTemplateItem));
                return;
            }

            if (comp is ModalComponent modal)
            {
                if (!string.IsNullOrEmpty(modal.Trigger))
                {
                    node.Children.Add(this.BuildNode(surface, modal.Trigger, session, ancestors, liveNodes, modal.Trigger, isTemplateItem));
                }

                if (node.ModalOpen && !string.IsNullOrEmpty(modal.Content))
                {
                    node.Children.Add(this.BuildNode(surface, modal.Content, session, ancestors, liveNodes, modal.Content, isTemplateItem));
                }

                return;
            }

            if (comp.Child is not null)
            {
                string childKey = isTemplateItem ? $"{cacheKey}/{comp.Child}" : comp.Child;
                node.Children.Add(this.BuildNode(surface, comp.Child, session, ancestors, liveNodes, childKey, isTemplateItem));
                return;
            }

            if (comp.Children?.Ids is { } ids)
            {
                foreach (string childId in ids)
                {
                    string childKey = isTemplateItem ? $"{cacheKey}/{childId}" : childId;
                    node.Children.Add(this.BuildNode(surface, childId, session, ancestors, liveNodes, childKey, isTemplateItem));
                }

                return;
            }

            if (comp.Children?.Template is { } tmpl)
            {
                int count = surface.DataModel.GetArrayLength(tmpl.Path);
                string trimmed = tmpl.Path.TrimStart('/');
                for (int i = 0; i < count; i++)
                {
                    string itemBasePath = $"/{trimmed}/{i}";
                    SurfaceEvaluationSession itemSession = session.WithScope(itemBasePath, i);
                    string itemKey = $"{cacheKey}::template::{i}";
                    node.Children.Add(this.BuildNode(surface, tmpl.ComponentId, itemSession, ancestors, liveNodes, itemKey, isTemplateItem: true));
                }
            }
        }

        private AdapterNode GetOrCreateNode(
            string cacheKey,
            string id,
            string? type,
            string state,
            bool occupiesLayout,
            HashSet<string> liveNodes
        )
        {
            liveNodes.Add(cacheKey);
            if (this._nodeCache.TryGetValue(cacheKey, out AdapterNode? existing) && existing.Type == type)
            {
                existing.State = state;
                existing.OccupiesLayout = occupiesLayout;
                return existing;
            }

            if (existing is not null)
            {
                DisposeNodeSubscriptions(existing);
                this.DisposedNodeIds.Add(existing.Id);
            }

            var created = new AdapterNode
            {
                Id = id,
                Type = type,
                State = state,
                OccupiesLayout = occupiesLayout,
            };
            this._nodeCache[cacheKey] = created;
            return created;
        }

        private int CountNodeSubscriptions(AdapterNode? node)
        {
            if (node is null)
            {
                return 0;
            }

            int total = node.Subscriptions.Count;
            foreach (AdapterNode child in node.Children)
            {
                total += this.CountNodeSubscriptions(child);
            }

            return total;
        }

        private static void DisposeNodeSubscriptions(AdapterNode node)
        {
            foreach (IDisposable sub in node.Subscriptions)
            {
                sub.Dispose();
            }

            node.Subscriptions.Clear();
        }

        private static void RecordIdentities(AdapterNode node, string path, Dictionary<string, object> map)
        {
            map[path] = node.ViewIdentity;
            for (int i = 0; i < node.Children.Count; i++)
            {
                RecordIdentities(node.Children[i], $"{path}/children/{i}", map);
            }
        }

        private static AdapterNode? FindNodeRecursive(AdapterNode node, string id)
        {
            if (node.Id == id)
            {
                return node;
            }

            foreach (AdapterNode child in node.Children)
            {
                AdapterNode? found = FindNodeRecursive(child, id);
                if (found is not null)
                {
                    return found;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Normalizes residual upstream draft bare mixin keys (<c>catalogId</c>, <c>checks</c>, <c>accessibility</c>)
    /// on v1.0 component objects and substitutes <c>$ref: lastCallId</c> strictly inside the test loader so
    /// strict <see cref="Versioning.V10VersionAdapter"/> validation remains untouched.
    /// </summary>
    private static JsonElement NormalizeDraftMessage(JsonElement rawMsg, string? lastCallId)
    {
        JsonObject? obj = JsonNode.Parse(rawMsg.GetRawText())?.AsObject();
        if (obj is null)
        {
            return rawMsg;
        }

        if (obj["createSurface"] is JsonObject cs && cs["components"] is JsonArray csComps)
        {
            NormalizeComponentsArray(csComps);
        }

        if (obj["updateComponents"] is JsonObject uc && uc["components"] is JsonArray ucComps)
        {
            NormalizeComponentsArray(ucComps);
        }

        if (
            obj["agentFunctionResponse"] is JsonObject afr
            && afr["functionCallId"] is JsonObject refObj
            && refObj["$ref"]?.GetValue<string>() == "lastCallId"
            && !string.IsNullOrEmpty(lastCallId)
        )
        {
            afr["functionCallId"] = lastCallId;
        }

        using var doc = JsonDocument.Parse(obj.ToJsonString());
        return doc.RootElement.Clone();
    }

    [Fact]
    public void V10StrictMode_DefaultRejectsTheme_PermissiveDropsThemeAcrossOverloads()
    {
        const string ThemeJson = """
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "s1",
                "catalogId": "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
                "theme": { "primaryColor": "#112233" },
                "components": [{ "id": "root", "component": "Text", "text": "hi" }]
              }
            }
            """;

        SurfaceManager strictManager = new();
        Assert.Throws<A2UiMessageValidationException>(() => strictManager.Process(ThemeJson));
        A2UiProcessResult strictTry = strictManager.TryProcess(ThemeJson);
        Assert.False(strictTry.Succeeded);
        Assert.Equal(A2UiErrorCodes.ValidationFailed, strictTry.Diagnostics[0].Code);

        SurfaceManager permissiveManager = new(options: new SurfaceManagerOptions { StrictMode = false });
        permissiveManager.Process(ThemeJson);
        Assert.Null(permissiveManager.GetSurface("s1")!.Theme);

        A2UiProcessResult tryResult = permissiveManager.TryProcess(
            ThemeJson.Replace("\"s1\"", "\"s2\"", StringComparison.Ordinal)
        );
        Assert.True(tryResult.Succeeded);
        Assert.Null(permissiveManager.GetSurface("s2")!.Theme);

        using JsonDocument elemDoc = JsonDocument.Parse(ThemeJson.Replace("\"s1\"", "\"s4\"", StringComparison.Ordinal));
        A2UiProcessResult tryElemResult = permissiveManager.TryProcess(elemDoc.RootElement);
        Assert.True(tryElemResult.Succeeded);
        Assert.Null(permissiveManager.GetSurface("s4")!.Theme);

        Assert.False(((Versioning.V10VersionAdapter)Versioning.VersionAdapterFactory.GetAdapter(elemDoc.RootElement, strictMode: false)).StrictMode);
        Assert.True(((Versioning.V10VersionAdapter)Versioning.VersionAdapterFactory.GetAdapter(elemDoc.RootElement)).StrictMode);

        using JsonDocument themeDoc = JsonDocument.Parse("""{"primaryColor":"#112233"}""");
        AgentToRendererMessage typedMsg = new()
        {
            Version = A2UiProtocol.Version10,
            CreateSurface = new CreateSurface
            {
                SurfaceId = "s3",
                CatalogId = A2UiProtocol.BasicCatalogIdV10,
                Theme = themeDoc.RootElement.Clone(),
                Components = [new TextComponent { Id = "root", Text = DynamicValue.FromString("hi") }],
            },
        };
        Assert.Throws<A2UiMessageValidationException>(() => strictManager.Process(typedMsg));
        permissiveManager.Process(typedMsg);
        Assert.Null(permissiveManager.GetSurface("s3")!.Theme);

        Assert.True(new Versioning.V10VersionAdapter().StrictMode);
        Assert.False(((Versioning.V10VersionAdapter)Versioning.VersionAdapterFactory.GetAdapter(A2UiProtocol.Version10, strictMode: false)).StrictMode);
        Assert.True(((Versioning.V10VersionAdapter)Versioning.VersionAdapterFactory.GetAdapter(A2UiProtocol.Version10)).StrictMode);
    }

    [Fact]
    public void ActionDispatch_NestedOpenUrl_HonorsUserActivationFalse()
    {
        Surface surface = new("s1", A2UiProtocol.BasicCatalogIdV10) { Version = A2UiProtocolVersion.V10 };
        using JsonDocument nestedDoc = JsonDocument.Parse("""{"@call":"openUrl","args":{"url":"https://example.com"}}""");
        ComponentAction action = new()
        {
            FunctionCall = new FunctionCallValue
            {
                Call = "incrementCounter",
                Args = new Dictionary<string, JsonElement>
                {
                    ["step"] = nestedDoc.RootElement.Clone(),
                },
            },
        };
        ButtonComponent btn = new() { Id = "btn", Action = action };
        List<RendererError> errors = [];
        FunctionRegistry registry = new FunctionRegistryBuilder()
            .RegisterBasicCatalog()
            .Register("incrementCounter", static _ => "1")
            .Build();
        SurfaceEvaluationSession session = new(
            surface,
            registry,
            onRendererError: errors.Add
        );

        ActionDispatcher.Dispatch(btn, action, session, userActivation: false);

        Assert.Single(errors);
        Assert.Equal(A2UiErrorCodes.ExpressionError, errors[0].Code);
        Assert.Contains("openUrl", errors[0].Message, StringComparison.OrdinalIgnoreCase);
    }

    private static void NormalizeComponentsArray(JsonArray components)
    {
        foreach (JsonNode? item in components)
        {
            if (item is not JsonObject comp)
            {
                continue;
            }

            foreach (string bareKey in s_bareDraftMixins)
            {
                string prefixed = "@" + bareKey;
                if (comp.ContainsKey(bareKey) && !comp.ContainsKey(prefixed))
                {
                    JsonNode? value = comp[bareKey];
                    comp.Remove(bareKey);
                    comp[prefixed] = value;
                }
            }
        }
    }
}
