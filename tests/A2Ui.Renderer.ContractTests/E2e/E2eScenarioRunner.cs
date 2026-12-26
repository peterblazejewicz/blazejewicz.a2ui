using System.Globalization;
using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Xunit;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.E2e;

/// <summary>
/// Loads and executes upstream A2UI end-to-end conformance scenarios under <c>conformance/e2e/</c>
/// against any <see cref="IA2UiRendererTestDriver"/> implementation.
/// </summary>
public static class E2eScenarioRunner
{
    private static readonly string[] s_surfaceOperationKeys =
    [
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface",
    ];

    /// <summary>
    /// Discovers and loads all YAML end-to-end conformance scenarios under
    /// <c>conformance/e2e</c> in deterministic ordinal order.
    /// </summary>
    public static IReadOnlyList<RendererContractCase> LoadAll()
    {
        IReadOnlyList<E2eScenario> scenarios = LoadScenarios();
        var cases = new List<RendererContractCase>(scenarios.Count);

        foreach (E2eScenario scenario in scenarios)
        {
            string displayName = FormatCaseName(scenario);
            cases.Add(new RendererContractCase(displayName, (driver, ct) => RunAsync(scenario, driver, ct)));
        }

        return cases;
    }

    /// <summary>
    /// Parses all YAML end-to-end scenario definitions under <c>conformance/e2e</c>.
    /// </summary>
    public static IReadOnlyList<E2eScenario> LoadScenarios()
    {
        string rootDir = Path.Combine(AppContext.BaseDirectory, "conformance", "e2e");
        if (!Directory.Exists(rootDir))
        {
            throw new DirectoryNotFoundException($"Could not locate e2e conformance directory '{rootDir}'.");
        }

        string[] files = [.. Directory.EnumerateFiles(rootDir, "*.yaml", SearchOption.AllDirectories)
            .OrderBy(path => Path.GetRelativePath(rootDir, path).Replace('\\', '/'), StringComparer.Ordinal)];

        var scenarios = new List<E2eScenario>();
        foreach (string filePath in files)
        {
            string relativePath = Path.GetRelativePath(rootDir, filePath).Replace('\\', '/');
            var yaml = new YamlStream();
            using var reader = new StringReader(File.ReadAllText(filePath));
            yaml.Load(reader);

            if (yaml.Documents.Count == 0 || yaml.Documents[0].RootNode is not YamlSequenceNode rootSeq)
            {
                throw new InvalidDataException($"Expected YAML sequence root in '{relativePath}'.");
            }

            foreach (YamlNode item in rootSeq.Children)
            {
                JsonElement scenarioJson = YamlNodeToJsonElement(item);
                scenarios.Add(ParseScenario(scenarioJson, relativePath));
            }
        }

        return scenarios;
    }

    /// <summary>
    /// Executes a single parsed <see cref="E2eScenario"/> against the specified renderer driver.
    /// </summary>
    public static async Task RunAsync(
        E2eScenario scenario,
        IA2UiRendererTestDriver driver,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(driver);

        string? targetSurfaceId = ResolveTargetSurfaceId(scenario);
        bool expectsError = scenario.Turns.Any(turn =>
            turn.ExpectOutbound is { Count: > 0 } outbound
            && outbound.Any(entry =>
                entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("error", out _)
            )
        );

        var options = new RendererDriverOptions
        {
            SurfaceId = targetSurfaceId,
            SurfaceManagerOptions = expectsError
                ? new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly }
                : null,
        };

