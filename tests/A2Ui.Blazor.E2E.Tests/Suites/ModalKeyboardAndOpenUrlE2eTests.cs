using System.Collections.Concurrent;
using System.Text.Json;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Drivers;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Suites;

/// <summary>
/// End-to-end Playwright verification of <c>Modal</c> top-layer focus trapping and Escape sync,
/// <c>Tabs</c> roving keyboard focus, <c>ChoicePicker</c> keyboard radio selection, and
/// <c>openUrl</c> scheme enforcement.
/// </summary>
[Collection("PlaywrightE2E")]
[Trait("Category", "E2E")]
public sealed class ModalKeyboardAndOpenUrlE2eTests(
    BlazorGalleryWebFactory factory,
    PlaywrightHostFixture browserFixture
)
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    private readonly BlazorGalleryWebFactory _factory = factory;
    private readonly PlaywrightHostFixture _browserFixture = browserFixture;

    [Fact]
    public async Task Modal_ShowModalTopLayer_FocusTrap_AndEscapeSyncsStateAsync()
    {
        string surfaceId = NewSurfaceId("modal-kbd");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Modal", "trigger": "openBtn", "content": "modalBody" },
              {
                "id": "openBtn",
                "component": "Button",
                "child": "openLabel",
                "action": { "event": { "name": "noop", "context": {} } }
              },
              { "id": "openLabel", "component": "Text", "text": "Open dialog" },
              { "id": "modalBody", "component": "Column", "children": ["modalText", "modalInput"] },
              { "id": "modalText", "component": "Text", "text": "Dialog body content" },
              {
                "id": "modalInput",
                "component": "TextField",
                "label": "Notes",
                "variant": "shortText",
                "value": { "@path": "/modal/notes" }
              }
            ]
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.Modal_ShowModalTopLayer_FocusTrap_AndEscapeSyncsStateAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, """{ "modal": { "notes": "" } }""")
            .ConfigureAwait(true);
        try
        {
            ILocator trigger = scope.Page.Locator("[data-a2ui-id='openBtn'] button").First;
            ILocator dialog = scope.Page.Locator("[data-a2ui-id='root'] dialog.a2ui-modal").First;

            Assert.False(await dialog.EvaluateAsync<bool>("el => Boolean(el.open)").ConfigureAwait(true));

            await trigger.ClickAsync().ConfigureAwait(true);
            await WaitForDialogOpenStateAsync(scope.Page, expectedOpen: true).ConfigureAwait(true);

            Assert.True(await dialog.EvaluateAsync<bool>("el => Boolean(el.open)").ConfigureAwait(true));
            Assert.True(await dialog.EvaluateAsync<bool>("el => el.matches(':modal')").ConfigureAwait(true));

            bool sawCloseButton = false;
            bool sawModalInput = false;
            for (int i = 0; i < 5; i++)
            {
                await scope.Page.Keyboard.PressAsync("Tab").ConfigureAwait(true);
                bool focusAllowed = await dialog
                    .EvaluateAsync<bool>("el => el.contains(document.activeElement) || document.activeElement === document.body")
                    .ConfigureAwait(true);
                Assert.True(focusAllowed, $"Focus escaped <dialog> into inert page content after Tab press #{i + 1}.");

                string? activeClass = await scope.Page
                    .EvaluateAsync<string?>("() => document.activeElement ? (document.activeElement.className || '') : null")
                    .ConfigureAwait(true);
                if (activeClass?.Contains("a2ui-modal-close", StringComparison.Ordinal) == true)
                {
                    sawCloseButton = true;
                }
                else if (activeClass?.Contains("a2ui-textfield", StringComparison.Ordinal) == true)
                {
                    sawModalInput = true;
                }
            }

            Assert.True(sawCloseButton, "Expected Tab cycling inside <dialog> to focus .a2ui-modal-close.");
            Assert.True(sawModalInput, "Expected Tab cycling inside <dialog> to focus the modal input.");

            await scope.Page.Keyboard.PressAsync("Escape").ConfigureAwait(true);
            await WaitForDialogOpenStateAsync(scope.Page, expectedOpen: false).ConfigureAwait(true);
            Assert.False(await dialog.EvaluateAsync<bool>("el => Boolean(el.open)").ConfigureAwait(true));

            // Re-open via trigger to verify C# _isOpen was reset by @oncancel/@onclose.
            await trigger.ClickAsync().ConfigureAwait(true);
            await WaitForDialogOpenStateAsync(scope.Page, expectedOpen: true).ConfigureAwait(true);
            Assert.True(await dialog.EvaluateAsync<bool>("el => Boolean(el.open)").ConfigureAwait(true));
            Assert.True(await dialog.EvaluateAsync<bool>("el => el.matches(':modal')").ConfigureAwait(true));

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Fact]
    public async Task Tabs_KeyboardRovingFocus_ArrowKeysHomeAndEndAsync()
    {
        string surfaceId = NewSurfaceId("tabs-kbd");
        const string ComponentsJson = """
            [
              {
                "id": "root",
                "component": "Tabs",
                "tabs": [
                  { "title": "Overview", "child": "tab0" },
                  { "title": "Details", "child": "tab1" },
                  { "title": "Settings", "child": "tab2" }
                ]
              },
              { "id": "tab0", "component": "Text", "text": "Overview panel body" },
              { "id": "tab1", "component": "Text", "text": "Details panel body" },
              { "id": "tab2", "component": "Text", "text": "Settings panel body" }
            ]
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.Tabs_KeyboardRovingFocus_ArrowKeysHomeAndEndAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson)
            .ConfigureAwait(true);
        try
        {
            ILocator tab0 = scope.Page.Locator("[data-a2ui-id='root'] [role='tab']").Nth(0);
            await tab0.FocusAsync().ConfigureAwait(true);
            await WaitForSelectedAndFocusedTabAsync(scope.Page, expectedIndex: 0).ConfigureAwait(true);

            await scope.Page.Keyboard.PressAsync("ArrowRight").ConfigureAwait(true);
            await WaitForSelectedAndFocusedTabAsync(scope.Page, expectedIndex: 1).ConfigureAwait(true);

            await scope.Page.Keyboard.PressAsync("End").ConfigureAwait(true);
            await WaitForSelectedAndFocusedTabAsync(scope.Page, expectedIndex: 2).ConfigureAwait(true);

            await scope.Page.Keyboard.PressAsync("Home").ConfigureAwait(true);
            await WaitForSelectedAndFocusedTabAsync(scope.Page, expectedIndex: 0).ConfigureAwait(true);

            await scope.Page.Keyboard.PressAsync("ArrowLeft").ConfigureAwait(true);
            await WaitForSelectedAndFocusedTabAsync(scope.Page, expectedIndex: 2).ConfigureAwait(true);

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Fact]
    public async Task ChoicePicker_MutuallyExclusiveRadio_KeyboardUpdatesDataModelAsync()
    {
        string surfaceId = NewSurfaceId("choice-kbd");
        const string ComponentsJson = """
            [
              {
                "id": "planPicker",
                "component": "ChoicePicker",
                "label": "Subscription plan",
                "variant": "mutuallyExclusive",
                "options": [
                  { "label": "Free", "value": "free" },
                  { "label": "Pro", "value": "pro" },
                  { "label": "Enterprise", "value": "enterprise" }
                ],
                "value": { "@path": "/selection/plan" }
              }
            ]
            """;
        const string DataModelJson = """{ "selection": { "plan": ["free"] } }""";

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.ChoicePicker_MutuallyExclusiveRadio_KeyboardUpdatesDataModelAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, DataModelJson)
            .ConfigureAwait(true);
        try
        {
            ILocator radios = scope.Page.Locator("[data-a2ui-id='planPicker'] input[type='radio']");
            await radios.Nth(0).FocusAsync().ConfigureAwait(true);
            await scope.Page.Keyboard.PressAsync("ArrowDown").ConfigureAwait(true);

            await scope.Page.WaitForFunctionAsync(
                "() => { const el = document.querySelector(\"[data-a2ui-id='planPicker'] input[type='radio'][value='pro']\"); return Boolean(el && el.checked); }"
            ).ConfigureAwait(true);

            string[] planAfterArrow = await WaitForDataModelSelectionAsync(
                scope.Page,
                session,
                "/selection/plan",
                "pro"
            ).ConfigureAwait(true);
            Assert.Equal(["pro"], planAfterArrow);

            await radios.Nth(2).FocusAsync().ConfigureAwait(true);
            await scope.Page.Keyboard.PressAsync("Space").ConfigureAwait(true);

            await scope.Page.WaitForFunctionAsync(
                "() => { const el = document.querySelector(\"[data-a2ui-id='planPicker'] input[type='radio'][value='enterprise']\"); return Boolean(el && el.checked); }"
            ).ConfigureAwait(true);

            string[] planAfterSpace = await WaitForDataModelSelectionAsync(
                scope.Page,
                session,
                "/selection/plan",
                "enterprise"
            ).ConfigureAwait(true);
            Assert.Equal(["enterprise"], planAfterSpace);

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Fact]
    public async Task OpenUrl_SafeUrlOpensPopup_AndDisallowedSchemeIsBlockedAsync()
    {
        string surfaceId = NewSurfaceId("open-url");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Column", "children": ["openSafeBtn", "openBlockedBtn"] },
              {
                "id": "openSafeBtn",
                "component": "Button",
                "child": "openSafeLabel",
                "action": {
                  "functionCall": {
                    "@call": "openUrl",
                    "args": { "url": "https://example.com/" }
                  }
                }
              },
              { "id": "openSafeLabel", "component": "Text", "text": "Open safe URL" },
              {
                "id": "openBlockedBtn",
                "component": "Button",
                "child": "openBlockedLabel",
                "action": {
                  "functionCall": {
                    "@call": "openUrl",
                    "args": { "url": "javascript:alert(1)" }
                  }
                }
              },
              { "id": "openBlockedLabel", "component": "Text", "text": "Open blocked URL" }
            ]
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.OpenUrl_SafeUrlOpensPopup_AndDisallowedSchemeIsBlockedAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await scope.Context.RouteAsync(
            "https://example.com/**",
            route => route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "text/html",
                Body = "<!DOCTYPE html><html lang=\"en\"><head><title>Stub</title></head><body>ok</body></html>",
            })
        ).ConfigureAwait(true);

        ConcurrentQueue<string> pageErrors = new();
        scope.Page.PageError += (_, error) => pageErrors.Enqueue(error);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson)
            .ConfigureAwait(true);
        try
        {
            ILocator safeButton = scope.Page.Locator("[data-a2ui-id='openSafeBtn'] button").First;
            IPage popup = await scope.Page.RunAndWaitForPopupAsync(
                async () => await safeButton.ClickAsync().ConfigureAwait(false)
            ).ConfigureAwait(true);

            await popup.WaitForLoadStateAsync(LoadState.DOMContentLoaded).ConfigureAwait(true);
            Assert.StartsWith("https://example.com/", popup.Url, StringComparison.OrdinalIgnoreCase);
            await popup.CloseAsync().ConfigureAwait(true);

            int blockedPopupCount = 0;
            void OnPopup(object? _, IPage __) => Interlocked.Increment(ref blockedPopupCount);
            scope.Context.Page += OnPopup;
            try
            {
                int errorsBefore = session.Errors.Count;
                ILocator blockedButton = scope.Page.Locator("[data-a2ui-id='openBlockedBtn'] button").First;
                await blockedButton.ClickAsync().ConfigureAwait(true);

                // Wait until the server-side ActionDispatcher reports the rejected scheme error.
                await WaitForErrorCountAboveAsync(scope.Page, session, errorsBefore).ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);
            }
            finally
            {
                scope.Context.Page -= OnPopup;
            }

            Assert.Equal(0, Volatile.Read(ref blockedPopupCount));
            Assert.Empty(pageErrors);

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    private async Task<E2eHarnessSession> MountHarnessAsync(
        PlaywrightPageScope scope,
        string surfaceId,
        string componentsJson,
        string dataModelJson = "{}"
    )
    {
        string sessionId = Guid.NewGuid().ToString("N");
        string envelope = CreateSurfaceEnvelope(surfaceId, componentsJson, dataModelJson);

        SurfaceManager surfaceManager = new();
        E2eHarnessSession session = new(sessionId, surfaceManager, surfaceId);
        session.ProcessPayloads([envelope]);
        this._factory.HarnessStore.Register(session);

        try
        {
            string url = new Uri(this._factory.ServerAddress, $"test-harness/{sessionId}").ToString();
            await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                .ConfigureAwait(false);

            await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                .ConfigureAwait(false);

            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(false);
            return session;
        }
        catch
        {
            this._factory.HarnessStore.Remove(sessionId);
            throw;
        }
    }

    private static Task<IJSHandle> WaitForDialogOpenStateAsync(IPage page, bool expectedOpen) =>
        page.WaitForFunctionAsync(
            "expected => { const d = document.querySelector(\"[data-a2ui-id='root'] dialog.a2ui-modal\"); return Boolean(d && d.open === expected); }",
            expectedOpen
        );

    private static Task<IJSHandle> WaitForSelectedAndFocusedTabAsync(IPage page, int expectedIndex) =>
        page.WaitForFunctionAsync(
            """
            idx => {
                const tabs = document.querySelectorAll("[data-a2ui-id='root'] [role='tab']");
                const tab = tabs[idx];
                return Boolean(tab && tab.getAttribute('aria-selected') === 'true' && document.activeElement === tab);
            }
            """,
            expectedIndex
        );

    private static async Task<string[]> WaitForDataModelSelectionAsync(
        IPage page,
        E2eHarnessSession session,
        string path,
        string expectedValue
    )
    {
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(10));
        while (true)
        {
            Surface? surface = session.CurrentSurface;
            if (surface is not null)
            {
                string[] values = ReadStringArray(surface.DataModel.ResolveJsonElement(DynamicValue.FromPath(path)));
                if (values.Length == 1 && string.Equals(values[0], expectedValue, StringComparison.Ordinal))
                {
                    return values;
                }
            }

            cts.Token.ThrowIfCancellationRequested();
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(page).ConfigureAwait(false);
        }
    }

    private static async Task WaitForErrorCountAboveAsync(
        IPage page,
        E2eHarnessSession session,
        int baselineCount
    )
    {
        using CancellationTokenSource cts = new(TimeSpan.FromSeconds(10));
        while (session.Errors.Count <= baselineCount)
        {
            cts.Token.ThrowIfCancellationRequested();
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(page).ConfigureAwait(false);
        }
    }

    private static string[] ReadStringArray(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.Array } array)
        {
            return [];
        }

        List<string> items = [];
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } text)
            {
                items.Add(text);
            }
        }

        return [.. items];
    }

    private static string NewSurfaceId(string slug) => $"{slug}-{Guid.NewGuid():N}";

    private static string CreateSurfaceEnvelope(string surfaceId, string componentsJson, string dataModelJson) =>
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
}
