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

    /// <summary>Scenario ID covering default, primary, and borderless buttons.</summary>
    public const string ButtonVariantsId = "button-variants";

    /// <summary>Scenario ID covering error, warning, and info validation callouts.</summary>
    public const string ValidationCalloutsId = "validation-callouts";

    /// <summary>Scenario ID covering form inputs, dual date/time, choice modes, and slider.</summary>
    public const string FormsId = "forms";

    /// <summary>Scenario ID covering Basic Catalog icons inheriting foreground fill in dark mode.</summary>
    public const string IconsDarkId = "icons-dark";

    /// <summary>Scenario ID covering all 6 Image variants plus Video and AudioPlayer cards.</summary>
    public const string MediaVariantsId = "media-variants";

    /// <summary>Scenario ID covering headings, paragraphs, bullet lists, inline code, and stripped links.</summary>
    public const string MarkdownId = "markdown";

    /// <summary>Scenario ID covering Tabs, weighted Row/Column spacing, and Divider axes.</summary>
    public const string TabsLayoutDividersId = "tabs-layout-dividers";

    /// <summary>Scenario ID covering disabled controls including button with failing check.</summary>
    public const string DisabledControlsId = "disabled-controls";

    /// <summary>Builds the ordered list of all ten showcase scenarios.</summary>
    public static IReadOnlyList<ThemeShowcaseScenario> CreateScenarios() =>
    [
        new(KitchenSinkId, GalleryKitchenSink.CreateBasicCatalogMessages()),
        new(NestedCardsId, CreateNestedCardsMessages()),
        new(ButtonVariantsId, CreateButtonVariantsMessages()),
        new(ValidationCalloutsId, CreateValidationCalloutsMessages()),
        new(FormsId, CreateFormsMessages()),
        new(IconsDarkId, CreateIconsDarkMessages()),
        new(MediaVariantsId, CreateMediaVariantsMessages()),
        new(MarkdownId, CreateMarkdownMessages()),
        new(TabsLayoutDividersId, CreateTabsLayoutDividersMessages()),
        new(DisabledControlsId, CreateDisabledControlsMessages()),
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
                    new JsonObject { ["id"] = "btn_row", ["component"] = "Row", ["children"] = new JsonArray("btn_default", "btn_primary", "btn_borderless") },
                    ButtonNode("btn_default", "lbl_default", null, "default_action"),
                    new JsonObject { ["id"] = "lbl_default", ["component"] = "Text", ["text"] = "Default" },
                    ButtonNode("btn_primary", "lbl_primary", "primary", "primary_action"),
                    new JsonObject { ["id"] = "lbl_primary", ["component"] = "Text", ["text"] = "Primary" },
                    ButtonNode("btn_borderless", "lbl_borderless", "borderless", "borderless_action"),
                    new JsonObject { ["id"] = "lbl_borderless", ["component"] = "Text", ["text"] = "Borderless" }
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
            UpdateDataModelMessage(
                SurfaceId,
                new JsonObject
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
                }
            ),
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

    private static IReadOnlyList<string> CreateFormsMessages()
    {
        const string SurfaceId = "showcase-forms";
        return
        [
            CreateSurfaceMessage(SurfaceId),
            UpdateDataModelMessage(
                SurfaceId,
                new JsonObject
                {
                    ["name"] = "",
                    ["notes"] = "Multi-line notes",
                    ["dateOnly"] = "2026-12-28",
                    ["timeOnly"] = "14:30:00",
                    ["dateTime"] = "2026-12-28T14:30:00",
                    ["radio"] = new JsonArray("opt_a"),
                    ["checks"] = new JsonArray("opt_a"),
                    ["chips"] = new JsonArray("tag_1"),
                    ["filtered"] = new JsonArray("item_1"),
                    ["volume"] = 65,
                }
            ),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "forms_row" },
                    new JsonObject { ["id"] = "forms_row", ["component"] = "Row", ["children"] = new JsonArray("forms_left", "forms_right") },
                    new JsonObject { ["id"] = "forms_left", ["component"] = "Column", ["weight"] = 1, ["children"] = new JsonArray("tf_short", "tf_long", "dt_date", "dt_time", "dt_both", "sl_vol") },
                    new JsonObject { ["id"] = "forms_right", ["component"] = "Column", ["weight"] = 1, ["children"] = new JsonArray("cp_radio", "cp_check", "cp_chips", "cp_filter") },
                    new JsonObject { ["id"] = "tf_short", ["component"] = "TextField", ["label"] = "Display name", ["placeholder"] = "Enter your name", ["variant"] = "shortText", ["value"] = new JsonObject { ["@path"] = "/name" } },
                    new JsonObject { ["id"] = "tf_long", ["component"] = "TextField", ["label"] = "Notes", ["placeholder"] = "Additional context", ["variant"] = "longText", ["value"] = new JsonObject { ["@path"] = "/notes" } },
                    new JsonObject { ["id"] = "dt_date", ["component"] = "DateTimeInput", ["label"] = "Start date", ["enableDate"] = true, ["enableTime"] = false, ["value"] = new JsonObject { ["@path"] = "/dateOnly" } },
                    new JsonObject { ["id"] = "dt_time", ["component"] = "DateTimeInput", ["label"] = "Start time", ["enableDate"] = false, ["enableTime"] = true, ["value"] = new JsonObject { ["@path"] = "/timeOnly" } },
                    new JsonObject { ["id"] = "dt_both", ["component"] = "DateTimeInput", ["label"] = "Appointment", ["enableDate"] = true, ["enableTime"] = true, ["value"] = new JsonObject { ["@path"] = "/dateTime" } },
                    new JsonObject { ["id"] = "sl_vol", ["component"] = "Slider", ["label"] = "Volume", ["min"] = 0, ["max"] = 100, ["value"] = new JsonObject { ["@path"] = "/volume" } },
                    new JsonObject
                    {
                        ["id"] = "cp_radio",
                        ["component"] = "ChoicePicker",
                        ["label"] = "Single choice",
                        ["variant"] = "mutuallyExclusive",
                        ["displayStyle"] = "checkbox",
                        ["options"] = new JsonArray(
                            new JsonObject { ["label"] = "Option A", ["value"] = "opt_a" },
                            new JsonObject { ["label"] = "Option B", ["value"] = "opt_b" }
                        ),
                        ["value"] = new JsonObject { ["@path"] = "/radio" },
                    },
                    new JsonObject
                    {
                        ["id"] = "cp_check",
                        ["component"] = "ChoicePicker",
                        ["label"] = "Multiple choice",
                        ["variant"] = "multipleSelection",
                        ["displayStyle"] = "checkbox",
                        ["options"] = new JsonArray(
                            new JsonObject { ["label"] = "Option A", ["value"] = "opt_a" },
                            new JsonObject { ["label"] = "Option B", ["value"] = "opt_b" }
                        ),
                        ["value"] = new JsonObject { ["@path"] = "/checks" },
                    },
                    new JsonObject
                    {
                        ["id"] = "cp_chips",
                        ["component"] = "ChoicePicker",
                        ["label"] = "Tags",
                        ["variant"] = "multipleSelection",
                        ["displayStyle"] = "chips",
                        ["options"] = new JsonArray(
                            new JsonObject { ["label"] = "Design", ["value"] = "tag_1" },
                            new JsonObject { ["label"] = "Tokens", ["value"] = "tag_2" },
                            new JsonObject { ["label"] = "Parity", ["value"] = "tag_3" }
                        ),
                        ["value"] = new JsonObject { ["@path"] = "/chips" },
                    },
                    new JsonObject
                    {
                        ["id"] = "cp_filter",
                        ["component"] = "ChoicePicker",
                        ["label"] = "Filterable choice",
                        ["variant"] = "mutuallyExclusive",
                        ["displayStyle"] = "checkbox",
                        ["filterable"] = true,
                        ["options"] = new JsonArray(
                            new JsonObject { ["label"] = "Alpha", ["value"] = "item_1" },
                            new JsonObject { ["label"] = "Beta", ["value"] = "item_2" },
                            new JsonObject { ["label"] = "Gamma", ["value"] = "item_3" }
                        ),
                        ["value"] = new JsonObject { ["@path"] = "/filtered" },
                    }
                )
            ),
        ];
    }

    private static IReadOnlyList<string> CreateIconsDarkMessages()
    {
        const string SurfaceId = "showcase-icons-dark";
        string[] iconNames =
        [
            "accountCircle", "add", "arrowBack", "calendarToday", "check", "close",
            "delete", "edit", "home", "info", "search", "send", "settings", "star",
        ];

        var children = new JsonArray("icons_heading");
        var components = new JsonArray(
            new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "icons_col" },
            new JsonObject { ["id"] = "icons_col", ["component"] = "Column", ["children"] = children },
            new JsonObject { ["id"] = "icons_heading", ["component"] = "Text", ["text"] = "Icon Foreground Inheritance", ["variant"] = "body" }
        );

        var rowChildren = new JsonArray();
        for (int i = 0; i < iconNames.Length; i++)
        {
            string id = $"ic_{iconNames[i]}";
            rowChildren.Add(id);
            components.Add(new JsonObject { ["id"] = id, ["component"] = "Icon", ["name"] = iconNames[i] });
            if (rowChildren.Count == 7 || i == iconNames.Length - 1)
            {
                string rowId = $"ic_row_{i}";
                children.Add(rowId);
                components.Add(new JsonObject { ["id"] = rowId, ["component"] = "Row", ["children"] = rowChildren });
                rowChildren = new JsonArray();
            }
        }

        children.Add("ic_btn_row");
        components.Add(new JsonObject { ["id"] = "ic_btn_row", ["component"] = "Row", ["children"] = new JsonArray("ic_btn_primary", "ic_btn_borderless") });
        components.Add(ButtonNode("ic_btn_primary", "ic_btn_primary_content", "primary", "send_primary"));
        components.Add(new JsonObject { ["id"] = "ic_btn_primary_content", ["component"] = "Row", ["children"] = new JsonArray("ic_btn_primary_icon", "ic_btn_primary_txt") });
        components.Add(new JsonObject { ["id"] = "ic_btn_primary_icon", ["component"] = "Icon", ["name"] = "send" });
        components.Add(new JsonObject { ["id"] = "ic_btn_primary_txt", ["component"] = "Text", ["text"] = "Send" });
        components.Add(ButtonNode("ic_btn_borderless", "ic_btn_borderless_content", "borderless", "star_borderless"));
        components.Add(new JsonObject { ["id"] = "ic_btn_borderless_content", ["component"] = "Row", ["children"] = new JsonArray("ic_btn_borderless_icon", "ic_btn_borderless_txt") });
        components.Add(new JsonObject { ["id"] = "ic_btn_borderless_icon", ["component"] = "Icon", ["name"] = "star" });
        components.Add(new JsonObject { ["id"] = "ic_btn_borderless_txt", ["component"] = "Text", ["text"] = "Favorite" });

        return [CreateSurfaceMessage(SurfaceId), UpdateComponentsMessage(SurfaceId, components)];
    }

    private static IReadOnlyList<string> CreateMediaVariantsMessages()
    {
        const string SurfaceId = "showcase-media-variants";
        return
        [
            CreateSurfaceMessage(SurfaceId),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "media_col" },
                    new JsonObject { ["id"] = "media_col", ["component"] = "Column", ["children"] = new JsonArray("img_header", "media_strip", "media_pair") },
                    new JsonObject { ["id"] = "img_header", ["component"] = "Image", ["url"] = GalleryKitchenSink.InlinePngDataUrl, ["variant"] = "header", ["description"] = "Header banner" },
                    new JsonObject { ["id"] = "media_strip", ["component"] = "Row", ["children"] = new JsonArray("img_icon", "img_avatar", "img_small", "img_medium", "img_large") },
                    new JsonObject { ["id"] = "img_icon", ["component"] = "Image", ["url"] = GalleryKitchenSink.InlinePngDataUrl, ["variant"] = "icon", ["description"] = "Icon" },
                    new JsonObject { ["id"] = "img_avatar", ["component"] = "Image", ["url"] = GalleryKitchenSink.InlinePngDataUrl, ["variant"] = "avatar", ["description"] = "Avatar" },
                    new JsonObject { ["id"] = "img_small", ["component"] = "Image", ["url"] = GalleryKitchenSink.InlinePngDataUrl, ["variant"] = "smallFeature", ["description"] = "Small feature" },
                    new JsonObject { ["id"] = "img_medium", ["component"] = "Image", ["url"] = GalleryKitchenSink.InlinePngDataUrl, ["variant"] = "mediumFeature", ["description"] = "Medium feature" },
                    new JsonObject { ["id"] = "img_large", ["component"] = "Image", ["url"] = GalleryKitchenSink.InlinePngDataUrl, ["variant"] = "largeFeature", ["description"] = "Large feature" },
                    new JsonObject { ["id"] = "media_pair", ["component"] = "Row", ["children"] = new JsonArray("video_card", "audio_card") },
                    new JsonObject { ["id"] = "video_card", ["component"] = "Video", ["url"] = GalleryKitchenSink.SampleVideoUrl, ["posterUrl"] = GalleryKitchenSink.InlinePngDataUrl, ["weight"] = 1 },
                    new JsonObject { ["id"] = "audio_card", ["component"] = "AudioPlayer", ["url"] = GalleryKitchenSink.InlineWavDataUrl, ["description"] = "Sample audio track", ["weight"] = 1 }
                )
            ),
        ];
    }

    private static IReadOnlyList<string> CreateMarkdownMessages()
    {
        const string SurfaceId = "showcase-markdown";
        const string MarkdownSample = """
            # Heading One
            ## Heading Two
            ### Heading Three
            #### Heading Four
            ##### Heading Five

            A paragraph with **bold**, *italic*, and `inlineCode()` formatting plus a [stripped link](https://example.com).

            - First bullet item
            - Second bullet item
            - Third bullet item with `token`
            """;

        return
        [
            CreateSurfaceMessage(SurfaceId),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "md_text" },
                    new JsonObject { ["id"] = "md_text", ["component"] = "Text", ["text"] = MarkdownSample, ["variant"] = "body" }
                )
            ),
        ];
    }

    private static IReadOnlyList<string> CreateTabsLayoutDividersMessages()
    {
        const string SurfaceId = "showcase-tabs-layout-dividers";
        return
        [
            CreateSurfaceMessage(SurfaceId),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "tld_col" },
                    new JsonObject { ["id"] = "tld_col", ["component"] = "Column", ["children"] = new JsonArray("tld_tabs", "tld_hdiv", "tld_weighted_row") },
                    new JsonObject
                    {
                        ["id"] = "tld_tabs",
                        ["component"] = "Tabs",
                        ["tabs"] = new JsonArray(
                            new JsonObject { ["title"] = "Overview", ["child"] = "tld_tab_1" },
                            new JsonObject { ["title"] = "Details", ["child"] = "tld_tab_2" }
                        ),
                    },
                    new JsonObject { ["id"] = "tld_tab_1", ["component"] = "Text", ["text"] = "Tab overview content with top panel padding.", ["variant"] = "body" },
                    new JsonObject { ["id"] = "tld_tab_2", ["component"] = "Text", ["text"] = "Secondary tab details content.", ["variant"] = "body" },
                    new JsonObject { ["id"] = "tld_hdiv", ["component"] = "Divider", ["axis"] = "horizontal" },
                    new JsonObject { ["id"] = "tld_weighted_row", ["component"] = "Row", ["children"] = new JsonArray("tld_left", "tld_vdiv", "tld_right") },
                    new JsonObject { ["id"] = "tld_left", ["component"] = "Card", ["weight"] = 1, ["child"] = "tld_left_txt" },
                    new JsonObject { ["id"] = "tld_left_txt", ["component"] = "Text", ["text"] = "Weighted column A" },
                    new JsonObject { ["id"] = "tld_vdiv", ["component"] = "Divider", ["axis"] = "vertical" },
                    new JsonObject { ["id"] = "tld_right", ["component"] = "Card", ["weight"] = 2, ["child"] = "tld_right_txt" },
                    new JsonObject { ["id"] = "tld_right_txt", ["component"] = "Text", ["text"] = "Weighted column B" }
                )
            ),
        ];
    }

    private static IReadOnlyList<string> CreateDisabledControlsMessages()
    {
        const string SurfaceId = "showcase-disabled-controls";
        return
        [
            CreateSurfaceMessage(SurfaceId),
            UpdateDataModelMessage(
                SurfaceId,
                new JsonObject
                {
                    ["text"] = "Disabled value",
                    ["checked"] = false,
                    ["slider"] = 40,
                    ["choice"] = new JsonArray("a"),
                    ["failing"] = new JsonObject
                    {
                        ["valid"] = false,
                        ["severity"] = "error",
                        ["message"] = "Resolve required fields before continuing.",
                    },
                }
            ),
            UpdateComponentsMessage(
                SurfaceId,
                new JsonArray(
                    new JsonObject { ["id"] = "root", ["component"] = "Card", ["child"] = "dis_col" },
                    new JsonObject { ["id"] = "dis_col", ["component"] = "Column", ["children"] = new JsonArray("dis_btn_row", "dis_tf", "dis_cb", "dis_sl", "dis_cp") },
                    new JsonObject { ["id"] = "dis_btn_row", ["component"] = "Row", ["children"] = new JsonArray("dis_btn_default", "dis_btn_primary") },
                    new JsonObject
                    {
                        ["id"] = "dis_btn_default",
                        ["component"] = "Button",
                        ["child"] = "dis_btn_default_lbl",
                        ["action"] = new JsonObject { ["event"] = new JsonObject { ["name"] = "disabled_default" } },
                        ["@checks"] = new JsonArray(
                            new JsonObject
                            {
                                ["condition"] = new JsonObject { ["@path"] = "/failing" },
                                ["message"] = "Resolve required fields before continuing.",
                            }
                        ),
                    },
                    new JsonObject { ["id"] = "dis_btn_default_lbl", ["component"] = "Text", ["text"] = "Submit (Blocked)" },
                    new JsonObject
                    {
                        ["id"] = "dis_btn_primary",
                        ["component"] = "Button",
                        ["variant"] = "primary",
                        ["child"] = "dis_btn_primary_lbl",
                        ["action"] = new JsonObject { ["event"] = new JsonObject { ["name"] = "disabled_primary" } },
                    },
                    new JsonObject { ["id"] = "dis_btn_primary_lbl", ["component"] = "Text", ["text"] = "Enabled Primary" },
                    new JsonObject { ["id"] = "dis_tf", ["component"] = "TextField", ["label"] = "Field", ["value"] = new JsonObject { ["@path"] = "/text" } },
                    new JsonObject { ["id"] = "dis_cb", ["component"] = "CheckBox", ["label"] = "Unchecked option", ["value"] = new JsonObject { ["@path"] = "/checked" } },
                    new JsonObject { ["id"] = "dis_sl", ["component"] = "Slider", ["label"] = "Level", ["min"] = 0, ["max"] = 100, ["value"] = new JsonObject { ["@path"] = "/slider" } },
                    new JsonObject
                    {
                        ["id"] = "dis_cp",
                        ["component"] = "ChoicePicker",
                        ["label"] = "Choice",
                        ["variant"] = "mutuallyExclusive",
                        ["options"] = new JsonArray(
                            new JsonObject { ["label"] = "A", ["value"] = "a" },
                            new JsonObject { ["label"] = "B", ["value"] = "b" }
                        ),
                        ["value"] = new JsonObject { ["@path"] = "/choice" },
                    }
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

    private static string UpdateDataModelMessage(string surfaceId, JsonObject value) =>
        new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = surfaceId,
                ["path"] = "/",
                ["value"] = value,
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
