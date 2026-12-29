using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Xunit;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Shared contract scenarios verifying all 18 A2UI Basic Catalog v1 controls across renderers.
/// </summary>
public static class BasicControlsContractSuite
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    /// <summary>Gets all deterministic Basic Catalog v1 control contract scenarios.</summary>
    public static IReadOnlyList<RendererContractCase> All { get; } =
    [
        new("Text_VariantsAndV10LegacyHeadingGating", TextVariantsAsync),
        new("Image_RendersSafeUrlAndDescriptionAccessibility", ImageRendersSafeUrlAsync),
        new("Icon_NamedGlyphAndValidSvgPath", IconNamedAndSvgPathAsync),
        new("Divider_HorizontalAndVerticalAxes", DividerAxesAsync),
        new("Layout_CardColumnRowAndTemplateList", LayoutContainersAndTemplateListAsync),
        new("Media_VideoAndAudioPlayerRespectNativeCapability", VideoAndAudioPlayerAsync),
        new("TextField_VariantsAndTwoWayWriteBack", TextFieldVariantsAndWriteBackAsync),
        new("CheckBox_TwoWayWriteBackAndToggle", CheckBoxWriteBackAsync),
        new("Slider_TwoWayWriteBackWithSteps", SliderWriteBackAsync),
        new("ChoicePicker_SingleAndMultipleSelectionWriteBack", ChoicePickerWriteBackAsync),
        new("DateTimeInput_TwoWayWriteBack", DateTimeInputWriteBackAsync),
        new("Tabs_SelectionSwitchesActivePanelContent", TabsSelectionAsync),
        new("Modal_OpenAndClose", ModalOpenAndCloseAsync),
        new("Button_VariantsActionDispatchAndDisabledOnErrorCheck", ButtonActionAndGuardAsync),
        new("CheckRules_FirstErrorSemanticsAndNonErrorSeverities", CheckRulesSemanticsAsync),
    ];

    private static string NewSurfaceId(string slug) => $"{slug}-{Guid.NewGuid():N}";

    private static string CreateSurfaceEnvelope(string surfaceId, string componentsJson, string dataModelJson = "{}") =>
        $$"""
        {
          "version": "1.0",
          "createSurface": {
            "surfaceId": "{{surfaceId}}",
            "catalogId": "{{BasicCatalogV1}}",
            "components": {{componentsJson}},
            "dataModel": {{dataModelJson}}
          }
        }
        """;

    private static async Task TextVariantsAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("text");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["bodyText", "captionText"] },
              { "id": "bodyText", "component": "Text", "text": "Body sample", "variant": "body" },
              { "id": "captionText", "component": "Text", "text": "Caption sample", "variant": "caption" }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            RenderedNodeSnapshot? body = await handle.FindNodeAsync("bodyText", cancellationToken: ct).ConfigureAwait(false);
            RenderedNodeSnapshot? caption = await handle.FindNodeAsync("captionText", cancellationToken: ct).ConfigureAwait(false);

            Assert.NotNull(body);
            Assert.Equal("Text", body.ComponentType);
            Assert.True(body.IsVisible);

            Assert.NotNull(caption);
            Assert.Equal("Text", caption.ComponentType);
            Assert.True(caption.IsVisible);

            IReadOnlyList<string> texts = await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false);
            string joined = string.Join(" ", texts);
            Assert.Contains("Body sample", joined, StringComparison.Ordinal);
            Assert.Contains("Caption sample", joined, StringComparison.Ordinal);
        }

        string invalidV10SurfaceId = NewSurfaceId("text-v10-legacy");
        string invalidV10Payload = CreateSurfaceEnvelope(
            invalidV10SurfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["legacyH1"] },
              { "id": "legacyH1", "component": "Text", "text": "Legacy heading text", "variant": "h1" }
            ]
            """
        );
        RendererDriverOptions reportOnly = new()
        {
            SurfaceId = invalidV10SurfaceId,
            SurfaceManagerOptions = new() { ErrorHandlingMode = A2UiErrorHandlingMode.ReportOnly },
        };
        IRenderedSurfaceHandle invalidHandle = await driver.MountAsync([invalidV10Payload], reportOnly, ct).ConfigureAwait(false);
        await using (invalidHandle.ConfigureAwait(false))
        {
            Assert.Contains(
                invalidHandle.Errors,
                e => e.Error is { } err && string.Equals(err.Code, A2UiErrorCodes.ValidationFailed, StringComparison.Ordinal)
            );
        }

        string legacyV09SurfaceId = NewSurfaceId("text-v09-heading");
        string legacyV09Create =
            $$$"""{"version":"v0.9","createSurface":{"surfaceId":"{{{legacyV09SurfaceId}}}","catalogId":"https://a2ui.org/specification/v0_9/basic_catalog.json"}}""";
        string legacyV09Components =
            $$$"""{"version":"v0.9","updateComponents":{"surfaceId":"{{{legacyV09SurfaceId}}}","components":[{"id":"root","component":"Column","children":["legacyH1"]},{"id":"legacyH1","component":"Text","text":"Legacy heading text","variant":"h1"}]}}""";
        IRenderedSurfaceHandle v09Handle = await driver.MountAsync(
            [legacyV09Create, legacyV09Components],
            new RendererDriverOptions { SurfaceId = legacyV09SurfaceId },
            ct
        ).ConfigureAwait(false);
        await using (v09Handle.ConfigureAwait(false))
        {
            await v09Handle.RefreshAsync(ct).ConfigureAwait(false);
            RenderedNodeSnapshot? legacy = await v09Handle.FindNodeAsync("legacyH1", cancellationToken: ct).ConfigureAwait(false);
            Assert.NotNull(legacy);
            Assert.Equal("Text", legacy.ComponentType);
            Assert.True(legacy.IsVisible);
        }
    }

    private static async Task ImageRendersSafeUrlAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("image");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              {
                "id": "root",
                "component": "Image",
                "url": "https://example.com/hero.png",
                "description": "Sample hero photo",
                "fit": "cover",
                "variant": "mediumFeature"
              }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? img = await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(img);
        Assert.Equal("Image", img.ComponentType);
        Assert.True(img.IsVisible);
        Assert.Equal("Sample hero photo", img.Accessibility.Label);
    }

    private static async Task IconNamedAndSvgPathAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("icon");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Row", "children": ["namedIcon", "svgIcon", "unknownIcon"] },
              { "id": "namedIcon", "component": "Icon", "name": "check" },
              { "id": "svgIcon", "component": "Icon", "name": { "svgPath": "M12 2L2 22h20L12 2z" } },
              { "id": "unknownIcon", "component": "Icon", "name": "notARealCatalogIcon" }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? named = await handle.FindNodeAsync("namedIcon", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? svg = await handle.FindNodeAsync("svgIcon", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? unknown = await handle.FindNodeAsync("unknownIcon", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(named);
        Assert.Equal("Icon", named.ComponentType);
        Assert.True(named.IsVisible);
        Assert.DoesNotContain("\u25A0", named.Text ?? string.Empty, StringComparison.Ordinal);

        Assert.NotNull(svg);
        Assert.Equal("Icon", svg.ComponentType);
        Assert.True(svg.IsVisible);
        Assert.DoesNotContain("\u25A0", svg.Text ?? string.Empty, StringComparison.Ordinal);

        Assert.NotNull(unknown);
        Assert.Equal("Icon", unknown.ComponentType);
        Assert.True(unknown.IsVisible);
        IReadOnlyList<string> texts = await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false);
        Assert.Contains(texts, t => t.Contains('\u25A0', StringComparison.Ordinal));
    }

    private static async Task DividerAxesAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("divider");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["hDiv", "vDiv"] },
              { "id": "hDiv", "component": "Divider", "axis": "horizontal" },
              { "id": "vDiv", "component": "Divider", "axis": "vertical" }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? hDiv = await handle.FindNodeAsync("hDiv", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? vDiv = await handle.FindNodeAsync("vDiv", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(hDiv);
        Assert.Equal("Divider", hDiv.ComponentType);
        Assert.True(hDiv.IsVisible);

        Assert.NotNull(vDiv);
        Assert.Equal("Divider", vDiv.ComponentType);
        Assert.True(vDiv.IsVisible);
    }

    private static async Task LayoutContainersAndTemplateListAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("layout");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Card", "child": "mainCol" },
              { "id": "mainCol", "component": "Column", "justify": "start", "align": "stretch", "children": ["headerRow", "itemList"] },
              { "id": "headerRow", "component": "Row", "justify": "spaceBetween", "align": "center", "children": ["headerLabel", "headerCount"] },
              { "id": "headerLabel", "component": "Text", "text": "Items" },
              { "id": "headerCount", "component": "Text", "text": "3" },
              { "id": "itemList", "component": "List", "direction": "vertical", "children": { "path": "/items", "componentId": "itemText" } },
              { "id": "itemText", "component": "Text", "text": { "@path": "name" } }
            ]
            """,
            """
            {
              "items": [
                { "name": "Alpha" },
                { "name": "Beta" },
                { "name": "Gamma" }
              ]
            }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);

        Assert.Equal("Card", (await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.Equal("Column", (await handle.FindNodeAsync("mainCol", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.Equal("Row", (await handle.FindNodeAsync("headerRow", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.Equal("List", (await handle.FindNodeAsync("itemList", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);

        string[] expectedNames = ["Alpha", "Beta", "Gamma"];
        for (int i = 0; i < expectedNames.Length; i++)
        {
            RenderedNodeSnapshot? item = await handle.FindNodeAsync("itemText", templateIndex: i, cancellationToken: ct).ConfigureAwait(false);
            Assert.NotNull(item);
            Assert.Equal("Text", item.ComponentType);
            Assert.Equal(i, item.TemplateIndex);
        }

        string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        foreach (string name in expectedNames)
        {
            Assert.Contains(name, joined, StringComparison.Ordinal);
        }
    }

    private static async Task VideoAndAudioPlayerAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("media");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["videoPlayer", "audioPlayer"] },
              { "id": "videoPlayer", "component": "Video", "url": "https://example.com/clip.mp4", "posterUrl": "https://example.com/poster.png" },
              { "id": "audioPlayer", "component": "AudioPlayer", "url": "https://example.com/sound.mp3", "description": "Intro track" }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? video = await handle.FindNodeAsync("videoPlayer", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? audio = await handle.FindNodeAsync("audioPlayer", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(video);
        Assert.Equal("Video", video.ComponentType);
        Assert.True(video.IsVisible);

        Assert.NotNull(audio);
        Assert.Equal("AudioPlayer", audio.ComponentType);
        Assert.True(audio.IsVisible);

        string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        if (driver.SupportsNativeMediaElements)
        {
            Assert.DoesNotContain("Blocked unsafe media URL", joined, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Intro track", joined, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("[Video:", joined, StringComparison.Ordinal);
            Assert.Contains("[AudioPlayer:", joined, StringComparison.Ordinal);
            Assert.DoesNotContain("blocked unsafe url", joined, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static async Task TextFieldVariantsAndWriteBackAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("textfield");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["shortField", "longField", "numField", "secretField"] },
              { "id": "shortField", "component": "TextField", "label": "Name", "value": { "@path": "/form/name" }, "placeholder": "Enter name", "variant": "shortText" },
              { "id": "longField", "component": "TextField", "label": "Bio", "value": { "@path": "/form/bio" }, "variant": "longText" },
              { "id": "numField", "component": "TextField", "label": "Count", "value": { "@path": "/form/count" }, "variant": "number" },
              { "id": "secretField", "component": "TextField", "label": "Password", "value": { "@path": "/form/secret" }, "variant": "obscured" }
            ]
            """,
            """
            {
              "form": {
                "name": "Initial",
                "bio": "Hello",
                "count": "5",
                "secret": "pass"
              }
            }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        Assert.Equal("TextField", (await handle.FindNodeAsync("shortField", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.Equal("TextField", (await handle.FindNodeAsync("longField", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.Equal("TextField", (await handle.FindNodeAsync("numField", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.Equal("TextField", (await handle.FindNodeAsync("secretField", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);

        await handle.SetTextAsync("shortField", "Updated Name", cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Assert.NotNull(handle.Surface);
        Assert.Equal("Updated Name", handle.Surface.DataModel.Resolve(DynamicValue.FromPath("/form/name")));
        RenderedNodeSnapshot? updated = await handle.FindNodeAsync("shortField", cancellationToken: ct).ConfigureAwait(false);
        Assert.NotNull(updated);
        Assert.Equal("Updated Name", updated.Value);
        Assert.Equal("Name", updated.Accessibility.Label);
        IReadOnlyList<string> visibleAfterType = await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false);
        Assert.Contains(visibleAfterType, static t => t.Contains("Name", StringComparison.Ordinal));
        Assert.DoesNotContain(visibleAfterType, static t => t.Contains("Enter name", StringComparison.Ordinal));
    }

    private static async Task CheckBoxWriteBackAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("checkbox");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "CheckBox", "label": "Accept terms", "value": { "@path": "/prefs/accepted" } }
            ]
            """,
            """
            { "prefs": { "accepted": false } }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? initial = await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false);
        Assert.NotNull(initial);
        Assert.Equal("CheckBox", initial.ComponentType);
        Assert.False(initial.IsChecked);

        await handle.SetCheckedAsync("root", true, cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Assert.NotNull(handle.Surface);
        JsonElement? checkedEl = handle.Surface.DataModel.ResolveJsonElement(DynamicValue.FromPath("/prefs/accepted"));
        Assert.NotNull(checkedEl);
        Assert.Equal(JsonValueKind.True, checkedEl.Value.ValueKind);
        Assert.True((await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false))?.IsChecked);

        await handle.SetCheckedAsync("root", false, cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);
        Assert.False((await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false))?.IsChecked);
    }

    private static async Task SliderWriteBackAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("slider");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Slider", "label": "Volume", "min": 0, "max": 100, "steps": 10, "value": { "@path": "/audio/volume" } }
            ]
            """,
            """
            { "audio": { "volume": 30 } }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? slider = await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false);
        Assert.NotNull(slider);
        Assert.Equal("Slider", slider.ComponentType);

        await handle.SetSliderAsync("root", 70, cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Assert.NotNull(handle.Surface);
        JsonElement? val = handle.Surface.DataModel.ResolveJsonElement(DynamicValue.FromPath("/audio/volume"));
        Assert.NotNull(val);
        Assert.Equal(70, val.Value.GetDouble(), precision: 2);
        Assert.Contains(await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false), static t => t.Contains("70", StringComparison.Ordinal));

        string serverUpdate = "{\"version\":\"1.0\",\"updateDataModel\":{\"surfaceId\":\"" + surfaceId + "\",\"path\":\"/audio/volume\",\"value\":45}}";
        await handle.ProcessMessagesAsync([serverUpdate], ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);
        Assert.Contains(await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false), static t => t.Contains("45", StringComparison.Ordinal));
    }

    private static async Task ChoicePickerWriteBackAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("choice");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["singlePicker", "multiPicker"] },
              {
                "id": "singlePicker",
                "component": "ChoicePicker",
                "label": "Plan",
                "variant": "mutuallyExclusive",
                "displayStyle": "checkbox",
                "options": [
                  { "label": "Free", "value": "free" },
                  { "label": "Pro", "value": "pro" }
                ],
                "value": { "@path": "/selection/plan" }
              },
              {
                "id": "multiPicker",
                "component": "ChoicePicker",
                "label": "Topics",
                "variant": "multipleSelection",
                "displayStyle": "chips",
                "filterable": true,
                "options": [
                  { "label": "AI", "value": "ai" },
                  { "label": "UI", "value": "ui" },
                  { "label": "Cloud", "value": "cloud" }
                ],
                "value": { "@path": "/selection/topics" }
              }
            ]
            """,
            """
            {
              "selection": {
                "plan": ["free"],
                "topics": []
              }
            }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        Assert.Equal("ChoicePicker", (await handle.FindNodeAsync("singlePicker", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.Equal("ChoicePicker", (await handle.FindNodeAsync("multiPicker", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);

        await handle.SelectChoicesAsync("singlePicker", ["pro"], cancellationToken: ct).ConfigureAwait(false);
        await handle.SelectChoicesAsync("multiPicker", ["ai", "cloud"], cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Assert.NotNull(handle.Surface);
        string[] planValues = ReadStringArray(handle.Surface.DataModel.ResolveJsonElement(DynamicValue.FromPath("/selection/plan")));
        Assert.Equal(["pro"], planValues);

        string[] topicValues = ReadStringArray(handle.Surface.DataModel.ResolveJsonElement(DynamicValue.FromPath("/selection/topics")));
        Assert.Contains("ai", topicValues, StringComparer.Ordinal);
        Assert.Contains("cloud", topicValues, StringComparer.Ordinal);
        Assert.DoesNotContain("ui", topicValues, StringComparer.Ordinal);
    }

    private static async Task DateTimeInputWriteBackAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("datetime");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              {
                "id": "root",
                "component": "DateTimeInput",
                "label": "Booking Date",
                "enableDate": true,
                "enableTime": false,
                "min": "2026-01-01",
                "max": "2026-12-31",
                "value": { "@path": "/booking/date" }
              }
            ]
            """,
            """
            { "booking": { "date": "2026-05-01" } }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? picker = await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false);
        Assert.NotNull(picker);
        Assert.Equal("DateTimeInput", picker.ComponentType);

        await handle.SetDateTimeAsync("root", "2026-06-15", cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        Assert.NotNull(handle.Surface);
        string? stored = handle.Surface.DataModel.Resolve(DynamicValue.FromPath("/booking/date"));
        Assert.NotNull(stored);
        Assert.StartsWith("2026-06-15", stored, StringComparison.Ordinal);

        string emptySurfaceId = NewSurfaceId("datetime-empty");
        string emptyPayload = CreateSurfaceEnvelope(
            emptySurfaceId,
            """
            [
              { "id": "emptyDt", "component": "DateTimeInput", "label": "Unconfigured Date" }
            ]
            """
        );
        IRenderedSurfaceHandle emptyHandle = await driver.MountAsync([emptyPayload], cancellationToken: ct).ConfigureAwait(false);
        await using var _empty = emptyHandle.ConfigureAwait(false);
        Assert.Contains(await emptyHandle.GetVisibleTextsAsync(ct).ConfigureAwait(false), static t => t.Contains("Unconfigured Date", StringComparison.Ordinal));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => emptyHandle.SetDateTimeAsync("emptyDt", "2026-06-15", cancellationToken: ct)
        ).ConfigureAwait(false);
    }

    private static async Task TabsSelectionAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("tabs");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              {
                "id": "root",
                "component": "Tabs",
                "tabs": [
                  { "title": "Overview", "child": "tab1" },
                  { "title": "Details", "child": "tab2" }
                ]
              },
              { "id": "tab1", "component": "Text", "text": "Overview body content" },
              { "id": "tab2", "component": "Text", "text": "Details body content" }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        Assert.Equal("Tabs", (await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);

        string initialText = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.Contains("Overview body content", initialText, StringComparison.Ordinal);

        await handle.SelectTabAsync("root", 1, cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        string updatedText = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.Contains("Details body content", updatedText, StringComparison.Ordinal);
    }

    private static async Task ModalOpenAndCloseAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("modal");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Modal", "trigger": "openBtn", "content": "modalBody" },
              { "id": "openBtn", "component": "Button", "child": "openLabel", "action": { "event": { "name": "noop", "context": {} } } },
              { "id": "openLabel", "component": "Text", "text": "Open dialog" },
              { "id": "modalBody", "component": "Text", "text": "Modal dialog body" }
            ]
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        Assert.Equal("Modal", (await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false))?.ComponentType);
        Assert.False(await handle.IsModalOpenAsync("root", ct).ConfigureAwait(false));

        await handle.ClickAsync("openBtn", cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);
        Assert.True(await handle.IsModalOpenAsync("root", ct).ConfigureAwait(false));

        await handle.CloseModalAsync("root", ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);
        Assert.False(await handle.IsModalOpenAsync("root", ct).ConfigureAwait(false));
    }

    private static async Task ButtonActionAndGuardAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("button");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["submitBtn", "borderlessBtn", "guardedBtn"] },
              {
                "id": "submitBtn",
                "component": "Button",
                "variant": "primary",
                "child": "submitLabel",
                "action": {
                  "event": {
                    "name": "submitForm",
                    "context": { "user": { "@path": "/form/user" } }
                  }
                }
              },
              { "id": "submitLabel", "component": "Text", "text": "Submit" },
              {
                "id": "borderlessBtn",
                "component": "Button",
                "variant": "borderless",
                "child": "borderlessLabel",
                "action": { "event": { "name": "cancel", "context": {} } }
              },
              { "id": "borderlessLabel", "component": "Text", "text": "Cancel" },
              {
                "id": "guardedBtn",
                "component": "Button",
                "variant": "default",
                "child": "guardedLabel",
                "action": { "event": { "name": "guardedSubmit", "context": {} } },
                "@checks": [
                  {
                    "condition": { "@call": "required", "args": { "value": { "@path": "/form/missing" } } },
                    "message": "Required before submit"
                  }
                ]
              },
              { "id": "guardedLabel", "component": "Text", "text": "Guarded" }
            ]
            """,
            """
            { "form": { "user": "Ada", "missing": "" } }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? submitBtn = await handle.FindNodeAsync("submitBtn", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? borderlessBtn = await handle.FindNodeAsync("borderlessBtn", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? guardedBtn = await handle.FindNodeAsync("guardedBtn", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(submitBtn);
        Assert.True(submitBtn.IsEnabled);
        Assert.NotNull(borderlessBtn);
        Assert.Equal("Button", borderlessBtn.ComponentType);
        Assert.NotNull(guardedBtn);
        Assert.False(guardedBtn.IsEnabled);

        await handle.ClickAsync("submitBtn", cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        UserActionEventArgs action = Assert.Single(handle.Actions);
        Assert.Equal(surfaceId, action.SurfaceId);
        Assert.Equal("submitBtn", action.ComponentId);
        Assert.Equal("submitForm", action.ActionName);
        Assert.True(action.Context.TryGetValue("user", out JsonElement userEl));
        Assert.Equal("Ada", userEl.GetString());

        string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.True(
            joined.Contains("Required before submit", StringComparison.Ordinal)
                || string.Equals(guardedBtn.Accessibility.DescribedByText, "Required before submit", StringComparison.Ordinal),
            $"Expected 'Required before submit' in visible text [{joined}] or DescribedByText [{guardedBtn.Accessibility.DescribedByText}]."
        );

        await handle.ClickAsync("guardedBtn", cancellationToken: ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);
        Assert.Single(handle.Actions);
    }

    private static async Task CheckRulesSemanticsAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string surfaceId = NewSurfaceId("checks");
        string payload = CreateSurfaceEnvelope(
            surfaceId,
            """
            [
              { "id": "root", "component": "Column", "children": ["errorField", "warnField", "infoField"] },
              {
                "id": "errorField",
                "component": "TextField",
                "label": "Username",
                "value": { "@path": "/form/value" },
                "@checks": [
                  {
                    "condition": { "@call": "required", "args": { "value": { "@path": "/form/value" } } },
                    "message": "First error message"
                  },
                  {
                    "condition": { "@call": "length", "args": { "value": { "@path": "/form/value" }, "min": 5 } },
                    "message": "Second error message"
                  }
                ]
              },
              {
                "id": "warnField",
                "component": "TextField",
                "label": "Nickname",
                "value": { "@path": "/form/nick" },
                "@checks": [
                  { "condition": { "@path": "/checks/warn" }, "message": "Fallback warn" }
                ]
              },
              {
                "id": "infoField",
                "component": "TextField",
                "label": "Hint",
                "value": { "@path": "/form/hint" },
                "@checks": [
                  { "condition": { "@path": "/checks/info" }, "message": "Fallback info" }
                ]
              }
            ]
            """,
            """
            {
              "form": { "value": "", "nick": "Al", "hint": "ok" },
              "checks": {
                "warn": { "valid": false, "message": "Heads up warning", "severity": "warning" },
                "info": { "valid": false, "message": "FYI info note", "severity": "info" }
              }
            }
            """
        );

        IRenderedSurfaceHandle handle = await driver.MountAsync([payload], cancellationToken: ct).ConfigureAwait(false);
        await using var _ = handle.ConfigureAwait(false);
        RenderedNodeSnapshot? errorField = await handle.FindNodeAsync("errorField", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? warnField = await handle.FindNodeAsync("warnField", cancellationToken: ct).ConfigureAwait(false);
        RenderedNodeSnapshot? infoField = await handle.FindNodeAsync("infoField", cancellationToken: ct).ConfigureAwait(false);

        Assert.NotNull(errorField);
        Assert.True(errorField.Accessibility.IsInvalid);

        Assert.NotNull(warnField);
        Assert.False(warnField.Accessibility.IsInvalid);

        Assert.NotNull(infoField);
        Assert.False(infoField.Accessibility.IsInvalid);

        string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
        Assert.Contains("First error message", joined, StringComparison.Ordinal);
        Assert.DoesNotContain("Second error message", joined, StringComparison.Ordinal);
        Assert.Contains("Heads up warning", joined, StringComparison.Ordinal);
        Assert.Contains("FYI info note", joined, StringComparison.Ordinal);

        string updatePayload = $$"""
            {
              "version": "1.0",
              "updateDataModel": {
                "surfaceId": "{{surfaceId}}",
                "path": "/form/value",
                "value": "ValidUser"
              }
            }
            """;
        await handle.ProcessMessagesAsync([updatePayload], ct).ConfigureAwait(false);
        await handle.RefreshAsync(ct).ConfigureAwait(false);

        RenderedNodeSnapshot? cleared = await handle.FindNodeAsync("errorField", cancellationToken: ct).ConfigureAwait(false);
        Assert.NotNull(cleared);
        Assert.False(cleared.Accessibility.IsInvalid);
    }

    private static string[] ReadStringArray(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.Array } array)
        {
            return [];
        }

        List<string> values = [];
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } s)
            {
                values.Add(s);
            }
        }

        return [.. values];
    }
}