        IRenderedSurfaceHandle? handle = null;
        try
        {
            for (int turnIndex = 0; turnIndex < scenario.Turns.Count; turnIndex++)
            {
                E2eTurn turn = scenario.Turns[turnIndex];
                string turnContext = $"{scenario.SourceFile} turn {turnIndex}";

                int actionStartIndex = handle?.Actions.Count ?? 0;
                int errorStartIndex = handle?.Errors.Count ?? 0;

                if (turnIndex == 0)
                {
                    handle = await driver
                        .MountAsync(turn.A2UiMessages, options, cancellationToken)
                        .ConfigureAwait(false);
                }
                else if (turn.A2UiMessages.Count > 0)
                {
                    await handle!
                        .ProcessMessagesAsync(turn.A2UiMessages, cancellationToken)
                        .ConfigureAwait(false);
                }
                else
                {
                    await handle!.RefreshAsync(cancellationToken).ConfigureAwait(false);
                }

                await AssertViewTreeAsync(handle, targetSurfaceId, turn.ExpectViewTree, turnContext, cancellationToken)
                    .ConfigureAwait(false);

                if (turn.ExpectErrors is { Count: 0 })
                {
                    int newErrorCount = handle.Errors.Count - errorStartIndex;
                    Assert.True(
                        newErrorCount == 0,
                        $"{turnContext}: expected 0 errors, got {newErrorCount}: {FormatErrors(handle.Errors, errorStartIndex)}"
                    );
                }

                await ExecuteUiOpsAsync(handle, turn.UiOps, turnContext, cancellationToken)
                    .ConfigureAwait(false);

                if (turn.ExpectDataModel is not null)
                {
                    AssertDataModels(handle, turn.ExpectDataModel, turnContext);
                }

                if (turn.ExpectOutbound is not null)
                {
                    AssertOutbound(handle, actionStartIndex, errorStartIndex, turn.ExpectOutbound, turnContext);
                }
            }
        }
        finally
        {
            if (handle is not null)
            {
                await handle.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private static string FormatCaseName(E2eScenario scenario)
    {
        string relativeNoExt = scenario.SourceFile.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)
            ? scenario.SourceFile[..^5]
            : scenario.SourceFile;
        string fileStem = Path.GetFileName(relativeNoExt);

        return string.Equals(fileStem, scenario.Name, StringComparison.Ordinal)
            ? relativeNoExt
            : $"{relativeNoExt} ({scenario.Name})";
    }

    private static string? ResolveTargetSurfaceId(E2eScenario scenario)
    {
        foreach (E2eTurn turn in scenario.Turns)
        {
            if (turn.ExpectViewTree.Count > 0)
            {
                return turn.ExpectViewTree.Keys.First();
            }
        }

        foreach (E2eTurn turn in scenario.Turns)
        {
            foreach (string rawJson in turn.A2UiMessages)
            {
                using JsonDocument doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                foreach (string opKey in s_surfaceOperationKeys)
                {
                    if (
                        doc.RootElement.TryGetProperty(opKey, out JsonElement opEl)
                        && opEl.ValueKind == JsonValueKind.Object
                        && opEl.TryGetProperty("surfaceId", out JsonElement idEl)
                        && idEl.ValueKind == JsonValueKind.String
                    )
                    {
                        return idEl.GetString();
                    }
                }
            }

            if (turn.UiOps.Count > 0)
            {
                return turn.UiOps[0].SurfaceId;
            }
        }

        return null;
    }

    private static async Task AssertViewTreeAsync(
        IRenderedSurfaceHandle handle,
        string? targetSurfaceId,
        IReadOnlyDictionary<string, E2eViewTreeNode?> expectViewTree,
        string turnContext,
        CancellationToken cancellationToken
    )
    {
        if (expectViewTree.Count == 0)
        {
            return;
        }

        IReadOnlyList<RenderedNodeSnapshot>? snapshots = null;
        IReadOnlyList<string>? visibleTexts = null;

        foreach ((string surfaceId, E2eViewTreeNode? expectedRoot) in expectViewTree)
        {
            if (expectedRoot is null)
            {
                Surface? managed = handle.SurfaceManager.GetSurface(surfaceId);
                Assert.True(
                    managed is null,
                    $"{turnContext}: expected surface '{surfaceId}' to be absent, but it exists in SurfaceManager."
                );

                if (
                    targetSurfaceId is null
                    || string.Equals(targetSurfaceId, surfaceId, StringComparison.Ordinal)
                )
                {
                    Assert.True(
                        handle.Surface is null,
                        $"{turnContext}: expected handle.Surface to be null for missing surface '{surfaceId}', but found '{handle.Surface?.SurfaceId}'."
                    );
                }

                continue;
            }

            Assert.True(
                handle.Surface is not null,
                $"{turnContext}: expected surface '{surfaceId}' to be mounted, but handle.Surface was null."
            );
            Assert.Equal(surfaceId, handle.Surface!.SurfaceId);

            snapshots ??= await handle.InspectTreeAsync(cancellationToken).ConfigureAwait(false);
            visibleTexts ??= await handle.GetVisibleTextsAsync(cancellationToken).ConfigureAwait(false);

            bool[] consumed = new bool[snapshots.Count];
            AssertViewTreeNode(
                expectedRoot,
                snapshots,
                visibleTexts,
                consumed,
                preferredTemplateIndex: null,
                path: $"{surfaceId}/{expectedRoot.Id}",
                turnContext
            );
        }
    }

    private static void AssertViewTreeNode(
        E2eViewTreeNode expected,
        IReadOnlyList<RenderedNodeSnapshot> snapshots,
        IReadOnlyList<string> visibleTexts,
        bool[] consumed,
        int? preferredTemplateIndex,
        string path,
        string turnContext
    )
    {
        int matchedIndex = FindMatchingSnapshotIndex(
            expected,
            snapshots,
            consumed,
            preferredTemplateIndex
        );

        if (matchedIndex < 0)
        {
            string available = string.Join(
                ", ",
                snapshots.Select((s, i) =>
                    $"[{i}:{s.ComponentId}:{s.ComponentType}:tpl={s.TemplateIndex?.ToString(CultureInfo.InvariantCulture) ?? "null"}:txt='{s.Text ?? ""}'{(consumed[i] ? "*" : "")}]"
                )
            );
            Assert.Fail(
                $"{turnContext}: missing expected node at '{path}' (id='{expected.Id}', type='{expected.Type}', text='{expected.Text}', label='{expected.Label}', value='{expected.Value}', preferredTemplateIndex={preferredTemplateIndex?.ToString(CultureInfo.InvariantCulture) ?? "null"}). Snapshots: [{available}]"
            );
        }

        consumed[matchedIndex] = true;
        RenderedNodeSnapshot actual = snapshots[matchedIndex];

        if (expected.Text is not null)
        {
            Assert.True(
                MatchesText(actual.Text, expected.Text) || MatchesVisibleText(visibleTexts, expected.Text),
                $"{turnContext}: node '{path}' expected text '{expected.Text}', but actual node text was '{actual.Text}'."
            );
        }

        if (expected.Label is not null)
        {
            Assert.True(
                MatchesLabel(actual, visibleTexts, expected.Label),
                $"{turnContext}: node '{path}' expected label '{expected.Label}', but accessibility label was '{actual.Accessibility.Label}' and node text was '{actual.Text}'."
            );
        }

        if (expected.Value is not null)
        {
            Assert.True(
                MatchesValue(actual.Value, expected.Value),
                $"{turnContext}: node '{path}' expected value '{expected.Value}', but actual value was '{actual.Value}'."
            );
        }

        if (expected.Children.Count == 0)
        {
            return;
        }

        var idCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (E2eViewTreeNode child in expected.Children)
        {
            idCounts[child.Id] = idCounts.GetValueOrDefault(child.Id) + 1;
        }

        var seenCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (E2eViewTreeNode child in expected.Children)
        {
            int occurrenceIndex = seenCounts.GetValueOrDefault(child.Id);
            seenCounts[child.Id] = occurrenceIndex + 1;

            int? childTemplateIndex = idCounts[child.Id] > 1
                ? occurrenceIndex
                : actual.TemplateIndex ?? preferredTemplateIndex;

            AssertViewTreeNode(
                child,
                snapshots,
                visibleTexts,
                consumed,
                childTemplateIndex,
                $"{path}/{child.Id}",
                turnContext
            );
        }
    }

    private static int FindMatchingSnapshotIndex(
        E2eViewTreeNode expected,
        IReadOnlyList<RenderedNodeSnapshot> snapshots,
        bool[] consumed,
        int? preferredTemplateIndex
    )
    {
        int bestIndex = -1;
        int bestScore = int.MinValue;

        for (int i = 0; i < snapshots.Count; i++)
        {
            if (consumed[i])
            {
                continue;
            }

            RenderedNodeSnapshot candidate = snapshots[i];
            if (!string.Equals(candidate.ComponentId, expected.Id, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.Equals(candidate.ComponentType, expected.Type, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int score = 0;

            if (preferredTemplateIndex.HasValue)
            {
                if (candidate.TemplateIndex == preferredTemplateIndex.Value)
                {
                    score += 100;
                }
                else if (candidate.TemplateIndex.HasValue)
                {
                    score -= 10;
                }
            }

            if (expected.Text is not null && MatchesText(candidate.Text, expected.Text))
            {
                score += 50;
            }

            if (expected.Label is not null && MatchesLabelOnNode(candidate, expected.Label))
            {
                score += 20;
            }

            if (expected.Value is not null && MatchesValue(candidate.Value, expected.Value))
            {
                score += 20;
            }

            // Favor earlier template indices when scores tie so repeated items bind deterministically.
            if (
                bestIndex < 0
                || score > bestScore
                || (
                    score == bestScore
                    && (candidate.TemplateIndex ?? int.MaxValue) < (snapshots[bestIndex].TemplateIndex ?? int.MaxValue)
                )
            )
            {
                bestIndex = i;
                bestScore = score;
            }
        }

        return bestIndex;
    }

    private static bool MatchesText(string? actual, string expected)
    {
        if (actual is null)
        {
            return false;
        }

        if (string.Equals(actual, expected, StringComparison.Ordinal))
        {
            return true;
        }

        string stripped = StripMarkdownHeadingPrefix(expected);
        return !string.Equals(stripped, expected, StringComparison.Ordinal)
            && string.Equals(actual.Trim(), stripped, StringComparison.Ordinal);
    }

    private static bool MatchesVisibleText(IReadOnlyList<string> visibleTexts, string expected)
    {
        string stripped = StripMarkdownHeadingPrefix(expected);
        foreach (string text in visibleTexts)
        {
            if (
                string.Equals(text, expected, StringComparison.Ordinal)
                || string.Equals(text.Trim(), stripped, StringComparison.Ordinal)
                || text.Contains(stripped, StringComparison.Ordinal)
            )
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesLabelOnNode(RenderedNodeSnapshot node, string expectedLabel) =>
        string.Equals(node.Accessibility.Label, expectedLabel, StringComparison.Ordinal)
        || string.Equals(node.Text, expectedLabel, StringComparison.Ordinal)
        || (
            node.Attributes.TryGetValue("label", out string? attrLabel)
            && string.Equals(attrLabel, expectedLabel, StringComparison.Ordinal)
        );

    private static bool MatchesLabel(
        RenderedNodeSnapshot node,
        IReadOnlyList<string> visibleTexts,
        string expectedLabel
    ) => MatchesLabelOnNode(node, expectedLabel) || MatchesVisibleText(visibleTexts, expectedLabel);

    private static bool MatchesValue(string? actual, string expected)
    {
        if (expected.Length == 0)
        {
            return string.IsNullOrEmpty(actual);
        }

        if (string.Equals(actual, expected, StringComparison.Ordinal))
        {
            return true;
        }

        // Native HTML datetime-local and desktop pickers omit trailing 'Z' offsets in widget values
        // while the underlying DataModel preserves the original ISO-8601 instant.
        if (
            actual is not null
            && DateTimeOffset.TryParse(expected, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset expectedDt)
            && DateTimeOffset.TryParse(actual, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset actualDt)
            && expectedDt.UtcDateTime == actualDt.UtcDateTime
        )
        {
            return true;
        }

        return false;
    }

    private static string StripMarkdownHeadingPrefix(string text)
    {
        int i = 0;
        while (i < text.Length && i < 6 && text[i] == '#')
        {
            i++;
        }

        if (i > 0 && i < text.Length && char.IsWhiteSpace(text[i]))
        {
            return text[i..].TrimStart();
        }

        return text;
    }

    private static async Task ExecuteUiOpsAsync(
        IRenderedSurfaceHandle handle,
        IReadOnlyList<E2eUiOp> uiOps,
        string turnContext,
        CancellationToken cancellationToken
    )
    {
        foreach (E2eUiOp op in uiOps)
        {
            int templateIndex = op.TemplateIndex ?? 0;
            switch (op.Op)
            {
                case "user_input":
                    await handle
                        .SetTextAsync(op.TargetNode, op.InputValue ?? string.Empty, templateIndex, cancellationToken)
                        .ConfigureAwait(false);
                    break;

                case "user_gesture":
                    await handle
                        .ClickAsync(op.TargetNode, templateIndex, cancellationToken)
                        .ConfigureAwait(false);
                    break;

                default:
                    throw new NotSupportedException(
                        $"{turnContext}: unsupported uiOp '{op.Op}' targeting '{op.TargetNode}' on surface '{op.SurfaceId}'."
                    );
            }
        }
    }

    private static void AssertDataModels(
        IRenderedSurfaceHandle handle,
        IReadOnlyDictionary<string, JsonElement> expectedDataModels,
        string turnContext
    )
    {
        foreach ((string surfaceId, JsonElement expectedModel) in expectedDataModels)
        {
            Surface? surface =
                handle.SurfaceManager.GetSurface(surfaceId)
                ?? (
                    string.Equals(handle.Surface?.SurfaceId, surfaceId, StringComparison.Ordinal)
                        ? handle.Surface
                        : null
                );

            Assert.True(
                surface is not null,
                $"{turnContext}: expected surface '{surfaceId}' for expectDataModel assertion, but it was not found."
            );

            using JsonDocument actualDoc = JsonDocument.Parse(surface!.DataModel.ToJson());
            AssertJsonMatches(
                expectedModel,
                actualDoc.RootElement,
                path: "$",
                allowExtraProperties: false,
                context: $"{turnContext} dataModel[{surfaceId}]"
            );
        }
    }

    private static void AssertOutbound(
        IRenderedSurfaceHandle handle,
        int actionStartIndex,
        int errorStartIndex,
        IReadOnlyList<JsonElement> expectedOutbound,
        string turnContext
    )
    {
        var actualSerialized = new List<JsonElement>();

        for (int i = actionStartIndex; i < handle.Actions.Count; i++)
        {
            UserActionEventArgs action = handle.Actions[i];
            Surface? surface =
                handle.SurfaceManager.GetSurface(action.SurfaceId)
                ?? handle.Surface;

            Assert.True(
                surface is not null,
                $"{turnContext}: cannot serialize action '{action.ActionName}' because surface '{action.SurfaceId}' is not available."
            );

            string json = A2UiActionSerializer.Serialize(action, surface!);
            using JsonDocument doc = JsonDocument.Parse(json);
            actualSerialized.Add(doc.RootElement.Clone());
        }

        for (int i = errorStartIndex; i < handle.Errors.Count; i++)
        {
            RendererToAgentMessage error = handle.Errors[i];
            string json = JsonSerializer.Serialize(error, A2UiJsonSerializerContext.Default.RendererToAgentMessage);
            using JsonDocument doc = JsonDocument.Parse(json);
            actualSerialized.Add(doc.RootElement.Clone());
        }

        Assert.True(
            actualSerialized.Count == expectedOutbound.Count,
            $"{turnContext}: expected {expectedOutbound.Count} outbound message(s), got {actualSerialized.Count}. Actual: [{string.Join(", ", actualSerialized.Select(e => e.GetRawText()))}]"
        );

        for (int i = 0; i < expectedOutbound.Count; i++)
        {
            AssertJsonMatches(
                expectedOutbound[i],
                actualSerialized[i],
                path: "$",
                allowExtraProperties: true,
                context: $"{turnContext} outbound[{i}]"
            );
        }
    }

    private static void AssertJsonMatches(
        JsonElement expected,
        JsonElement actual,
        string path,
        bool allowExtraProperties,
        string context
    )
    {
        if (IsWildcardAny(expected))
        {
            return;
        }

        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                Assert.True(
                    actual.ValueKind == JsonValueKind.Object,
                    $"{context} at {path}: expected object, got {actual.ValueKind} ({actual.GetRawText()})."
                );

                foreach (JsonProperty expectedProp in expected.EnumerateObject())
                {
                    Assert.True(
                        actual.TryGetProperty(expectedProp.Name, out JsonElement actualProp),
                        $"{context} at {path}: missing expected property '{expectedProp.Name}'. Actual: {actual.GetRawText()}"
                    );

                    AssertJsonMatches(
                        expectedProp.Value,
                        actualProp,
                        $"{path}.{expectedProp.Name}",
                        allowExtraProperties,
                        context
                    );
                }

                if (!allowExtraProperties)
                {
                    foreach (JsonProperty actualProp in actual.EnumerateObject())
                    {
                        Assert.True(
                            expected.TryGetProperty(actualProp.Name, out _),
                            $"{context} at {path}: unexpected extra property '{actualProp.Name}'. Actual: {actual.GetRawText()}"
                        );
                    }
                }

                break;

            case JsonValueKind.Array:
                Assert.True(
                    actual.ValueKind == JsonValueKind.Array,
                    $"{context} at {path}: expected array, got {actual.ValueKind} ({actual.GetRawText()})."
                );

                int expectedLen = expected.GetArrayLength();
                int actualLen = actual.GetArrayLength();
                Assert.True(
                    expectedLen == actualLen,
                    $"{context} at {path}: expected array length {expectedLen}, got {actualLen}. Actual: {actual.GetRawText()}"
                );

                for (int i = 0; i < expectedLen; i++)
                {
                    AssertJsonMatches(expected[i], actual[i], $"{path}[{i}]", allowExtraProperties, context);
                }

                break;

            case JsonValueKind.String:
                Assert.True(
                    actual.ValueKind == JsonValueKind.String
                        && string.Equals(actual.GetString(), expected.GetString(), StringComparison.Ordinal),
                    $"{context} at {path}: expected string {expected.GetRawText()}, got {actual.GetRawText()}."
                );
                break;

            case JsonValueKind.Number:
                Assert.True(
                    actual.ValueKind == JsonValueKind.Number && NumbersEqual(expected, actual),
                    $"{context} at {path}: expected number {expected.GetRawText()}, got {actual.GetRawText()}."
                );
                break;

            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                Assert.True(
                    actual.ValueKind == expected.ValueKind,
                    $"{context} at {path}: expected {expected.ValueKind}, got {actual.ValueKind} ({actual.GetRawText()})."
                );
                break;

            default:
                Assert.Fail($"{context} at {path}: unsupported expected JSON kind {expected.ValueKind}.");
                break;
        }
    }

    private static bool IsWildcardAny(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        int count = 0;
        bool isMatchAny = false;
        foreach (JsonProperty prop in element.EnumerateObject())
        {
            count++;
            if (
                prop.Name == "$match"
                && prop.Value.ValueKind == JsonValueKind.String
                && prop.Value.GetString() == "any"
            )
            {
                isMatchAny = true;
            }
        }

        return count == 1 && isMatchAny;
    }

    private static bool NumbersEqual(JsonElement expected, JsonElement actual)
    {
        if (expected.TryGetDecimal(out decimal expDec) && actual.TryGetDecimal(out decimal actDec))
        {
            return expDec == actDec;
        }

        return expected.GetDouble().Equals(actual.GetDouble());
    }

    private static string FormatErrors(IReadOnlyList<RendererToAgentMessage> errors, int startIndex) =>
        string.Join(
            "; ",
            errors
                .Skip(startIndex)
                .Select(e => e.Error is not null ? $"{e.Error.Code}: {e.Error.Message}" : e.Version)
        );

    private static E2eScenario ParseScenario(JsonElement json, string sourceFile)
    {
        string name = json.GetProperty("name").GetString() ?? throw new InvalidDataException($"Missing 'name' in '{sourceFile}'.");
        string description = json.TryGetProperty("description", out JsonElement descEl) ? descEl.GetString() ?? string.Empty : string.Empty;
        string protocolVersion = json.TryGetProperty("protocolVersion", out JsonElement verEl) ? verEl.GetString() ?? string.Empty : string.Empty;

        var turns = new List<E2eTurn>();
        if (json.TryGetProperty("turns", out JsonElement turnsEl) && turnsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement turnEl in turnsEl.EnumerateArray())
            {
                turns.Add(ParseTurn(turnEl));
            }
        }

        return new E2eScenario(name, description, protocolVersion, sourceFile, turns);
    }

    private static E2eTurn ParseTurn(JsonElement turnEl)
    {
        string? userText = turnEl.TryGetProperty("userText", out JsonElement userEl) && userEl.ValueKind == JsonValueKind.String
            ? userEl.GetString()
            : null;

        var a2uiMessages = new List<string>();
        if (turnEl.TryGetProperty("expectWire", out JsonElement wireEl) && wireEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement wireItem in wireEl.EnumerateArray())
            {
                if (
                    wireItem.ValueKind == JsonValueKind.Object
                    && wireItem.TryGetProperty("a2ui", out JsonElement a2uiEl)
                    && a2uiEl.ValueKind == JsonValueKind.Array
                )
                {
                    foreach (JsonElement msgEl in a2uiEl.EnumerateArray())
                    {
                        a2uiMessages.Add(msgEl.GetRawText());
                    }
                }
            }
        }

        var expectViewTree = new Dictionary<string, E2eViewTreeNode?>(StringComparer.Ordinal);
        if (turnEl.TryGetProperty("expectViewTree", out JsonElement treeMapEl) && treeMapEl.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in treeMapEl.EnumerateObject())
            {
                expectViewTree[prop.Name] = prop.Value.ValueKind == JsonValueKind.Null
                    ? null
                    : ParseViewTreeNode(prop.Value);
            }
        }

        List<JsonElement>? expectErrors = null;
        if (turnEl.TryGetProperty("expectErrors", out JsonElement errsEl) && errsEl.ValueKind == JsonValueKind.Array)
        {
            expectErrors = [.. errsEl.EnumerateArray().Select(e => e.Clone())];
        }

        var uiOps = new List<E2eUiOp>();
        if (turnEl.TryGetProperty("uiOps", out JsonElement opsEl) && opsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement opEl in opsEl.EnumerateArray())
            {
                int? templateIndex =
                    opEl.TryGetProperty("templateIndex", out JsonElement tplEl) && tplEl.ValueKind == JsonValueKind.Number
                        ? tplEl.GetInt32()
                        : null;

                uiOps.Add(new E2eUiOp(
                    Op: opEl.GetProperty("op").GetString() ?? string.Empty,
                    SurfaceId: opEl.GetProperty("surfaceId").GetString() ?? string.Empty,
                    TargetNode: opEl.GetProperty("targetNode").GetString() ?? string.Empty,
                    InputValue: opEl.TryGetProperty("inputValue", out JsonElement inputEl) && inputEl.ValueKind == JsonValueKind.String
                        ? inputEl.GetString()
                        : null,
                    TemplateIndex: templateIndex
                ));
            }
        }

        Dictionary<string, JsonElement>? expectDataModel = null;
        if (turnEl.TryGetProperty("expectDataModel", out JsonElement dmEl) && dmEl.ValueKind == JsonValueKind.Object)
        {
            expectDataModel = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (JsonProperty prop in dmEl.EnumerateObject())
            {
                expectDataModel[prop.Name] = prop.Value.Clone();
            }
        }

        List<JsonElement>? expectOutbound = null;
        if (turnEl.TryGetProperty("expectOutbound", out JsonElement outEl) && outEl.ValueKind == JsonValueKind.Array)
        {
            expectOutbound = [.. outEl.EnumerateArray().Select(e => e.Clone())];
        }

        return new E2eTurn(userText, a2uiMessages, expectViewTree, expectErrors, uiOps, expectDataModel, expectOutbound);
    }

    private static E2eViewTreeNode ParseViewTreeNode(JsonElement nodeEl)
    {
        string id = nodeEl.GetProperty("id").GetString() ?? string.Empty;
        string type = nodeEl.GetProperty("type").GetString() ?? string.Empty;
        string? text = nodeEl.TryGetProperty("text", out JsonElement textEl) && textEl.ValueKind == JsonValueKind.String
            ? textEl.GetString()
            : null;
        string? label = nodeEl.TryGetProperty("label", out JsonElement labelEl) && labelEl.ValueKind == JsonValueKind.String
            ? labelEl.GetString()
            : null;
        string? value = nodeEl.TryGetProperty("value", out JsonElement valueEl) && valueEl.ValueKind == JsonValueKind.String
            ? valueEl.GetString()
            : null;

        var children = new List<E2eViewTreeNode>();
        if (nodeEl.TryGetProperty("children", out JsonElement childrenEl) && childrenEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement childEl in childrenEl.EnumerateArray())
            {
                children.Add(ParseViewTreeNode(childEl));
            }
        }

        return new E2eViewTreeNode(id, type, text, label, value, children);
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
                    string key = ((YamlScalarNode)kvp.Key).Value ?? string.Empty;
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
            writer.WriteStringValue(scalar.Value ?? string.Empty);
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
