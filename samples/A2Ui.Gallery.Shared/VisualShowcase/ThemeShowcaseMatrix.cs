using System.Text.Json.Nodes;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Gallery.Shared.KitchenSink;

namespace Blazejewicz.A2Ui.Gallery.Shared.VisualShowcase;

/// <summary>Describes a deterministic A2UI payload scenario rendered by the visual showcase matrix.</summary>
/// <param name="ScenarioId">Stable kebab-case scenario identifier used in PNG file names.</param>
/// <param name="Messages">Ordered v1.0 A2UI JSON messages to load into a surface.</param>
public sealed record ThemeShowcaseScenario(
    string ScenarioId,
    IReadOnlyList<string> Messages
);

/// <summary>
/// Shared deterministic Theme Showcase Matrix payloads and canonical screenshot naming
/// used by Avalonia Skia visual tests and Blazor Playwright visual captures.
/// </summary>
public static class ThemeShowcaseMatrix
{
    /// <summary>Canonical capture viewport width in CSS pixels / Avalonia DIPs.</summary>
    public const int ViewportWidth = 1024;

    /// <summary>Canonical capture viewport height in CSS pixels / Avalonia DIPs.</summary>
    public const int ViewportHeight = 900;

    /// <summary>Scenario ID covering all 18 Basic Catalog v1 components.</summary>
    public const string KitchenSinkId = "kitchen-sink";

    /// <summary>Scenario ID covering 3-level nested card surface alternation.</summary>
    public const string NestedCardsId = "nested-cards";

    /// <summary>Scenario ID covering default, primary, borderless, and danger buttons.</summary>
    public const string ButtonVariantsId = "button-variants";

    /// <summary>Scenario ID covering error, warning, and info validation callouts.</summary>
    public const string ValidationCalloutsId = "validation-callouts";

    /// <summary>Builds the ordered list of all four showcase scenarios.</summary>
    public static IReadOnlyList<ThemeShowcaseScenario> CreateScenarios() =>
    [
        new(KitchenSinkId, GalleryKitchenSink.CreateBasicCatalogMessages()),
        new(NestedCardsId, CreateNestedCardsMessages()),
        new(ButtonVariantsId, CreateButtonVariantsMessages()),
        new(ValidationCalloutsId, CreateValidationCalloutsMessages()),
    ];

    /// <summary>Builds the canonical scenario ID without file extension.</summary>
    /// <param name="renderer">Renderer name (<c>avalonia</c> or <c>blazor</c>).</param>
    /// <param name="host">Host theme identifier (<c>fluent</c>, <c>fluent2</c>, or <c>web</c>).</param>
    /// <param name="preset">Token preset (<c>fluent2</c> or <c>composer</c>).</param>
    /// <param name="mode">Color mode (<c>light</c> or <c>dark</c>).</param>
    /// <param name="scenario">Showcase scenario ID.</param>
    public static string BuildScenarioKey(string renderer, string host, string preset, string mode, string scenario) =>
        $"{renderer}-{host}-{preset}-{mode}-{scenario}".ToLowerInvariant();

    /// <summary>Builds the canonical PNG file name for a matrix cell.</summary>
    public static string BuildFileName(string renderer, string host, string preset, string mode, string scenario) =>
        $"{BuildScenarioKey(renderer, host, preset, mode, scenario)}.png";

