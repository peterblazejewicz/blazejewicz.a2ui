using System.Diagnostics;
using System.Text.Json;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Wasm.E2E.Tests.Suites;

[Collection(WasmPlaywrightCollection.Name)]
[Trait("Category", "E2E")]
[Trait("Layer", "WasmHost")]
public sealed class BlazorWasmComposerHostE2eTests(WasmPlaywrightFixture fixture)
{
    private const long CompressedBudgetBytes = 5_000_000;
    private const string BasicV10CatalogId = A2UiProtocol.BasicCatalogIdV10;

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
                page.Response += (_, resp) =>
                {
                    if (!resp.Url.StartsWith($"{server.HostOrigin}/a2ui/blazor/", StringComparison.Ordinal))
                    {
                        return;
                    }

                    if (resp.Headers.TryGetValue("content-encoding", out string? enc) && enc.Contains("br", StringComparison.OrdinalIgnoreCase))
                    {
                        Interlocked.Increment(ref brotliResponses);
                    }

                    pendingSizeTasks.Add(GetResponseBodySizeAsync(resp));
                };

                await page.GotoAsync(server.HarnessUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);

                long[] sizes = await Task.WhenAll(pendingSizeTasks).ConfigureAwait(true);
                totalCompressedBytes = sizes.Sum();
                Console.WriteLine($"[WASM SIZE] Blazor WASM first-load compressed bytes: {totalCompressedBytes:N0} (Brotli responses: {brotliResponses})");

                Assert.True(brotliResponses > 0, "Expected at least one Brotli-encoded response from static host.");
                Assert.True(totalCompressedBytes is > 0 and < CompressedBudgetBytes,
                    $"Expected Blazor WASM compressed first-load bytes between 1 and {CompressedBudgetBytes:N0}, got {totalCompressedBytes:N0}.");

                // 1. Handshake & discovery
                JsonElement ready = await GetLastMessageByTypeAsync(page, ComposerMessageTypes.RendererReady).ConfigureAwait(true);
                Assert.True(ready.GetProperty("supportsRenderId").GetBoolean());

                await SendToRendererAsync(page, """{"type":"GET_CATALOG"}""").ConfigureAwait(true);
                JsonElement catalog = await WaitForMessageTypeAsync(page, ComposerMessageTypes.A2UiCatalog, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                Assert.True(catalog.GetProperty("payload").TryGetProperty("catalogId", out _));

                await SendToRendererAsync(page, """{"type":"GET_DEMOS"}""").ConfigureAwait(true);
                JsonElement demos = await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                Assert.True(demos.GetProperty("payload").GetArrayLength() >= 1);

                await SendToRendererAsync(page, """{"type":"GET_COMPONENT_USAGES"}""").ConfigureAwait(true);
                JsonElement usages = await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                Assert.True(usages.GetProperty("payload").TryGetProperty("Text", out _));

                // 2. Render all 18 Basic Catalog components -> RENDER_SUCCESS + SURFACE_RESIZE(contentReady: true)
                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, BuildAll18ComponentsRenderJson("all18")).ConfigureAwait(true);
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
                await SendToRendererAsync(page, BuildInteractiveFormJson("form-e2e")).ConfigureAwait(true);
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

                // 5. Off-screen below-the-fold iframe still emits RENDER_SUCCESS + SURFACE_RESIZE within 8s.
                await page.GotoAsync(server.OffscreenHarnessUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(30)).ConfigureAwait(true);
                await ClearMessagesAsync(page).ConfigureAwait(true);
                await SendToRendererAsync(page, BuildInteractiveFormJson("offscreen-1")).ConfigureAwait(true);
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

