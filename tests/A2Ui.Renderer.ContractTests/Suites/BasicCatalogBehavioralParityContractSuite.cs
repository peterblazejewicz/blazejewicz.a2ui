using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Xunit;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Declarative cross-renderer behavioral parity suite backed by the shared
/// <c>Behaviors/basic-catalog-behaviors.json</c> corpus (executed blindly against both
/// Blazor and Avalonia without Node or a live browser).
/// </summary>
public static class BasicCatalogBehavioralParityContractSuite
{
    private const string CorpusRelativePath = "Behaviors/basic-catalog-behaviors.json";

    /// <summary>Loads all scenarios from the shared declarative behavior corpus.</summary>
    public static IReadOnlyList<RendererContractCase> All { get; } = LoadAll();

    private static List<RendererContractCase> LoadAll()
    {
        string path = Path.Combine(
            AppContext.BaseDirectory,
            CorpusRelativePath.Replace('/', Path.DirectorySeparatorChar)
        );
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Shared behavioral parity corpus not found at '{path}'.",
                path
            );
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var cases = new List<RendererContractCase>();
        foreach (JsonElement scenario in doc.RootElement.GetProperty("scenarios").EnumerateArray())
        {
            string id = scenario.GetProperty("scenarioId").GetString()
                ?? throw new InvalidOperationException("Behavior scenario is missing scenarioId.");
            string rawScenario = scenario.GetRawText();
            cases.Add(new RendererContractCase(
                $"Behavior_{id}",
                (driver, ct) => RunScenarioAsync(driver, rawScenario, ct)
            ));
        }

