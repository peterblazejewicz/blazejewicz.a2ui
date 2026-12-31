using System.Globalization;
using System.Text.Json;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Drivers;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Suites;

/// <summary>
/// End-to-end Playwright verification across InteractiveServer, InteractiveWebAssembly, and InteractiveAuto
/// render modes, including SignalR rapid-typing caret preservation and slider two-way binding.
/// </summary>
[Collection("PlaywrightE2E")]
[Trait("Category", "E2E")]
public sealed class RenderModeAndHydrationE2eTests(
    BlazorGalleryWebFactory factory,
    PlaywrightHostFixture browserFixture
)
{
    private readonly BlazorGalleryWebFactory _factory = factory;
    private readonly PlaywrightHostFixture _browserFixture = browserFixture;

    [Theory]
    [InlineData("/server")]
    [InlineData("/wasm")]
    [InlineData("/auto")]
    public async Task Gallery_RenderMode_HydratesAndSwitchesExamplesWithoutErrorsAsync(string route)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(route);

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"gallery-{route.TrimStart('/')}")
            .ConfigureAwait(true);
        await using (scope.ConfigureAwait(true))
        {
            List<string> pageErrors = [];
            List<string> consoleErrors = [];
            scope.Page.PageError += (_, error) => pageErrors.Add(error);
            scope.Page.Console += (_, message) =>
            {
                if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
                {
                    consoleErrors.Add(message.Text);
                }
            };

            string url = new Uri(this._factory.ServerAddress, route.TrimStart('/')).ToString();
            await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                .ConfigureAwait(true);

            ILocator interactiveSurface = scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']");
            await interactiveSurface
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
                .ConfigureAwait(true);

            ILocator exampleButtons = scope.Page.Locator(".gallery-example-list button:not([data-example])");
            int exampleCount = await exampleButtons.CountAsync().ConfigureAwait(true);
            Assert.True(exampleCount >= 2, $"Expected at least 2 golden example buttons on '{route}', found {exampleCount}.");

            ILocator headerTitle = scope.Page.Locator(".gallery-preview-header h2").First;
            await headerTitle
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15_000 })
                .ConfigureAwait(true);
            string initialTitle = (await headerTitle.InnerTextAsync().ConfigureAwait(true)).Trim();

            int targetIndex = 1;
            for (int i = 0; i < exampleCount; i++)
            {
                string candidateTitle = (await exampleButtons.Nth(i).Locator(".example-title").InnerTextAsync().ConfigureAwait(true)).Trim();
                if (!string.Equals(candidateTitle, initialTitle, StringComparison.Ordinal))
                {
                    targetIndex = i;
                    break;
                }
            }

            await exampleButtons.Nth(targetIndex).ClickAsync().ConfigureAwait(true);

            await scope.Page.WaitForFunctionAsync(
                "prevTitle => { const h2 = document.querySelector('.gallery-preview-header h2'); return Boolean(h2 && h2.textContent && h2.textContent.trim() !== prevTitle); }",
                initialTitle,
                new PageWaitForFunctionOptions { Timeout = 15_000 }
            ).ConfigureAwait(true);

            await interactiveSurface
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                .ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            int renderedNodeCount = await scope.Page.Locator(".a2ui-surface [data-a2ui-id]").CountAsync().ConfigureAwait(true);
            Assert.True(renderedNodeCount > 0, $"Expected a non-empty [data-a2ui-id] tree after switching examples on '{route}'.");

            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);

            scope.MarkPassed();
        }
    }

    [Fact]
    public async Task SignalR_RapidTypingAndSliderUpdates_PreserveCaretAndSyncDataModelAsync()
    {
        const string SurfaceId = "caret-typing-e2e";
        string[] payloads =
        [
            """{"version":"1.0","createSurface":{"surfaceId":"caret-typing-e2e","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json","sendDataModel":true}}""",
            """{"version":"1.0","updateComponents":{"surfaceId":"caret-typing-e2e","components":[{"id":"root","component":"Column","children":["nameField","nameEcho","volumeSlider","volumeEcho"]},{"id":"nameField","component":"TextField","label":"Name","value":{"@path":"/name"}},{"id":"nameEcho","component":"Text","text":{"@path":"/name"}},{"id":"volumeSlider","component":"Slider","label":"Volume","value":{"@path":"/volume"},"min":0,"max":100,"steps":100},{"id":"volumeEcho","component":"Text","text":{"@path":"/volume"}}]}}""",
            """{"version":"1.0","updateDataModel":{"surfaceId":"caret-typing-e2e","value":{"name":"","volume":10}}}""",
        ];

        string sessionId = Guid.NewGuid().ToString("N");
        SurfaceManager surfaceManager = new();
        E2eHarnessSession session = new(sessionId, surfaceManager, SurfaceId);
        session.ProcessPayloads(payloads);
        this._factory.HarnessStore.Register(session);

        try
        {
            PlaywrightPageScope scope = await this._browserFixture
                .OpenPageAsync("signalr-rapid-typing-caret")
                .ConfigureAwait(true);
            await using (scope.ConfigureAwait(true))
            {
                string url = new Uri(this._factory.ServerAddress, $"test-harness/{sessionId}").ToString();
                await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                    .ConfigureAwait(true);

                await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                    .ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

                ILocator nameInput = scope.Page.Locator("[data-a2ui-id='nameField'] input.a2ui-textfield").First;
                await nameInput.ClickAsync().ConfigureAwait(true);
                await scope.Page.Keyboard.TypeAsync("HelloWorld").ConfigureAwait(true);

                await scope.Page.WaitForFunctionAsync(
                    "expected => { const el = document.querySelector(\"[data-a2ui-id='nameEcho'] .a2ui-text\"); return Boolean(el && (el.textContent || '').trim() === expected); }",
                    "HelloWorld",
                    new PageWaitForFunctionOptions { Timeout = 10_000 }
                ).ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

                string valueAfterInitialTyping = await nameInput.InputValueAsync().ConfigureAwait(true);
                int caretAfterInitialTyping = await nameInput.EvaluateAsync<int>("el => el.selectionStart ?? -1").ConfigureAwait(true);
                Assert.Equal("HelloWorld", valueAfterInitialTyping);
                Assert.Equal("HelloWorld".Length, caretAfterInitialTyping);

                for (int i = 0; i < 5; i++)
                {
                    await scope.Page.Keyboard.PressAsync("ArrowLeft").ConfigureAwait(true);
                }

                int caretBeforeInsert = await nameInput.EvaluateAsync<int>("el => el.selectionStart ?? -1").ConfigureAwait(true);
                Assert.Equal(5, caretBeforeInsert);

                await scope.Page.Keyboard.TypeAsync("-Mid").ConfigureAwait(true);

                await scope.Page.WaitForFunctionAsync(
                    "expected => { const el = document.querySelector(\"[data-a2ui-id='nameEcho'] .a2ui-text\"); return Boolean(el && (el.textContent || '').trim() === expected); }",
                    "Hello-MidWorld",
                    new PageWaitForFunctionOptions { Timeout = 10_000 }
                ).ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

                string valueAfterInsert = await nameInput.InputValueAsync().ConfigureAwait(true);
                int caretAfterInsert = await nameInput.EvaluateAsync<int>("el => el.selectionStart ?? -1").ConfigureAwait(true);
                Assert.Equal("Hello-MidWorld", valueAfterInsert);
                Assert.Equal(9, caretAfterInsert);

                Surface? surface = session.CurrentSurface;
                Assert.NotNull(surface);
                Assert.Equal("Hello-MidWorld", surface.DataModel.Resolve(new DynamicValue.PathValue("/name")));

                ILocator slider = scope.Page.Locator("[data-a2ui-id='volumeSlider'] input[type='range']").First;
                foreach (int targetValue in (int[])[20, 45, 73])
                {
                    await slider.FillAsync(targetValue.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(true);
                }

                await scope.Page.WaitForFunctionAsync(
                    "expected => { const el = document.querySelector(\"[data-a2ui-id='volumeEcho'] .a2ui-text\"); return Boolean(el && (el.textContent || '').trim() === expected); }",
                    "73",
                    new PageWaitForFunctionOptions { Timeout = 10_000 }
                ).ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

                JsonElement? volumeElement = surface.DataModel.ResolveJsonElement(new DynamicValue.PathValue("/volume"));
                Assert.True(volumeElement is { ValueKind: JsonValueKind.Number });
                Assert.Equal(73d, volumeElement.Value.GetDouble());

                scope.MarkPassed();
            }
        }
        finally
        {
            this._factory.HarnessStore.Remove(sessionId);
        }
    }

    [Fact]
    public async Task SignalR_ExternalUpdateDataModel_ResetsFocusedTextFieldToPreFocusValueAsync()
    {
        const string SurfaceId = "e2e-external-reset";
        string sessionId = Guid.NewGuid().ToString("N");

        string[] payloads =
        [
            $$$$"""{"version":"1.0","createSurface":{"surfaceId":"{{{{SurfaceId}}}}","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""",
            $$$$"""{"version":"1.0","updateDataModel":{"surfaceId":"{{{{SurfaceId}}}}","path":"/","value":{"name":"initial"}}}""",
            $$$$"""{"version":"1.0","updateComponents":{"surfaceId":"{{{{SurfaceId}}}}","components":[{"id":"root","component":"Column","children":["nameField","nameEcho"]},{"id":"nameField","component":"TextField","label":"Name","value":{"@path":"/name"}},{"id":"nameEcho","component":"Text","text":{"@path":"/name"}}]}}""",
        ];

        SurfaceManager surfaceManager = new();
        E2eHarnessSession session = new(sessionId, surfaceManager, SurfaceId);
        session.ProcessPayloads(payloads);
        this._factory.HarnessStore.Register(session);

        try
        {
            PlaywrightPageScope scope = await this._browserFixture
                .OpenPageAsync("signalr-external-reset-focused")
                .ConfigureAwait(true);
            await using (scope.ConfigureAwait(true))
            {
                string url = new Uri(this._factory.ServerAddress, $"test-harness/{sessionId}").ToString();
                await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                    .ConfigureAwait(true);

                await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                    .ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

                ILocator nameInput = scope.Page.Locator("[data-a2ui-id='nameField'] input").First;
                Assert.Equal("initial", await nameInput.InputValueAsync().ConfigureAwait(true));

                await nameInput.ClickAsync().ConfigureAwait(true);
                await scope.Page.Keyboard.PressAsync("End").ConfigureAwait(true);
                await scope.Page.Keyboard.TypeAsync("!").ConfigureAwait(true);

                await scope.Page.WaitForFunctionAsync(
                    "expected => { const el = document.querySelector(\"[data-a2ui-id='nameEcho'] .a2ui-text\"); return Boolean(el && (el.textContent || '').trim() === expected); }",
                    "initial!",
                    new PageWaitForFunctionOptions { Timeout = 10_000 }
                ).ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);
                Assert.Equal("initial!", await nameInput.InputValueAsync().ConfigureAwait(true));

                bool stillFocused = await nameInput
                    .EvaluateAsync<bool>("el => document.activeElement === el")
                    .ConfigureAwait(true);
                Assert.True(stillFocused, "Expected TextField to remain focused before external reset.");

                await session.ProcessPayloadsOnCircuitAsync(
                    [$$$"""{"version":"1.0","updateDataModel":{"surfaceId":"{{{SurfaceId}}}","path":"/name","value":"initial"}}"""]
                ).ConfigureAwait(true);
                await scope.Page.WaitForFunctionAsync(
                    "expected => { const el = document.querySelector(\"[data-a2ui-id='nameEcho'] .a2ui-text\"); return Boolean(el && (el.textContent || '').trim() === expected); }",
                    "initial",
                    new PageWaitForFunctionOptions { Timeout = 10_000 }
                ).ConfigureAwait(true);
                await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

                Assert.Equal("initial", await nameInput.InputValueAsync().ConfigureAwait(true));
                Assert.Equal("initial", session.CurrentSurface?.DataModel.Resolve(new DynamicValue.PathValue("/name")));

                scope.MarkPassed();
            }
        }
        finally
        {
            this._factory.HarnessStore.Remove(sessionId);
        }
    }

    [Theory]
    [InlineData("/server")]
    [InlineData("/wasm")]
    [InlineData("/auto")]
    public async Task Gallery_LightDarkToggle_SwitchesThemeAndResetsToLightOnNavigationAndReloadAsync(string route)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(route);

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"gallery-theme-{route.TrimStart('/')}")
            .ConfigureAwait(true);
        await using (scope.ConfigureAwait(true))
        {
            List<string> pageErrors = [];
            List<string> consoleErrors = [];
            scope.Page.PageError += (_, error) => pageErrors.Add(error);
            scope.Page.Console += (_, message) =>
            {
                if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
                {
                    consoleErrors.Add(message.Text);
                }
            };

            string url = new Uri(this._factory.ServerAddress, route.TrimStart('/')).ToString();
            await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                .ConfigureAwait(true);

            await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
                .ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            ILocator toggle = scope.Page.Locator(".gallery-theme-toggle");
            Assert.Equal("light", await scope.Page.EvaluateAsync<string>("() => document.documentElement.getAttribute('data-a2ui-theme')").ConfigureAwait(true));
            Assert.Equal("light", await scope.Page.Locator(".gallery-shell").GetAttributeAsync("data-a2ui-theme").ConfigureAwait(true));
            Assert.Equal("false", await toggle.GetAttributeAsync("aria-pressed").ConfigureAwait(true));
            Assert.Equal("Dark mode", (await toggle.InnerTextAsync().ConfigureAwait(true)).Trim());

            string lightBodyBg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor").ConfigureAwait(true);
            string lightBodyFg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.body).color").ConfigureAwait(true);
            string lightFrameBg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.gallery-surface-frame')).backgroundColor").ConfigureAwait(true);
            string lightSurfaceFg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.a2ui-surface')).color").ConfigureAwait(true);

            await toggle.ClickAsync().ConfigureAwait(true);
            await scope.Page.WaitForFunctionAsync(
                "() => document.documentElement.getAttribute('data-a2ui-theme') === 'dark'",
                null,
                new PageWaitForFunctionOptions { Timeout = 10_000 }
            ).ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            Assert.Equal("true", await toggle.GetAttributeAsync("aria-pressed").ConfigureAwait(true));
            Assert.Equal("Light mode", (await toggle.InnerTextAsync().ConfigureAwait(true)).Trim());
            Assert.Equal("dark", await scope.Page.Locator(".gallery-shell").GetAttributeAsync("data-a2ui-theme").ConfigureAwait(true));

            string darkBodyBg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor").ConfigureAwait(true);
            string darkBodyFg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.body).color").ConfigureAwait(true);
            string darkFrameBg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.gallery-surface-frame')).backgroundColor").ConfigureAwait(true);
            string darkSurfaceFg = await scope.Page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.a2ui-surface')).color").ConfigureAwait(true);
            Assert.NotEqual(lightBodyBg, darkBodyBg);
            Assert.NotEqual(lightBodyFg, darkBodyFg);
            Assert.NotEqual(lightFrameBg, darkFrameBg);
            Assert.NotEqual(lightSurfaceFg, darkSurfaceFg);

            // Navigating to another render-mode route resets in-memory theme back to Light.
            string otherNav = string.Equals(route, "/wasm", StringComparison.OrdinalIgnoreCase) ? "/server" : "/wasm";
            await scope.Page.Locator($".gallery-nav a[href='{otherNav}']").ClickAsync().ConfigureAwait(true);
            await scope.Page.WaitForFunctionAsync(
                "expected => document.location.pathname === expected && document.documentElement.getAttribute('data-a2ui-theme') === 'light'",
                otherNav,
                new PageWaitForFunctionOptions { Timeout = 30_000 }
            ).ConfigureAwait(true);
            await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
                .ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);
            Assert.Equal("false", await toggle.GetAttributeAsync("aria-pressed").ConfigureAwait(true));

            // Toggling Dark and reloading also resets back to Light.
            await toggle.ClickAsync().ConfigureAwait(true);
            await scope.Page.WaitForFunctionAsync(
                "() => document.documentElement.getAttribute('data-a2ui-theme') === 'dark'",
                null,
                new PageWaitForFunctionOptions { Timeout = 10_000 }
            ).ConfigureAwait(true);
            await scope.Page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded }).ConfigureAwait(true);
            await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
                .ConfigureAwait(true);
            Assert.Equal("light", await scope.Page.EvaluateAsync<string>("() => document.documentElement.getAttribute('data-a2ui-theme')").ConfigureAwait(true));
            Assert.Equal("false", await toggle.GetAttributeAsync("aria-pressed").ConfigureAwait(true));

            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);

            scope.MarkPassed();
        }
    }
}
