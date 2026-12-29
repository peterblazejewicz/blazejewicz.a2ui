using System.Text.Json;
using System.Text.Json.Nodes;
using Blazejewicz.A2Ui.Core;

namespace Blazejewicz.A2Ui.Gallery.Shared.KitchenSink;

/// <summary>
/// Dynamically builds the Basic Catalog v1 Kitchen Sink payload from the embedded upstream
/// <c>catalog.json</c> schema plus a sample custom catalog demo payload.
/// </summary>
public static class GalleryKitchenSink
{
    private const string EmbeddedCatalogResourceName = "Blazejewicz.A2Ui.Gallery.Shared.catalog.v1.json";

    // Matches SampleCustomCatalog.CatalogId (kept inline because A2Ui.Gallery.Shared only references A2Ui.Core).
    private const string SampleCustomCatalogId = "https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json";

    // 160x90 solid brand-blue placeholder PNG keeps fixed aspect ratio in showcase layouts.
    internal const string InlinePngDataUrl =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAKAAAABaCAIAAACwpMoFAAAAoklEQVR42u3RAQ0AAAjDsDvAKBbxhg9oMgVrqkeHiwWABViABViABViAAQuwAAuwAAuwAAMWYAEWYAEWYAEWYMACLMACLMACLMCABViABViABViAAQuwAAuwAAuwAAswYAEWYAEWYAEWYMACLMACLMACLMCAXQAswAIswAIswAIMWIAFWIAFWIAFGLAAC7AAC7AAC7AAAxZgARZgARZgAf7VAlaSkf2KZJRhAAAAAElFTkSuQmCC";

    internal const string InlineWavDataUrl =
        "data:audio/wav;base64,UklGRiQAAABXQVZFZm10IBAAAAABAAEAQB8AAEAfAAABAAgAZGF0YQAAAAA=";

    internal const string SampleVideoUrl = "https://example.com/sample-video.mp4";

    /// <summary>Reads all component type names declared in Basic Catalog v1 <c>catalog.json</c>.</summary>
    public static IReadOnlyList<string> LoadBasicCatalogComponentNames()
    {
        using Stream stream = typeof(GalleryKitchenSink).Assembly.GetManifestResourceStream(EmbeddedCatalogResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{EmbeddedCatalogResourceName}' not found.");
        using JsonDocument doc = JsonDocument.Parse(stream);
        if (!doc.RootElement.TryGetProperty("components", out JsonElement components)
            || components.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Embedded resource '{EmbeddedCatalogResourceName}' does not contain a 'components' object.");
        }

        return [.. components.EnumerateObject().Select(static prop => prop.Name)];
    }

    /// <summary>Builds an ordered v1.0 message sequence exercising every Basic Catalog v1 component.</summary>
    public static IReadOnlyList<string> CreateBasicCatalogMessages()
    {
        const string SurfaceId = "kitchen-sink-basic";
        IReadOnlyList<string> catalogComponents = LoadBasicCatalogComponentNames();
        var children = new JsonArray();
        var components = new JsonArray();

        foreach (string name in catalogComponents)
        {
            if (string.Equals(name, "Column", StringComparison.Ordinal))
            {
                // Root container itself satisfies Column; also include a nested sample section.
                const string Id = "ks_column";
                children.Add(Id);
                components.Add(new JsonObject
                {
                    ["id"] = Id,
                    ["component"] = "Column",
                    ["children"] = new JsonArray("ks_column_label"),
                });
                components.Add(new JsonObject
                {
                    ["id"] = "ks_column_label",
                    ["component"] = "Text",
                    ["text"] = "Nested Column content",
                });
                continue;
            }

            (string nodeId, JsonObject[] nodes) = BuildSampleNodes(name);
            children.Add(nodeId);
            foreach (JsonObject node in nodes)
            {
                components.Add(node);
            }
        }

        components.Insert(0, new JsonObject
        {
            ["id"] = "root",
            ["component"] = "Column",
            ["children"] = children,
        });

        string create = new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = SurfaceId,
                ["catalogId"] = A2UiProtocol.BasicCatalogIdV10,
            },
        }.ToJsonString();