        return cases;
    }

    private static async Task RunScenarioAsync(
        IA2UiRendererTestDriver driver,
        string scenarioJson,
        CancellationToken ct
    )
    {
        JsonObject root = JsonNode.Parse(scenarioJson)?.AsObject()
            ?? throw new InvalidOperationException("Failed to parse behavior scenario JSON.");

        string scenarioId = root["scenarioId"]?.GetValue<string>() ?? "unknown";
        var messages = root["messages"]!.AsArray()
            .Select(static m => m!.ToJsonString())
            .ToList();

        IRenderedSurfaceHandle handle = await driver.MountAsync(messages, cancellationToken: ct)
            .ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);

        if (root["steps"] is JsonArray steps)
        {
            foreach (JsonNode? stepNode in steps)
            {
                if (stepNode is JsonObject step)
                {
                    await ExecuteStepAsync(handle, scenarioId, step, ct).ConfigureAwait(false);
                }
            }
        }

        await handle.RefreshAsync(ct).ConfigureAwait(false);

        if (root["expectations"] is JsonArray expectations)
        {
            foreach (JsonNode? expNode in expectations)
            {
                if (expNode is JsonObject exp)
                {
                    await AssertExpectationAsync(handle, scenarioId, exp, ct).ConfigureAwait(false);
                }
            }
        }
    }

    private static Task ExecuteStepAsync(
        IRenderedSurfaceHandle handle,
        string scenarioId,
        JsonObject step,
        CancellationToken ct
    )
    {
        string action = step["action"]?.GetValue<string>()
            ?? throw new InvalidOperationException($"Scenario '{scenarioId}' has a step without 'action'.");
        string componentId = step["componentId"]?.GetValue<string>()
            ?? throw new InvalidOperationException($"Scenario '{scenarioId}' step '{action}' is missing 'componentId'.");
        int? templateIndex = step["templateIndex"]?.GetValue<int>();

        return action switch
        {
            "setText" => handle.SetTextAsync(componentId, step["value"]!.GetValue<string>(), templateIndex, ct),
            "click" => handle.ClickAsync(componentId, templateIndex, ct),
            "setChecked" => handle.SetCheckedAsync(componentId, step["checked"]!.GetValue<bool>(), templateIndex, ct),
            "filterChoices" => handle.FilterChoicesAsync(componentId, step["query"]!.GetValue<string>(), templateIndex, ct),
            "selectChoices" => handle.SelectChoicesAsync(
                componentId,
                [.. step["values"]!.AsArray().Select(static v => v!.GetValue<string>())],
                templateIndex,
                ct
            ),
            "setSlider" => handle.SetSliderAsync(componentId, step["numberValue"]!.GetValue<double>(), templateIndex, ct),
            "setDateTime" => handle.SetDateTimeAsync(componentId, step["value"]!.GetValue<string>(), templateIndex, ct),
            "selectTab" => handle.SelectTabAsync(componentId, step["tabIndex"]!.GetValue<int>(), templateIndex, ct),
            "closeModal" => handle.CloseModalAsync(componentId, ct),
            _ => throw new InvalidOperationException($"Scenario '{scenarioId}' uses unsupported step action '{action}'."),
        };
    }

    private static async Task AssertExpectationAsync(
        IRenderedSurfaceHandle handle,
        string scenarioId,
        JsonObject expectation,
        CancellationToken ct
    )
    {
        string kind = expectation["kind"]?.GetValue<string>()
            ?? throw new InvalidOperationException($"Scenario '{scenarioId}' has an expectation without 'kind'.");

        switch (kind)
        {
            case "textVisible":
            {
                string expected = expectation["text"]!.GetValue<string>();
                IReadOnlyList<string> texts = await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false);
                Assert.True(
                    texts.Any(t => t.Contains(expected, StringComparison.Ordinal)),
                    $"[{scenarioId}] Expected visible text containing '{expected}', got: [{string.Join(" | ", texts)}]."
                );
                break;
            }
            case "labelVisible":
            {
                string expected = expectation["text"]!.GetValue<string>();
                IReadOnlyList<string> texts = await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false);
                Assert.True(
                    texts.Any(t => t.Contains(expected, StringComparison.Ordinal)),
                    $"[{scenarioId}] Expected visible label '{expected}', got: [{string.Join(" | ", texts)}]."
                );
                break;
            }
            case "textAbsent":
            {
                string forbidden = expectation["text"]!.GetValue<string>();
                IReadOnlyList<string> texts = await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false);
                Assert.False(
                    texts.Any(t => t.Contains(forbidden, StringComparison.Ordinal)),
                    $"[{scenarioId}] Did not expect visible text containing '{forbidden}'."
                );
                break;
            }
            case "actionEmitted":
            {
                string expectedName = expectation["name"]!.GetValue<string>();
                Assert.Contains(handle.Actions, a => string.Equals(a.ActionName, expectedName, StringComparison.Ordinal));
                break;
            }
            case "modalOpen":
            {
                string componentId = expectation["componentId"]!.GetValue<string>();
                bool expected = expectation["expected"]!.GetValue<bool>();
                bool actual = await handle.IsModalOpenAsync(componentId, ct).ConfigureAwait(false);
                Assert.Equal(expected, actual);
                break;
            }
            case "nodeCount":
            {
                string componentId = expectation["componentId"]!.GetValue<string>();
                int expected = expectation["expected"]!.GetValue<int>();
                IReadOnlyList<RenderedNodeSnapshot> nodes = await handle.InspectTreeAsync(ct).ConfigureAwait(false);
                int actual = nodes.Count(n => string.Equals(n.ComponentId, componentId, StringComparison.Ordinal));
                Assert.Equal(expected, actual);
                break;
            }
            case "valueEquals":
            {
                string path = expectation["path"]!.GetValue<string>();
                Surface surface = handle.Surface
                    ?? throw new InvalidOperationException($"[{scenarioId}] Expected an active surface.");
                bool found = surface.DataModel.TryGetValue(path, out JsonElement actualElement);
                JsonNode? actualNode = found ? JsonNode.Parse(actualElement.GetRawText()) : null;
                JsonNode? expectedNode = expectation["expected"];
                Assert.Equal(
                    NormalizeJsonValue(expectedNode),
                    NormalizeJsonValue(actualNode)
                );
                break;
            }
            case "validationVisible":
            {
                string componentId = expectation["componentId"]!.GetValue<string>();
                string expectedText = expectation["text"]!.GetValue<string>();
                int? templateIndex = expectation["templateIndex"]?.GetValue<int>();
                RenderedNodeSnapshot? node = await handle.FindNodeAsync(componentId, templateIndex, ct)
                    .ConfigureAwait(false);
                Assert.NotNull(node);
                Assert.Equal(expectedText, node.Accessibility.DescribedByText);
                IReadOnlyList<string> visibleTexts = await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false);
                Assert.True(
                    visibleTexts.Any(t => t.Contains(expectedText, StringComparison.Ordinal)),
                    $"[{scenarioId}] Expected validation message '{expectedText}' to be visibly rendered, got: [{string.Join(" | ", visibleTexts)}]."
                );
                break;
            }
            case "errorBorder":
            {
                string componentId = expectation["componentId"]!.GetValue<string>();
                bool expected = expectation["expected"]!.GetValue<bool>();
                int? templateIndex = expectation["templateIndex"]?.GetValue<int>();
                RenderedNodeSnapshot? node = await handle.FindNodeAsync(componentId, templateIndex, ct)
                    .ConfigureAwait(false);
                Assert.NotNull(node);
                Assert.Equal(expected, node.Accessibility.IsInvalid);
                break;
            }
            default:
                throw new InvalidOperationException($"Scenario '{scenarioId}' uses unsupported expectation kind '{kind}'.");
        }
    }

    private static string NormalizeJsonValue(JsonNode? node)
    {
        if (node is null)
        {
            return "null";
        }

        if (node is JsonValue value && value.TryGetValue(out double number))
        {
            return number.ToString("G", CultureInfo.InvariantCulture);
        }

        return node.ToJsonString();
    }
}
