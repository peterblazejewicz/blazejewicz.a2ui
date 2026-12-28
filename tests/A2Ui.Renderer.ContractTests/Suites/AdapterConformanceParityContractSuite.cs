using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;
using Xunit;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Suites;

/// <summary>
/// Cross-renderer parity contract suite pinning key upstream <c>adapter_conformance.yaml</c>
/// scenarios across both Avalonia and Blazor renderers.
/// </summary>
public static class AdapterConformanceParityContractSuite
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    /// <summary>Gets all cross-renderer adapter parity contract cases.</summary>
    public static IReadOnlyList<RendererContractCase> All { get; } =
    [
        new("DeclaredHierarchy_RendersNestedOrder", DeclaredHierarchyAsync),
        new("ProgressiveChildArrival_ResolvesPendingChild", ProgressiveChildArrivalAsync),
        new("DynamicListRepeater_EvaluatesIndexAndUpdates", DynamicListRepeaterAsync),
        new("TwoWayBinding_UpdatesDependentText", TwoWayBindingUpdatesDependentTextAsync),
        new("ActionExecution_EventVsLocalFunction", ActionEventVsLocalFunctionAsync),
        new("ValidationSeverities_ErrorBlocksWarningInfoAllow", ValidationSeveritiesAsync),
        new("Accessibility_ImplicitChildTextAndExplicitOverride", AccessibilityImplicitAndExplicitAsync),
        new("V10Theme_DroppedInPermissiveMode", V10ThemePermissiveModeAsync),
        new("TabsAndModal_SwitchAndOpenContent", TabsAndModalAsync),
        new("DeleteSurface_RemovesRenderedSurface", DeleteSurfaceAsync),
    ];

    private static string NewSurfaceId(string slug) => $"{slug}-{Guid.NewGuid():N}";

    private static async Task DeclaredHierarchyAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("hierarchy");
        string create = $$$"""{"version":"1.0","createSurface":{"surfaceId":"{{{sid}}}","catalogId":"{{{BasicCatalogV1}}}"}}""";
        string components = $$$$$$"""
            {
              "version": "1.0",
              "updateComponents": {
                "surfaceId": "{{{{{{sid}}}}}}",
                "components": [
                  {"id":"root","component":"Column","children":["header_card","action_row"]},
                  {"id":"header_card","component":"Card","child":"title_text"},
                  {"id":"title_text","component":"Text","text":"Welcome to A2UI"},
                  {"id":"action_row","component":"Row","children":["primary_btn","secondary_text"]},
                  {"id":"primary_btn","component":"Button","child":"primary_btn_label","action":{"event":{"name":"get_started"}}},
                  {"id":"primary_btn_label","component":"Text","text":"Get Started"},
                  {"id":"secondary_text","component":"Text","text":"Learn More"}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create, components], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            Assert.NotNull(await handle.FindNodeAsync("header_card", cancellationToken: ct).ConfigureAwait(false));
            Assert.NotNull(await handle.FindNodeAsync("primary_btn", cancellationToken: ct).ConfigureAwait(false));
            string joined = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            Assert.Contains("Welcome to A2UI", joined, StringComparison.Ordinal);
            Assert.Contains("Get Started", joined, StringComparison.Ordinal);
            Assert.Contains("Learn More", joined, StringComparison.Ordinal);
        }
    }

    private static async Task ProgressiveChildArrivalAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("progressive");
        string create = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{sid}}",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  {"id":"root","component":"Card","child":"deferred_text"}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            Assert.NotNull(await handle.FindNodeAsync("root", cancellationToken: ct).ConfigureAwait(false));
            Assert.Null(await handle.FindNodeAsync("deferred_text", cancellationToken: ct).ConfigureAwait(false));

            string arrive = $$"""
                {
                  "version": "1.0",
                  "updateComponents": {
                    "surfaceId": "{{sid}}",
                    "components": [
                      {"id":"deferred_text","component":"Text","text":"Arrived Safely"}
                    ]
                  }
                }
                """;
            await handle.ProcessMessagesAsync([arrive], ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            RenderedNodeSnapshot? arrived = await handle.FindNodeAsync("deferred_text", cancellationToken: ct).ConfigureAwait(false);
            Assert.NotNull(arrived);
            Assert.Equal("Arrived Safely", arrived.Text);
        }
    }

    private static async Task DynamicListRepeaterAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("repeater");
        string create = $$$$$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{{{{sid}}}}}}",
                "catalogId": "{{{{{{BasicCatalogV1}}}}}}",
                "dataModel": {"items":[{"name":"Alpha"},{"name":"Beta"}]},
                "components": [
                  {"id":"root","component":"List","children":{"componentId":"item_row","path":"/items"}},
                  {"id":"item_row","component":"Text","text":{"@call":"formatString","args":{"value":"${@index()}: ${name}"}}}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            string initial = string.Join(" | ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            Assert.Contains("0: Alpha", initial, StringComparison.Ordinal);
            Assert.Contains("1: Beta", initial, StringComparison.Ordinal);

            string reorder = $$"""
                {
                  "version": "1.0",
                  "updateDataModel": {
                    "surfaceId": "{{sid}}",
                    "path": "/items",
                    "value": [{"name":"Alpha"},{"name":"Gamma"},{"name":"Beta"}]
                  }
                }
                """;
            await handle.ProcessMessagesAsync([reorder], ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            string updated = string.Join(" | ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            Assert.Contains("0: Alpha", updated, StringComparison.Ordinal);
            Assert.Contains("1: Gamma", updated, StringComparison.Ordinal);
            Assert.Contains("2: Beta", updated, StringComparison.Ordinal);
        }
    }

    private static async Task TwoWayBindingUpdatesDependentTextAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("binding");
        string create = $$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{sid}}}",
                "catalogId": "{{{BasicCatalogV1}}}",
                "dataModel": {"username":"Ada"},
                "components": [
                  {"id":"root","component":"Column","children":["name_input","preview_text"]},
                  {"id":"name_input","component":"TextField","label":"Username","value":{"@path":"/username"}},
                  {"id":"preview_text","component":"Text","text":{"@path":"/username"}}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            Assert.Equal("Ada", (await handle.FindNodeAsync("preview_text", cancellationToken: ct).ConfigureAwait(false))?.Text);

            await handle.SetTextAsync("name_input", "Grace", cancellationToken: ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            Assert.Equal("Grace", (await handle.FindNodeAsync("preview_text", cancellationToken: ct).ConfigureAwait(false))?.Text);
        }
    }

    private static async Task ActionEventVsLocalFunctionAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("actions");
        int localCalls = 0;
        var registry = new Core.Functions.FunctionRegistryBuilder()
            .RegisterBasicCatalog()
            .Register("bumpLocal", _ =>
            {
                localCalls++;
                return "ok";
            })
            .Build();

        string create = $$$$$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{{{{sid}}}}}}",
                "catalogId": "{{{{{{BasicCatalogV1}}}}}}",
                "dataModel": {"sku":"sku-42"},
                "components": [
                  {"id":"root","component":"Row","children":["event_btn","func_btn"]},
                  {"id":"event_btn","component":"Button","child":"event_label","action":{"event":{"name":"buy_item","context":{"sku":{"@path":"/sku"}}}}},
                  {"id":"event_label","component":"Text","text":"Buy"},
                  {"id":"func_btn","component":"Button","child":"func_label","action":{"functionCall":{"@call":"bumpLocal","args":{}}}},
                  {"id":"func_label","component":"Text","text":"Local"}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync(
            [create],
            new RendererDriverOptions { SurfaceId = sid, FunctionRegistry = registry },
            ct
        ).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            await handle.ClickAsync("event_btn", cancellationToken: ct).ConfigureAwait(false);
            Assert.Single(handle.Actions);
            Assert.Equal("buy_item", handle.Actions[0].ActionName);
            Assert.Equal("sku-42", handle.Actions[0].Context["sku"].GetString());

            await handle.ClickAsync("func_btn", cancellationToken: ct).ConfigureAwait(false);
            Assert.Single(handle.Actions);
            Assert.Equal(1, localCalls);
        }
    }

    private static async Task ValidationSeveritiesAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("validation");
        string create = $$$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{{sid}}}}",
                "catalogId": "{{{{BasicCatalogV1}}}}",
                "dataModel": {
                  "email": "not-an-email",
                  "nicknameWarning": {"valid":false,"code":"SHORT_NICKNAME","message":"Nickname is short but allowed.","severity":"warning"},
                  "phoneInfo": {"valid":false,"code":"OPTIONAL_PHONE","message":"Optional phone","severity":"info"}
                },
                "components": [
                  {"id":"root","component":"Column","children":["email_input","nickname_input","phone_input"]},
                  {"id":"email_input","component":"TextField","label":"Email","value":{"@path":"/email"},"@checks":[{"condition":{"@call":"email","args":{"value":{"@path":"/email"}}},"message":"Invalid email"}]},
                  {"id":"nickname_input","component":"TextField","label":"Nickname","value":"al","@checks":[{"condition":{"@path":"/nicknameWarning"}}]},
                  {"id":"phone_input","component":"TextField","label":"Phone","value":"","@checks":[{"condition":{"@path":"/phoneInfo"}}]}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            RenderedNodeSnapshot? email = await handle.FindNodeAsync("email_input", cancellationToken: ct).ConfigureAwait(false);
            RenderedNodeSnapshot? nickname = await handle.FindNodeAsync("nickname_input", cancellationToken: ct).ConfigureAwait(false);
            RenderedNodeSnapshot? phone = await handle.FindNodeAsync("phone_input", cancellationToken: ct).ConfigureAwait(false);

            Assert.NotNull(email);
            Assert.True(email.Accessibility.IsInvalid);
            Assert.NotNull(nickname);
            Assert.False(nickname.Accessibility.IsInvalid);
            Assert.NotNull(phone);
            Assert.False(phone.Accessibility.IsInvalid);
        }
    }

    private static async Task AccessibilityImplicitAndExplicitAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("a11y");
        string create = $$$$$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{{{{sid}}}}}}",
                "catalogId": "{{{{{{BasicCatalogV1}}}}}}",
                "components": [
                  {"id":"root","component":"Column","children":["implicit_btn","explicit_btn","live_banner","hidden_note"]},
                  {"id":"implicit_btn","component":"Button","child":"implicit_label","action":{"event":{"name":"save"}}},
                  {"id":"implicit_label","component":"Text","text":"Save Changes"},
                  {"id":"explicit_btn","component":"Button","child":"explicit_label","action":{"event":{"name":"close"}},"@accessibility":{"label":"Close Dialog","description":"Discards edits"}},
                  {"id":"explicit_label","component":"Text","text":"X"},
                  {"id":"live_banner","component":"Text","text":"Sync complete","@accessibility":{"live":"polite"}},
                  {"id":"hidden_note","component":"Text","text":"Debug note","@accessibility":{"hidden":true}}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            RenderedNodeSnapshot? implicitBtn = await handle.FindNodeAsync("implicit_btn", cancellationToken: ct).ConfigureAwait(false);
            RenderedNodeSnapshot? explicitBtn = await handle.FindNodeAsync("explicit_btn", cancellationToken: ct).ConfigureAwait(false);
            RenderedNodeSnapshot? liveBanner = await handle.FindNodeAsync("live_banner", cancellationToken: ct).ConfigureAwait(false);
            RenderedNodeSnapshot? hiddenNote = await handle.FindNodeAsync("hidden_note", cancellationToken: ct).ConfigureAwait(false);

            Assert.NotNull(implicitBtn);
            Assert.Equal("Save Changes", implicitBtn.Accessibility.Label);
            Assert.NotNull(explicitBtn);
            Assert.Equal("Close Dialog", explicitBtn.Accessibility.Label);
            Assert.Equal("Discards edits", explicitBtn.Accessibility.Description);
            Assert.NotNull(liveBanner);
            Assert.Equal("polite", liveBanner.Accessibility.Live);
            Assert.NotNull(hiddenNote);
            Assert.True(hiddenNote.Accessibility.IsHidden);
        }
    }

    private static async Task V10ThemePermissiveModeAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("theme-permissive");
        string create = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{sid}}",
                "catalogId": "{{BasicCatalogV1}}",
                "theme": {"primaryColor":"#FF00AA"},
                "components": [
                  {"id":"root","component":"Card","child":"body_text"},
                  {"id":"body_text","component":"Text","text":"Theme Independent v1.0"}
                ]
              }
            }
            """;

        RendererDriverOptions permissive = new()
        {
            SurfaceId = sid,
            SurfaceManagerOptions = new SurfaceManagerOptions { StrictMode = false },
        };
        IRenderedSurfaceHandle handle = await driver.MountAsync([create], permissive, ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            Assert.Empty(handle.Errors);
            Assert.NotNull(handle.Surface);
            Assert.Null(handle.Surface.Theme);
            Assert.Equal("Theme Independent v1.0", (await handle.FindNodeAsync("body_text", cancellationToken: ct).ConfigureAwait(false))?.Text);
        }
    }

    private static async Task TabsAndModalAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("tabs-modal");
        string create = $$$$$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{{{{{sid}}}}}}",
                "catalogId": "{{{{{{BasicCatalogV1}}}}}}",
                "components": [
                  {"id":"root","component":"Column","children":["tabs","modal"]},
                  {"id":"tabs","component":"Tabs","tabs":[{"title":"First","child":"tab1"},{"title":"Second","child":"tab2"}]},
                  {"id":"tab1","component":"Text","text":"Tab One Body"},
                  {"id":"tab2","component":"Text","text":"Tab Two Body"},
                  {"id":"modal","component":"Modal","trigger":"open_btn","content":"modal_body"},
                  {"id":"open_btn","component":"Button","child":"open_label","action":{"event":{"name":"open_modal"}}},
                  {"id":"open_label","component":"Text","text":"Open"},
                  {"id":"modal_body","component":"Text","text":"Modal Body"}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            await handle.SelectTabAsync("tabs", 1, cancellationToken: ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            string afterTab = string.Join(" ", await handle.GetVisibleTextsAsync(ct).ConfigureAwait(false));
            Assert.Contains("Tab Two Body", afterTab, StringComparison.Ordinal);

            Assert.False(await handle.IsModalOpenAsync("modal", ct).ConfigureAwait(false));
            await handle.ClickAsync("open_btn", cancellationToken: ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            Assert.True(await handle.IsModalOpenAsync("modal", ct).ConfigureAwait(false));
        }
    }

    private static async Task DeleteSurfaceAsync(IA2UiRendererTestDriver driver, CancellationToken ct)
    {
        string sid = NewSurfaceId("delete-surface");
        string create = $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "{{sid}}",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  {"id":"root","component":"Text","text":"Active"}
                ]
              }
            }
            """;

        IRenderedSurfaceHandle handle = await driver.MountAsync([create], cancellationToken: ct).ConfigureAwait(false);
        await using (handle.ConfigureAwait(false))
        {
            await handle.RefreshAsync(ct).ConfigureAwait(false);
            Assert.NotNull(handle.Surface);

            string deleteMsg = $$$"""{"version":"1.0","deleteSurface":{"surfaceId":"{{{sid}}}"}}""";
            await handle.ProcessMessagesAsync([deleteMsg], ct).ConfigureAwait(false);
            await handle.RefreshAsync(ct).ConfigureAwait(false);

            Assert.Null(handle.Surface);
            Assert.Null(handle.SurfaceManager.GetSurface(sid));
        }
    }
}