    private static string BuildInteractiveFormJson(string renderId) =>
        """
        {
          "type": "RENDER_A2UI",
          "renderId": "__RENDER_ID__",
          "payload": [
            {"version":"1.0","createSurface":{"surfaceId":"form1","catalogId":"__CATALOG_ID__"}},
            {"version":"1.0","updateDataModel":{"surfaceId":"form1","path":"/","value":{"name":"Ada"}}},
            {"version":"1.0","updateComponents":{"surfaceId":"form1","components":[
              {"id":"root","component":"Column","children":["tf1","btn1"]},
              {"id":"tf1","component":"TextField","label":"Name","value":{"@path":"/name"}},
              {"id":"btn1","component":"Button","child":"btn1Label","action":{"event":{"name":"save","context":{"name":{"@path":"/name"}}}}},
              {"id":"btn1Label","component":"Text","text":"Save"}
            ]}}
          ]
        }
        """
            .Replace("__RENDER_ID__", renderId, StringComparison.Ordinal)
            .Replace("__CATALOG_ID__", BasicV10CatalogId, StringComparison.Ordinal);

    private static string BuildAll18ComponentsRenderJson(string renderId) =>
        """
        {
          "type": "RENDER_A2UI",
          "renderId": "__RENDER_ID__",
          "payload": [
            {"version":"1.0","createSurface":{"surfaceId":"all18","catalogId":"__CATALOG_ID__"}},
            {"version":"1.0","updateDataModel":{"surfaceId":"all18","path":"/","value":{"text":"Hello","checked":true,"choice":["a"],"date":"2026-12-26","slider":50}}},
            {"version":"1.0","updateComponents":{"surfaceId":"all18","components":[
              {"id":"root","component":"Column","children":["card1","row1","list1","tabs1","modal1","div1","tf1","cb1","cp1","dt1","sl1","btn1"]},
              {"id":"card1","component":"Card","child":"cardText"},
              {"id":"cardText","component":"Text","text":"All 18 Basic Catalog Components"},
              {"id":"row1","component":"Row","children":["icon1","img1","vid1","aud1"]},
              {"id":"icon1","component":"Icon","name":"star"},
              {"id":"img1","component":"Image","url":"data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=","description":"1px"},
              {"id":"vid1","component":"Video","url":"https://example.com/v.mp4"},
              {"id":"aud1","component":"AudioPlayer","url":"https://example.com/a.mp3"},
              {"id":"list1","component":"List","children":["li1"]},
              {"id":"li1","component":"Text","text":"List item"},
              {"id":"tabs1","component":"Tabs","tabs":[{"title":"Tab 1","child":"tabBody1"}]},
              {"id":"tabBody1","component":"Text","text":"Tab body"},
              {"id":"modal1","component":"Modal","trigger":"modalTrigger","content":"modalContent"},
              {"id":"modalTrigger","component":"Button","child":"modalTrigLabel","action":{"event":{"name":"noop"}}},
              {"id":"modalTrigLabel","component":"Text","text":"Open Modal"},
              {"id":"modalContent","component":"Text","text":"Modal body"},
              {"id":"div1","component":"Divider"},
              {"id":"tf1","component":"TextField","label":"Text","value":{"@path":"/text"}},
              {"id":"cb1","component":"CheckBox","label":"Agree","value":{"@path":"/checked"}},
              {"id":"cp1","component":"ChoicePicker","label":"Pick","options":[{"label":"A","value":"a"}],"value":{"@path":"/choice"}},
              {"id":"dt1","component":"DateTimeInput","label":"Date","value":{"@path":"/date"}},
              {"id":"sl1","component":"Slider","label":"Volume","min":0,"max":100,"value":{"@path":"/slider"}},
              {"id":"btn1","component":"Button","child":"btn1Label","action":{"event":{"name":"submit"}}},
              {"id":"btn1Label","component":"Text","text":"Submit"}
            ]}}
          ]
        }
        """
            .Replace("__RENDER_ID__", renderId, StringComparison.Ordinal)
            .Replace("__CATALOG_ID__", BasicV10CatalogId, StringComparison.Ordinal);
}
