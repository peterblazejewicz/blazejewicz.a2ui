using System.Text.Json;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.E2e;

/// <summary>
/// Parsed representation of an upstream A2UI end-to-end conformance scenario loaded from
/// <c>conformance/e2e/**/*.yaml</c>.
/// </summary>
public sealed record E2eScenario(
    string Name,
    string Description,
    string ProtocolVersion,
    string SourceFile,
    IReadOnlyList<E2eTurn> Turns
);

/// <summary>
/// Single conversational turn inside an <see cref="E2eScenario"/>.
/// </summary>
public sealed record E2eTurn(
    string? UserText,
    IReadOnlyList<string> A2UiMessages,
    IReadOnlyDictionary<string, E2eViewTreeNode?> ExpectViewTree,
    IReadOnlyList<JsonElement>? ExpectErrors,
    IReadOnlyList<E2eUiOp> UiOps,
    IReadOnlyDictionary<string, JsonElement>? ExpectDataModel,
    IReadOnlyList<JsonElement>? ExpectOutbound
);

/// <summary>
/// Expected component subtree node in a turn's <c>expectViewTree</c> assertion.
/// </summary>
public sealed record E2eViewTreeNode(
    string Id,
    string Type,
    string? Text,
    string? Label,
    string? Value,
    IReadOnlyList<E2eViewTreeNode> Children
);

/// <summary>
/// Simulated user interaction operation inside a turn's <c>uiOps</c> list.
/// </summary>
public sealed record E2eUiOp(
    string Op,
    string SurfaceId,
    string TargetNode,
    string? InputValue,
    int? TemplateIndex
);