        string data = new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = SurfaceId,
                ["path"] = "/",
                ["value"] = new JsonObject
                {
                    ["textInput"] = "Hello A2UI",
                    ["checked"] = true,
                    ["choice"] = new JsonArray("alpha"),
                    ["sliderValue"] = 60,
                    ["dateValue"] = "2026-12-28",
                },
            },
        }.ToJsonString();

        string update = new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = SurfaceId,
                ["components"] = components,
            },
        }.ToJsonString();

        return [create, data, update];
    }

    /// <summary>Builds a mixed v1.0 demo payload featuring <c>MetricCard</c> and <c>RatingBar</c>.</summary>
    public static IReadOnlyList<string> CreateCustomCatalogDemoMessages()
    {
        const string SurfaceId = "sample-metrics";

        string create = new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["createSurface"] = new JsonObject
            {
                ["surfaceId"] = SurfaceId,
                ["catalogId"] = A2UiProtocol.BasicCatalogIdV10,
            },
        }.ToJsonString();

        string data = new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = SurfaceId,
                ["path"] = "/",
                ["value"] = new JsonObject
                {
                    ["latency"] = "42",
                    ["rating"] = 4,
                },
            },
        }.ToJsonString();

        string update = new JsonObject
        {
            ["version"] = A2UiProtocol.Version10,
            ["updateComponents"] = new JsonObject
            {
                ["surfaceId"] = SurfaceId,
                ["components"] = new JsonArray(
                    new JsonObject
                    {
                        ["id"] = "root",
                        ["component"] = "Column",
                        ["children"] = new JsonArray("heading", "metric", "rating"),
                    },
                    new JsonObject
                    {
                        ["id"] = "heading",
                        ["component"] = "Text",
                        ["text"] = "Custom Catalog Sample (@catalogId)",
                        ["variant"] = "body",
                    },
                    new JsonObject
                    {
                        ["id"] = "metric",
                        ["component"] = "MetricCard",
                        ["@catalogId"] = SampleCustomCatalogId,
                        ["title"] = "P95 Latency",
                        ["value"] = new JsonObject { ["@path"] = "/latency" },
                        ["unit"] = "ms",
                        ["trend"] = "down",
                    },
                    new JsonObject
                    {
                        ["id"] = "rating",
                        ["component"] = "RatingBar",
                        ["@catalogId"] = SampleCustomCatalogId,
                        ["label"] = "Satisfaction",
                        ["value"] = new JsonObject { ["@path"] = "/rating" },
                        ["max"] = 5,
                        ["action"] = new JsonObject
                        {
                            ["event"] = new JsonObject
                            {
                                ["name"] = "rate_demo",
                                ["context"] = new JsonObject
                                {
                                    ["rating"] = new JsonObject { ["@path"] = "/rating" },
                                },
                            },
                        },
                    }
                ),
            },
        }.ToJsonString();

        return [create, data, update];
    }

    private static (string RootId, JsonObject[] Nodes) BuildSampleNodes(string componentName) => componentName switch
    {
        "Text" => ("ks_text", [new() { ["id"] = "ks_text", ["component"] = "Text", ["text"] = "Basic Catalog Text (v1.0)", ["variant"] = "body" }]),
        "Image" => ("ks_image", [new() { ["id"] = "ks_image", ["component"] = "Image", ["url"] = InlinePngDataUrl, ["description"] = "Sample placeholder" }]),
        "Icon" => ("ks_icon", [new() { ["id"] = "ks_icon", ["component"] = "Icon", ["name"] = "star" }]),
        "Video" => ("ks_video", [new() { ["id"] = "ks_video", ["component"] = "Video", ["url"] = SampleVideoUrl }]),
        "AudioPlayer" => ("ks_audio", [new() { ["id"] = "ks_audio", ["component"] = "AudioPlayer", ["url"] = InlineWavDataUrl, ["description"] = "Audio sample" }]),
        "Row" => ("ks_row", [
            new() { ["id"] = "ks_row", ["component"] = "Row", ["children"] = new JsonArray("ks_row_a", "ks_row_b") },
            new() { ["id"] = "ks_row_a", ["component"] = "Text", ["text"] = "Row A" },
            new() { ["id"] = "ks_row_b", ["component"] = "Text", ["text"] = "Row B" },
        ]),
        "List" => ("ks_list", [
            new() { ["id"] = "ks_list", ["component"] = "List", ["children"] = new JsonArray("ks_list_a", "ks_list_b") },
            new() { ["id"] = "ks_list_a", ["component"] = "Text", ["text"] = "List item 1" },
            new() { ["id"] = "ks_list_b", ["component"] = "Text", ["text"] = "List item 2" },
        ]),
        "Card" => ("ks_card", [
            new() { ["id"] = "ks_card", ["component"] = "Card", ["child"] = "ks_card_text" },
            new() { ["id"] = "ks_card_text", ["component"] = "Text", ["text"] = "Card content" },
        ]),
        "Tabs" => ("ks_tabs", [
            new()
            {
                ["id"] = "ks_tabs",
                ["component"] = "Tabs",
                ["tabs"] = new JsonArray(
                    new JsonObject { ["title"] = "Tab 1", ["child"] = "ks_tab_1" },
                    new JsonObject { ["title"] = "Tab 2", ["child"] = "ks_tab_2" }
                ),
            },
            new() { ["id"] = "ks_tab_1", ["component"] = "Text", ["text"] = "First tab body" },
            new() { ["id"] = "ks_tab_2", ["component"] = "Text", ["text"] = "Second tab body" },
        ]),
        "Modal" => ("ks_modal", [
            new() { ["id"] = "ks_modal", ["component"] = "Modal", ["trigger"] = "ks_modal_btn", ["content"] = "ks_modal_body" },
            new() { ["id"] = "ks_modal_btn", ["component"] = "Button", ["child"] = "ks_modal_lbl", ["action"] = new JsonObject { ["event"] = new JsonObject { ["name"] = "open_modal" } } },
            new() { ["id"] = "ks_modal_lbl", ["component"] = "Text", ["text"] = "Open Modal" },
            new() { ["id"] = "ks_modal_body", ["component"] = "Text", ["text"] = "Modal dialog body" },
        ]),
        "Divider" => ("ks_divider", [new() { ["id"] = "ks_divider", ["component"] = "Divider" }]),
        "Button" => ("ks_button", [
            new() { ["id"] = "ks_button", ["component"] = "Button", ["child"] = "ks_button_lbl", ["variant"] = "primary", ["action"] = new JsonObject { ["event"] = new JsonObject { ["name"] = "kitchen_sink_click", ["context"] = new JsonObject { ["source"] = "kitchen_sink" } } } },
            new() { ["id"] = "ks_button_lbl", ["component"] = "Text", ["text"] = "Trigger Action" },
        ]),
        "TextField" => ("ks_textfield", [new() { ["id"] = "ks_textfield", ["component"] = "TextField", ["label"] = "Text Field", ["value"] = new JsonObject { ["@path"] = "/textInput" } }]),
        "CheckBox" => ("ks_checkbox", [new() { ["id"] = "ks_checkbox", ["component"] = "CheckBox", ["label"] = "Enabled", ["value"] = new JsonObject { ["@path"] = "/checked" } }]),
        "ChoicePicker" => ("ks_choice", [
            new()
            {
                ["id"] = "ks_choice",
                ["component"] = "ChoicePicker",
                ["label"] = "Choice",
                ["variant"] = "mutuallyExclusive",
                ["options"] = new JsonArray(
                    new JsonObject { ["label"] = "Alpha", ["value"] = "alpha" },
                    new JsonObject { ["label"] = "Beta", ["value"] = "beta" }
                ),
                ["value"] = new JsonObject { ["@path"] = "/choice" },
            },
        ]),
        "Slider" => ("ks_slider", [new() { ["id"] = "ks_slider", ["component"] = "Slider", ["label"] = "Slider", ["min"] = 0, ["max"] = 100, ["value"] = new JsonObject { ["@path"] = "/sliderValue" } }]),
        "DateTimeInput" => ("ks_date", [new() { ["id"] = "ks_date", ["component"] = "DateTimeInput", ["label"] = "Date", ["enableDate"] = true, ["value"] = new JsonObject { ["@path"] = "/dateValue" } }]),
        _ => ($"ks_{componentName.ToLowerInvariant()}", [new() { ["id"] = $"ks_{componentName.ToLowerInvariant()}", ["component"] = "Text", ["text"] = $"Component: {componentName}" }]),
    };
}