    private static IReadOnlyList<string> CreateNestedCardsMessages()
    {
        const string SurfaceId = "showcase-nested-cards";
        return
        [
            CreateSurfaceMessage(SurfaceId),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "outer_col" },
                    new JsonObject { ["id"] = "outer_col", ["component"] = "Column", ["children"] = new JsonArray("outer_title", "middle_card") },
                    new JsonObject { ["id"] = "outer_title", ["component"] = "Text", ["text"] = "Outer Card (Level 1)", ["variant"] = "body" },
                    new JsonObject { ["id"] = "middle_card", ["component"] = "Card", ["child"] = "middle_col" },
                    new JsonObject { ["id"] = "middle_col", ["component"] = "Column", ["children"] = new JsonArray("middle_title", "inner_card") },
                    new JsonObject { ["id"] = "middle_title", ["component"] = "Text", ["text"] = "Middle Card (Level 2)", ["variant"] = "body" },
                    new JsonObject { ["id"] = "inner_card", ["component"] = "Card", ["child"] = "inner_text" },
                    new JsonObject { ["id"] = "inner_text", ["component"] = "Text", ["text"] = "Inner Card (Level 3)", ["variant"] = "body" }
                )
            ),
        ];
    }

    private static IReadOnlyList<string> CreateButtonVariantsMessages()
    {
        const string SurfaceId = "showcase-button-variants";
        return
        [
            CreateSurfaceMessage(SurfaceId),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "btn_col" },
                    new JsonObject { ["id"] = "btn_col", ["component"] = "Column", ["children"] = new JsonArray("btn_heading", "btn_row") },
                    new JsonObject { ["id"] = "btn_heading", ["component"] = "Text", ["text"] = "Button Variants", ["variant"] = "body" },
                    new JsonObject { ["id"] = "btn_row", ["component"] = "Row", ["children"] = new JsonArray("btn_default", "btn_primary", "btn_borderless", "btn_danger") },
                    ButtonNode("btn_default", "lbl_default", null, "default_action"),
                    new JsonObject { ["id"] = "lbl_default", ["component"] = "Text", ["text"] = "Default" },
                    ButtonNode("btn_primary", "lbl_primary", "primary", "primary_action"),
                    new JsonObject { ["id"] = "lbl_primary", ["component"] = "Text", ["text"] = "Primary" },
                    ButtonNode("btn_borderless", "lbl_borderless", "borderless", "borderless_action"),
                    new JsonObject { ["id"] = "lbl_borderless", ["component"] = "Text", ["text"] = "Borderless" },
                    ButtonNode("btn_danger", "lbl_danger", "danger", "danger_action"),
                    new JsonObject { ["id"] = "lbl_danger", ["component"] = "Text", ["text"] = "Danger" }
                )
            ),
        ];
    }

    private static IReadOnlyList<string> CreateValidationCalloutsMessages()
    {
        const string SurfaceId = "showcase-validation-callouts";
        return
        [
            CreateSurfaceMessage(SurfaceId),
            new JsonObject
            {
                ["version"] = A2UiProtocol.Version10,
                ["updateDataModel"] = new JsonObject
                {
                    ["surfaceId"] = SurfaceId,
                    ["path"] = "/",
                    ["value"] = new JsonObject
                    {
                        ["errorValue"] = "bad",
                        ["warningValue"] = "short",
                        ["infoValue"] = "ready",
                        ["checks"] = new JsonObject
                        {
                            ["error"] = new JsonObject
                            {
                                ["valid"] = false,
                                ["severity"] = "error",
                                ["message"] = "Value must not be empty or invalid.",
                            },
                            ["warning"] = new JsonObject
                            {
                                ["valid"] = false,
                                ["severity"] = "warning",
                                ["message"] = "Consider adding more detail.",
                            },
                            ["info"] = new JsonObject
                            {
                                ["valid"] = false,
                                ["severity"] = "info",
                                ["message"] = "Optional hint shown as an info callout.",
                            },
                        },
                    },
                },
            }.ToJsonString(),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "val_col" },
                    new JsonObject { ["id"] = "val_col", ["component"] = "Column", ["children"] = new JsonArray("val_heading", "tf_error", "tf_warning", "tf_info") },
                    new JsonObject { ["id"] = "val_heading", ["component"] = "Text", ["text"] = "Validation Callouts", ["variant"] = "body" },
                    CheckedTextFieldNode("tf_error", "Error Field", "/errorValue", "/checks/error", "Value must not be empty or invalid."),
                    CheckedTextFieldNode("tf_warning", "Warning Field", "/warningValue", "/checks/warning", "Consider adding more detail."),
                    CheckedTextFieldNode("tf_info", "Info Field", "/infoValue", "/checks/info", "Optional hint shown as an info callout.")
                )
            ),
        ];
    }

    private static string CreateSurfaceMessage(string surfaceId) =>
        new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = surfaceId,
                ["catalogId"] = A2UiProtocol.BasicCatalogIdV10,
            },
        }.ToJsonString();

    private static string UpdateComponentsMessage(string surfaceId, JsonArray components) =>
        new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = surfaceId,
                ["components"] = components,
            },
        }.ToJsonString();

    private static JsonObject ButtonNode(string id, string childId, string? variant, string actionName)
    {
        var obj = new JsonObject
        {
            ["id"] = id,
            ["component"] = "Button",
            ["child"] = childId,
            ["action"] = new JsonObject
            {
                ["event"] = new JsonObject { ["name"] = actionName },
            },
        };
        if (variant is not null)
        {
            obj["variant"] = variant;
        }

        return obj;
    }

    private static JsonObject CheckedTextFieldNode(
        string id,
        string label,
        string path,
        string conditionPath,
        string message
    ) =>
        new()
        {
            ["id"] = id,
            ["component"] = "TextField",
            ["label"] = label,
            ["value"] = new JsonObject { ["@path"] = path },
            ["@checks"] = new JsonArray(
                new JsonObject
                {
                    ["condition"] = new JsonObject { ["@path"] = conditionPath },
                    ["message"] = message,
                }
            ),
        };
}
