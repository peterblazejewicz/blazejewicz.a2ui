using System.Diagnostics;
using System.Text.Json;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.TestHelpers;
using Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Wasm.E2E.Tests.Suites;

[Collection(WasmPlaywrightCollection.Name)]
[Trait("Category", "E2E")]
[Trait("Layer", "WasmHost")]
public sealed class BlazorWasmComposerHostE2eTests(WasmPlaywrightFixture fixture)
{
    // Measured 2,036,408 bytes + 10% headroom per REQ-SIZE-3.
    private const long CompressedBudgetBytes = 2_240_049;

    [Fact]
    public async Task BlazorWasmComposerHost_MeetsAcceptanceSecurityAndSizeBudgetAsync()
    {
        string wwwroot = EnsurePublishedBlazorWasmWwwroot();
        WasmStaticHostServer server = await WasmStaticHostServer.StartAsync(wwwroot, "/a2ui/blazor/").ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            IBrowserContext context = await fixture.Browser.NewContextAsync(
                new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 900 } }
            ).ConfigureAwait(true);
            await using (context.ConfigureAwait(true))
            {
                IPage page = await context.NewPageAsync().ConfigureAwait(true);
                var consoleErrors = new List<string>();
                var pageErrors = new List<string>();
                var cspViolations = new List<string>();
                long totalCompressedBytes = 0;
                int brotliResponses = 0;

                page.Console += (_, msg) =>
                {
                    if (msg.Type == "error")
                    {
                        consoleErrors.Add(msg.Text);
                    }
                };
                page.PageError += (_, err) => pageErrors.Add(err);
                await page.ExposeFunctionAsync("__reportCspViolation", (string detail) => cspViolations.Add(detail)).ConfigureAwait(true);
                await page.AddInitScriptAsync("""
                    document.addEventListener("securitypolicyviolation", (e) => {
                      window.__reportCspViolation(`${e.violatedDirective}: ${e.blockedURI}`);
                    });
                    """).ConfigureAwait(true);

                var pendingSizeTasks = new List<Task<long>>();
                bool composerCssRequested = false;
                bool sampleCatalogCssRequested = false;
                bool sampleCatalogCssOk = false;
                page.Response += (_, resp) =>
                {
                    if (!resp.Url.StartsWith($"{server.HostOrigin}/a2ui/blazor/", StringComparison.Ordinal))
                    {
                        return;
                    }

                    if (resp.Url.EndsWith("a2ui-composer.css", StringComparison.OrdinalIgnoreCase))
                    {
                        composerCssRequested = true;
                    }

                    if (resp.Url.EndsWith("sample-custom-catalog.css", StringComparison.OrdinalIgnoreCase))
                    {
                        sampleCatalogCssRequested = true;
                        sampleCatalogCssOk = resp.Ok;
                    }

                    if (resp.Headers.TryGetValue("content-encoding", out string? enc) && enc.Contains("br", StringComparison.OrdinalIgnoreCase))
                    {
                        Interlocked.Increment(ref brotliResponses);
                    }

                    pendingSizeTasks.Add(GetResponseBodySizeAsync(resp));
                };

                await page.GotoAsync(server.HarnessUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);
                Assert.False(composerCssRequested, "Default fluent2 preset must not fetch a2ui-composer.css.");
                Assert.False(sampleCatalogCssRequested, "Default host must not fetch sample-custom-catalog.css without ?catalog=sample.");
                await Assertions.Expect(page.FrameLocator("#renderer").Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "fluent2").ConfigureAwait(true);

                long[] sizes = await Task.WhenAll(pendingSizeTasks).ConfigureAwait(true);
                totalCompressedBytes = sizes.Sum();
                Console.WriteLine($"[WASM SIZE] Blazor WASM first-load compressed bytes: {totalCompressedBytes:N0} (Brotli responses: {brotliResponses})");

                Assert.True(brotliResponses > 0, "Expected at least one Brotli-encoded response from static host.");
                Assert.True(totalCompressedBytes is > 0 and < CompressedBudgetBytes,
                    $"Expected Blazor WASM compressed first-load bytes between 1 and {CompressedBudgetBytes:N0}, got {totalCompressedBytes:N0}.");

                // 1. Handshake & discovery
                JsonElement ready = await GetLastMessageByTypeAsync(page, ComposerMessageTypes.RendererReady).ConfigureAwait(true);
                Assert.True(ready.GetProperty("supportsRenderId").GetBoolean());
                Assert.True(ready.GetProperty("supportsHighlight").GetBoolean());

                await SendToRendererAsync(page, """{"type":"GET_CATALOG"}""").ConfigureAwait(true);
                JsonElement catalog = await WaitForMessageTypeAsync(page, ComposerMessageTypes.A2UiCatalog, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                Assert.True(catalog.GetProperty("payload").TryGetProperty("catalogId", out _));

                await SendToRendererAsync(page, """{"type":"GET_DEMOS"}""").ConfigureAwait(true);
                JsonElement demos = await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                JsonElement demosPayload = demos.GetProperty("payload");
                Assert.Equal(5, demosPayload.GetArrayLength());
                string[] demoNames = [.. demosPayload.EnumerateArray().Select(d => d.GetProperty("name").GetString()!)];
                foreach (string expectedName in new[] { "Interactive Button", "Profile Form", "Validated Signup Form", "Tabs, List & Modal", "Media & Icons Showcase" })
                {
                    Assert.Contains(expectedName, demoNames);
                }

                await SendToRendererAsync(page, """{"type":"GET_COMPONENT_USAGES"}""").ConfigureAwait(true);
                JsonElement usages = await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                JsonElement usagesPayload = usages.GetProperty("payload");
                Assert.Equal(BasicCatalogSchemaLoader.ComponentNames.Count, usagesPayload.EnumerateObject().Count());
                Assert.False(usagesPayload.TryGetProperty("MetricCard", out _), "Default catalog must not advertise MetricCard.");
                Assert.False(usagesPayload.TryGetProperty("RatingBar", out _), "Default catalog must not advertise RatingBar.");
                foreach (string component in BasicCatalogSchemaLoader.ComponentNames)
                {
                    Assert.True(usagesPayload.TryGetProperty(component, out _), $"Missing component usage '{component}' in COMPONENT_USAGES.");
                }

                // 2. Render all 18 Basic Catalog components -> RENDER_SUCCESS + SURFACE_RESIZE(contentReady: true)
                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, ComposerE2ePayloads.BuildAll18ComponentsRenderJson("all18")).ConfigureAwait(true);
                JsonElement renderOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
                Assert.Equal("all18", renderOk.GetProperty("renderId").GetString());
                JsonElement resize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(resize.GetProperty("payload").GetProperty("contentReady").GetBoolean());
                Assert.True(resize.GetProperty("payload").GetProperty("height").GetInt32() > 32);

                // Screenshot verification (non-empty PNG).
                byte[] png = await page.FrameLocator("#renderer").Locator("body").ScreenshotAsync().ConfigureAwait(true);
                Assert.True(png.Length > 1000, $"Expected rendered PNG > 1000 bytes, got {png.Length}.");

                // 3. Typing + clicking sends exactly ONE SEND_TO_SERVER; host edit updates input.
                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, ComposerE2ePayloads.BuildInteractiveFormJson("form-e2e")).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);

                IFrameLocator frame = page.FrameLocator("#renderer");
                ILocator input = frame.Locator("input[type='text']");
                await input.FillAsync("Grace Hopper").ConfigureAwait(true);
                await frame.Locator("button").ClickAsync().ConfigureAwait(true);

                JsonElement sentAction = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SendToServer, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                Assert.Equal("save", sentAction.GetProperty("payload").GetProperty("action").GetProperty("name").GetString());
                Assert.Equal("Grace Hopper", sentAction.GetProperty("payload").GetProperty("action").GetProperty("context").GetProperty("name").GetString());
                int actionCount = await CountMessagesByTypeAsync(page, ComposerMessageTypes.SendToServer).ConfigureAwait(true);
                Assert.Equal(1, actionCount);

                await SendToRendererAsync(page, """
                    {"type":"DATA_MODEL_CHANGE","payload":{"updateDataModel":{"surfaceId":"form1","path":"/name","value":"Margaret Hamilton"}}}
                    """).ConfigureAwait(true);
                await Assertions.Expect(input).ToHaveValueAsync("Margaret Hamilton").ConfigureAwait(true);

                // 4. Theme switching updates data-a2ui-theme attribute on :root.
                await SendToRendererAsync(page, """{"type":"SET_THEME","payload":{"theme":"dark"}}""").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-theme", "dark").ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"SET_THEME","payload":{"theme":"light"}}""").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-theme", "light").ConfigureAwait(true);

                // 4b. HIGHLIGHT_COMPONENT lifecycle (multi-surface disambiguation, escaped label, zero layout shift, move, clear, unknown).
                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, $$$"""
                    {
                      "type": "RENDER_A2UI",
                      "renderId": "hl-multi",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"s1","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}},
                        {"version":"1.0","updateComponents":{"surfaceId":"s1","components":[
                          {"id":"root","component":"Column","children":["title","note"]},
                          {"id":"title","component":"Text","text":"Surface One Title"},
                          {"id":"note","component":"Text","text":"Surface One Note"}
                        ]}},
                        {"version":"1.0","createSurface":{"surfaceId":"s2","catalogId":"{{{A2UiProtocol.BasicCatalogIdV10}}}"}},
                        {"version":"1.0","updateComponents":{"surfaceId":"s2","components":[
                          {"id":"root","component":"Column","children":["title","note"]},
                          {"id":"title","component":"Text","text":"Surface Two Title"},
                          {"id":"note","component":"Text","text":"Surface Two Note"}
                        ]}}
                      ]
                    }
                    """).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);

                ILocator s1Title = frame.Locator("[data-a2ui-surface-id='s1'] [data-a2ui-id='title']");
                ILocator s2Title = frame.Locator("[data-a2ui-surface-id='s2'] [data-a2ui-id='title']");
                ILocator s2Note = frame.Locator("[data-a2ui-surface-id='s2'] [data-a2ui-id='note']");
                await Assertions.Expect(s2Title).ToBeVisibleAsync().ConfigureAwait(true);

                LocatorBoundingBoxResult beforeBox = (await s2Title.BoundingBoxAsync().ConfigureAwait(true))!;
                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"title","label":"<b>Title</b>"}}""").ConfigureAwait(true);
                await Assertions.Expect(s2Title).ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);
                await Assertions.Expect(s2Title).ToHaveAttributeAsync("data-a2ui-highlight-label", "<b>Title</b>").ConfigureAwait(true);
                await Assertions.Expect(s1Title).Not.ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);
                Assert.Equal(0, await frame.Locator("b").CountAsync().ConfigureAwait(true));
                LocatorBoundingBoxResult afterBox = (await s2Title.BoundingBoxAsync().ConfigureAwait(true))!;
                Assert.Equal(beforeBox.X, afterBox.X, 1);
                Assert.Equal(beforeBox.Y, afterBox.Y, 1);
                Assert.Equal(beforeBox.Width, afterBox.Width, 1);
                Assert.Equal(beforeBox.Height, afterBox.Height, 1);

                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"note"}}""").ConfigureAwait(true);
                await Assertions.Expect(s2Note).ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);
                await Assertions.Expect(s2Title).Not.ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);

                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"missing","componentId":"note"}}""").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("[data-a2ui-highlighted='true']")).ToHaveCountAsync(0).ConfigureAwait(true);

                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"note"}}""").ConfigureAwait(true);
                await Assertions.Expect(s2Note).ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":null}""").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("[data-a2ui-highlighted='true']")).ToHaveCountAsync(0).ConfigureAwait(true);

                // 4c. ?preset=composer loads a2ui-composer.css orthogonally to SET_THEME while preserving ?origin=.
                composerCssRequested = false;
                await page.GotoAsync(server.GetHarnessUrl("composer"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);
                Assert.True(composerCssRequested, "Expected ?preset=composer to fetch a2ui-composer.css.");
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "composer").ConfigureAwait(true);
                bool composerBeforeHost = await frame.Locator("head").EvaluateAsync<bool>(
                    """
                    (head) => {
                      const composer = head.querySelector('link[href$="a2ui-composer.css"]');
                      const host = head.querySelector('link[href="css/host.css"]');
                      return Boolean(composer && host && (composer.compareDocumentPosition(host) & Node.DOCUMENT_POSITION_FOLLOWING));
                    }
                    """
                ).ConfigureAwait(true);
                Assert.True(composerBeforeHost, "Expected a2ui-composer.css to be inserted before css/host.css.");
                await SendToRendererAsync(page, """{"type":"SET_THEME","payload":{"theme":"dark"}}""").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-theme", "dark").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "composer").ConfigureAwait(true);

                // Unrecognized preset falls back to fluent2 without loading a2ui-composer.css or breaking ?origin=.
                composerCssRequested = false;
                await page.GotoAsync(server.GetHarnessUrl("unknown"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);
                Assert.False(composerCssRequested, "Unknown preset must fall back to fluent2 without fetching a2ui-composer.css.");
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "fluent2").ConfigureAwait(true);

                // 4d. Opt-in ?catalog=sample advertises and renders MetricCard + RatingBar; unknown falls back to Basic Catalog v1.
                sampleCatalogCssRequested = false;
                sampleCatalogCssOk = false;
                await page.GotoAsync(server.GetHarnessUrl(catalog: " Sample "), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);
                Assert.True(sampleCatalogCssRequested && sampleCatalogCssOk, "Expected ?catalog=sample to fetch sample-custom-catalog.css with 2xx status.");
                bool sampleBeforeHost = await frame.Locator("head").EvaluateAsync<bool>(
                    """
                    (head) => {
                      const sample = head.querySelector('link[href$="sample-custom-catalog.css"]');
                      const host = head.querySelector('link[href="css/host.css"]');
                      return Boolean(sample && host && (sample.compareDocumentPosition(host) & Node.DOCUMENT_POSITION_FOLLOWING));
                    }
                    """
                ).ConfigureAwait(true);
                Assert.True(sampleBeforeHost, "Expected sample-custom-catalog.css to be inserted before css/host.css.");

                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"GET_DEMOS"}""").ConfigureAwait(true);
                JsonElement sampleDemos = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(6, sampleDemos.GetArrayLength());
                Assert.Contains("Custom Metrics Catalog", sampleDemos.EnumerateArray().Select(d => d.GetProperty("name").GetString()!));

                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"GET_COMPONENT_USAGES"}""").ConfigureAwait(true);
                JsonElement sampleUsages = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(BasicCatalogSchemaLoader.ComponentNames.Count + 2, sampleUsages.EnumerateObject().Count());
                Assert.True(sampleUsages.TryGetProperty("MetricCard", out _));
                Assert.True(sampleUsages.TryGetProperty("RatingBar", out _));

                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, $$$$"""
                    {
                      "type": "RENDER_A2UI",
                      "renderId": "sample-metrics-e2e",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"sample-e2e","catalogId":"{{{{A2UiProtocol.BasicCatalogIdV10}}}}"}},
                        {"version":"1.0","updateDataModel":{"surfaceId":"sample-e2e","path":"/","value":{"latency":"42","rating":4}}},
                        {"version":"1.0","updateComponents":{"surfaceId":"sample-e2e","components":[
                          {"id":"root","component":"Column","children":["card","rating"]},
                          {"id":"card","component":"MetricCard","@catalogId":"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json","title":"Latency","value":{"@path":"/latency"},"unit":"ms","trend":"down"},
                          {"id":"rating","component":"RatingBar","@catalogId":"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json","label":"Satisfaction","value":{"@path":"/rating"},"max":5}
                        ]}}
                      ]
                    }
                    """).ConfigureAwait(true);
                JsonElement sampleRenderOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
                Assert.Equal("sample-metrics-e2e", sampleRenderOk.GetProperty("renderId").GetString());
                JsonElement sampleResize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(sampleResize.GetProperty("payload").GetProperty("contentReady").GetBoolean());
                await Assertions.Expect(frame.Locator("[data-a2ui-id='card']")).ToBeVisibleAsync().ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("[data-a2ui-id='rating']")).ToBeVisibleAsync().ConfigureAwait(true);

                sampleCatalogCssRequested = false;
                await page.GotoAsync(server.GetHarnessUrl(catalog: "unknown"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);
                Assert.False(sampleCatalogCssRequested, "Unknown ?catalog= value must not fetch sample-custom-catalog.css.");
                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"GET_DEMOS"}""").ConfigureAwait(true);
                JsonElement unknownDemos = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(5, unknownDemos.GetArrayLength());

                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"GET_COMPONENT_USAGES"}""").ConfigureAwait(true);
                JsonElement unknownUsages = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(BasicCatalogSchemaLoader.ComponentNames.Count, unknownUsages.EnumerateObject().Count());
                Assert.False(unknownUsages.TryGetProperty("MetricCard", out _));
                Assert.False(unknownUsages.TryGetProperty("RatingBar", out _));

                // 5. Off-screen below-the-fold iframe still emits RENDER_SUCCESS + SURFACE_RESIZE within 8s.
                await page.GotoAsync(server.OffscreenHarnessUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);
                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, ComposerE2ePayloads.BuildInteractiveFormJson("offscreen-1")).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                JsonElement offscreenResize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(offscreenResize.GetProperty("payload").GetProperty("contentReady").GetBoolean());

                Assert.Empty(cspViolations);
                Assert.Empty(pageErrors);
                Assert.Empty(consoleErrors);

                // 6. Negative security check: untrusted attacker origin cannot frame or spoof messages.
                IBrowserContext attackerContext = await fixture.Browser.NewContextAsync().ConfigureAwait(true);
                await using (attackerContext.ConfigureAwait(true))
                {
                    IPage attackerPage = await attackerContext.NewPageAsync().ConfigureAwait(true);
                    await attackerPage.GotoAsync(server.AttackerUrl, new PageGotoOptions { WaitUntil = WaitUntilState.Load }).ConfigureAwait(true);
                    await attackerPage.WaitForTimeoutAsync(1000).ConfigureAwait(true);
                    int received = await attackerPage.EvaluateAsync<int>("() => window.__receivedFromVictim.length").ConfigureAwait(true);
                    Assert.Equal(0, received);
                }
            }
        }
    }

    private static async Task<long> GetResponseBodySizeAsync(IResponse response)
    {
        try
        {
            RequestSizesResult sizes = await response.Request.SizesAsync().ConfigureAwait(false);
            return sizes.ResponseBodySize > 0 ? sizes.ResponseBodySize : 0;
        }
        catch (PlaywrightException)
        {
            return 0;
        }
    }

    private static string EnsurePublishedBlazorWasmWwwroot()
    {
        string? envPath = Environment.GetEnvironmentVariable("A2UI_BLAZOR_WASM_WWWROOT");
        if (!string.IsNullOrWhiteSpace(envPath) && Directory.Exists(envPath))
        {
            return envPath;
        }

        string repoRoot = FindRepoRoot();
        string published = Path.Combine(repoRoot, "samples", "A2Ui.Blazor.Composer.Host", "bin", "Release", "net10.0", "publish", "wwwroot");
        if (Directory.Exists(published))
        {
            return published;
        }

        string proj = Path.Combine(repoRoot, "samples", "A2Ui.Blazor.Composer.Host", "A2Ui.Blazor.Composer.Host.csproj");
        var psi = new ProcessStartInfo("dotnet", $"publish \"{proj}\" --configuration Release")
        {
            WorkingDirectory = repoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using Process proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start dotnet publish.");
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        if (proc.ExitCode != 0 || !Directory.Exists(published))
        {
            throw new InvalidOperationException($"dotnet publish failed (exit {proc.ExitCode}):\n{stdout}\n{stderr}");
        }

        return published;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing A2Ui.slnx.");
    }

    private static Task<JsonElement?> SendToRendererAsync(IPage page, string jsonLiteral) =>
        page.EvaluateAsync($"() => window.__composerHarness.send({jsonLiteral})");

    private static Task<JsonElement?> ClearMessagesAsync(IPage page) =>
        page.EvaluateAsync("() => window.__composerHarness.clear()");

    private static async Task<JsonElement> WaitForMessageTypeAsync(IPage page, string type, TimeSpan timeout)
    {
        const string Js = "(msgType) => window.__composerMessages.some(m => m && m.type === msgType)";
        try
        {
            await page.WaitForFunctionAsync(
                Js,
                type,
                new PageWaitForFunctionOptions { Timeout = (float)timeout.TotalMilliseconds }
            ).ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            string received = await page.EvaluateAsync<string>("() => JSON.stringify(window.__composerMessages)").ConfigureAwait(false);
            throw new TimeoutException($"Timed out waiting for Composer message '{type}'. Received: {received}", ex);
        }

        return await GetLastMessageByTypeAsync(page, type).ConfigureAwait(false);
    }

    private static async Task<JsonElement> GetLastMessageByTypeAsync(IPage page, string type)
    {
        string json = await page.EvaluateAsync<string>(
            "(msgType) => { const list = window.__composerMessages.filter(m => m && m.type === msgType); return JSON.stringify(list[list.length - 1]); }",
            type
        ).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static Task<int> CountMessagesByTypeAsync(IPage page, string type) =>
        page.EvaluateAsync<int>(
            "(msgType) => window.__composerMessages.filter(m => m && m.type === msgType).length",
            type
        );
}
