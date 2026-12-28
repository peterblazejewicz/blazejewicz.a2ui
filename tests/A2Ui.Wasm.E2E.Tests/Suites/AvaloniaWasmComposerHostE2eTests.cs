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
public sealed class AvaloniaWasmComposerHostE2eTests(WasmPlaywrightFixture fixture)
{
    // Measured 4,930,646 bytes + 10% headroom per REQ-SIZE-3.
    private const long CompressedBudgetBytes = 5_423_711;

    [Fact]
    public async Task AvaloniaWasmComposerHost_MeetsAcceptanceSecurityAndSizeBudgetAsync()
    {
        string? wwwroot = FindPublishedAvaloniaWasmWwwroot();
        if (wwwroot is null)
        {
            Assert.Skip("Avalonia WASM publish output not found. Install wasm-tools-net10 and publish samples/A2Ui.Avalonia.Composer.Host first.");
        }

        WasmStaticHostServer server = await WasmStaticHostServer.StartAsync(wwwroot, "/a2ui/avalonia/").ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            IBrowserContext context = await fixture.Browser.NewContextAsync(
                new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 900 } }
            ).ConfigureAwait(true);
            await using (context.ConfigureAwait(true))
            {
                IPage page = await context.NewPageAsync().ConfigureAwait(true);
                var pageErrors = new List<string>();
                var consoleErrors = new List<string>();
                var cspViolations = new List<string>();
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
                    if (!resp.Url.StartsWith($"{server.HostOrigin}/a2ui/avalonia/", StringComparison.Ordinal))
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
                JsonElement ready = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
                Assert.True(ready.GetProperty("supportsHighlight").GetBoolean());
                await Assertions.Expect(page.FrameLocator("#renderer").Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "fluent2").ConfigureAwait(true);

                long totalCompressedBytes = (await Task.WhenAll(pendingSizeTasks).ConfigureAwait(true)).Sum();
                Console.WriteLine($"[WASM SIZE] Avalonia WASM first-load compressed bytes: {totalCompressedBytes:N0} (Brotli responses: {brotliResponses})");

                Assert.True(brotliResponses > 0, "Expected at least one Brotli-encoded response from static host.");
                Assert.True(totalCompressedBytes is > 0 and < CompressedBudgetBytes,
                    $"Expected Avalonia WASM compressed first-load bytes between 1 and {CompressedBudgetBytes:N0}, got {totalCompressedBytes:N0}.");

                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_CATALOG"})""").ConfigureAwait(true);
                JsonElement catalog = await WaitForMessageTypeAsync(page, ComposerMessageTypes.A2UiCatalog, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                Assert.True(catalog.GetProperty("payload").TryGetProperty("catalogId", out _));

                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_DEMOS"})""").ConfigureAwait(true);
                JsonElement demos = await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                JsonElement demosPayload = demos.GetProperty("payload");
                Assert.Equal(5, demosPayload.GetArrayLength());
                string[] demoNames = [.. demosPayload.EnumerateArray().Select(d => d.GetProperty("name").GetString()!)];
                foreach (string expectedName in new[] { "Interactive Button", "Profile Form", "Validated Signup Form", "Tabs, List & Modal", "Media & Icons Showcase" })
                {
                    Assert.Contains(expectedName, demoNames);
                }

                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_COMPONENT_USAGES"})""").ConfigureAwait(true);
                JsonElement usages = await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                JsonElement usagesPayload = usages.GetProperty("payload");
                Assert.Equal(BasicCatalogSchemaLoader.ComponentNames.Count, usagesPayload.EnumerateObject().Count());
                Assert.False(usagesPayload.TryGetProperty("MetricCard", out _), "Default catalog must not advertise MetricCard.");
                Assert.False(usagesPayload.TryGetProperty("RatingBar", out _), "Default catalog must not advertise RatingBar.");
                foreach (string component in BasicCatalogSchemaLoader.ComponentNames)
                {
                    Assert.True(usagesPayload.TryGetProperty(component, out _), $"Missing component usage '{component}' in COMPONENT_USAGES.");
                }

                // Render all 18 Basic Catalog v1 components -> RENDER_SUCCESS + SURFACE_RESIZE(contentReady: true) + canvas PNG.
                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync($"() => window.__composerHarness.send({ComposerE2ePayloads.BuildAll18ComponentsRenderJson("av-all18")})").ConfigureAwait(true);
                JsonElement renderOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
                Assert.Equal("av-all18", renderOk.GetProperty("renderId").GetString());
                JsonElement resize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(resize.GetProperty("payload").GetProperty("contentReady").GetBoolean());
                int tallHeight = resize.GetProperty("payload").GetProperty("height").GetInt32();
                Assert.True(tallHeight > 32);

                byte[] png = await page.FrameLocator("#renderer").Locator("canvas").First.ScreenshotAsync().ConfigureAwait(true);
                Assert.True(png.Length > 1000, $"Expected rendered canvas PNG > 1000 bytes, got {png.Length}.");

                // Replacing a tall surface with a compact form in the same iframe must shrink reported height.
                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync($"() => window.__composerHarness.send({ComposerE2ePayloads.BuildInteractiveFormJson("av-compact")})").ConfigureAwait(true);
                JsonElement compactOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
                Assert.Equal("av-compact", compactOk.GetProperty("renderId").GetString());
                JsonElement compactResize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(compactResize.GetProperty("payload").GetProperty("contentReady").GetBoolean());
                int compactHeight = compactResize.GetProperty("payload").GetProperty("height").GetInt32();
                Assert.True(compactHeight > 32, $"Expected compact height > 32, got {compactHeight}.");
                Assert.True(compactHeight < tallHeight, $"Expected compact height ({compactHeight}) < tall height ({tallHeight}).");
                Assert.True(compactHeight < 220, $"Expected compact height < 220, got {compactHeight}.");

                // Theme switching (dark then light).
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"SET_THEME","payload":{"theme":"dark"}})""").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"SET_THEME","payload":{"theme":"light"}})""").ConfigureAwait(true);

                // HIGHLIGHT_COMPONENT lifecycle (multi-surface disambiguation, HTML-metacharacter label, move, unknown, clear) with zero layout errors.
                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync($$$"""
                    () => window.__composerHarness.send({
                      "type": "RENDER_A2UI",
                      "renderId": "av-hl-multi",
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
                    })
                    """).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"title","label":"<b>Title</b>"}})""").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"note"}})""").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"missing","componentId":"note"}})""").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"HIGHLIGHT_COMPONENT","payload":null})""").ConfigureAwait(true);
                await page.WaitForTimeoutAsync(200).ConfigureAwait(true);

                // ?preset=composer activates Composer preset orthogonally to SET_THEME while preserving ?origin=.
                await page.GotoAsync(server.GetHarnessUrl("composer"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                JsonElement composerReady = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
                Assert.True(composerReady.GetProperty("supportsHighlight").GetBoolean());
                await Assertions.Expect(page.FrameLocator("#renderer").Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "composer").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"SET_THEME","payload":{"theme":"dark"}})""").ConfigureAwait(true);
                await Assertions.Expect(page.FrameLocator("#renderer").Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "composer").ConfigureAwait(true);

                // Unrecognized preset falls back to fluent2 cleanly.
                await page.GotoAsync(server.GetHarnessUrl("unknown"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
                await Assertions.Expect(page.FrameLocator("#renderer").Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "fluent2").ConfigureAwait(true);

                // Opt-in ?catalog=sample advertises and renders MetricCard + RatingBar; unknown falls back to Basic Catalog v1.
                await page.GotoAsync(server.GetHarnessUrl(catalog: " Sample "), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);

                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_DEMOS"})""").ConfigureAwait(true);
                JsonElement sampleDemos = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(6, sampleDemos.GetArrayLength());
                Assert.Contains("Custom Metrics Catalog", sampleDemos.EnumerateArray().Select(d => d.GetProperty("name").GetString()!));

                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_COMPONENT_USAGES"})""").ConfigureAwait(true);
                JsonElement sampleUsages = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(BasicCatalogSchemaLoader.ComponentNames.Count + 2, sampleUsages.EnumerateObject().Count());
                Assert.True(sampleUsages.TryGetProperty("MetricCard", out _));
                Assert.True(sampleUsages.TryGetProperty("RatingBar", out _));

                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync($$$$"""
                    () => window.__composerHarness.send({
                      "type": "RENDER_A2UI",
                      "renderId": "av-sample-metrics",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"sample-e2e","catalogId":"{{{{A2UiProtocol.BasicCatalogIdV10}}}}"}},
                        {"version":"1.0","updateDataModel":{"surfaceId":"sample-e2e","path":"/","value":{"latency":"42","rating":4}}},
                        {"version":"1.0","updateComponents":{"surfaceId":"sample-e2e","components":[
                          {"id":"root","component":"Column","children":["card","rating"]},
                          {"id":"card","component":"MetricCard","@catalogId":"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json","title":"Latency","value":{"@path":"/latency"},"unit":"ms","trend":"down"},
                          {"id":"rating","component":"RatingBar","@catalogId":"https://blazejewicz.dev/a2ui/samples/metrics/v1/catalog.json","label":"Satisfaction","value":{"@path":"/rating"},"max":5}
                        ]}}
                      ]
                    })
                    """).ConfigureAwait(true);
                JsonElement sampleOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
                Assert.Equal("av-sample-metrics", sampleOk.GetProperty("renderId").GetString());
                JsonElement sampleResize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(sampleResize.GetProperty("payload").GetProperty("contentReady").GetBoolean());

                await page.GotoAsync(server.GetHarnessUrl(catalog: "unknown"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_DEMOS"})""").ConfigureAwait(true);
                JsonElement unknownDemos = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(5, unknownDemos.GetArrayLength());

                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_COMPONENT_USAGES"})""").ConfigureAwait(true);
                JsonElement unknownUsages = (await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true)).GetProperty("payload");
                Assert.Equal(BasicCatalogSchemaLoader.ComponentNames.Count, unknownUsages.EnumerateObject().Count());
                Assert.False(unknownUsages.TryGetProperty("MetricCard", out _));
                Assert.False(unknownUsages.TryGetProperty("RatingBar", out _));

                // Off-screen below-the-fold iframe still emits RENDER_SUCCESS + SURFACE_RESIZE within 8s (REQ-BRG-2..3).
                await page.GotoAsync(server.OffscreenHarnessUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
                JsonElement offscreenReady = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
                Assert.True(offscreenReady.GetProperty("supportsHighlight").GetBoolean());
                await page.EvaluateAsync("() => window.__composerHarness.clear()").ConfigureAwait(true);
                await page.EvaluateAsync($"() => window.__composerHarness.send({ComposerE2ePayloads.BuildInteractiveFormJson("av-offscreen")})").ConfigureAwait(true);
                JsonElement offscreenOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.Equal("av-offscreen", offscreenOk.GetProperty("renderId").GetString());
                JsonElement offscreenResize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(offscreenResize.GetProperty("payload").GetProperty("contentReady").GetBoolean());

                Assert.Empty(cspViolations);
                Assert.Empty(pageErrors);
                Assert.Empty(consoleErrors);

                // Negative security check: untrusted attacker origin cannot frame or spoof messages.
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

    private static string? FindPublishedAvaloniaWasmWwwroot()
    {
        string? envPath = Environment.GetEnvironmentVariable("A2UI_AVALONIA_WASM_WWWROOT");
        if (!string.IsNullOrWhiteSpace(envPath) && Directory.Exists(envPath))
        {
            return envPath;
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
            {
                string published = Path.Combine(dir.FullName, "samples", "A2Ui.Avalonia.Composer.Host", "bin", "Release", "net10.0-browser", "publish", "wwwroot");
                return Directory.Exists(published) ? published : null;
            }

            dir = dir.Parent;
        }

        return null;
    }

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

        string json = await page.EvaluateAsync<string>(
            "(msgType) => { const list = window.__composerMessages.filter(m => m && m.type === msgType); return JSON.stringify(list[list.length - 1]); }",
            type
        ).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
