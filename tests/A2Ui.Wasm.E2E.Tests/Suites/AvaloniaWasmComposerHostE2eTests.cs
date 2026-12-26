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
public sealed class AvaloniaWasmComposerHostE2eTests(WasmPlaywrightFixture fixture)
{
    private const long CompressedBudgetBytes = 10_000_000;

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
                var cspViolations = new List<string>();
                int brotliResponses = 0;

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
                await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);

                long totalCompressedBytes = (await Task.WhenAll(pendingSizeTasks).ConfigureAwait(true)).Sum();
                Console.WriteLine($"[WASM SIZE] Avalonia WASM first-load compressed bytes: {totalCompressedBytes:N0} (Brotli responses: {brotliResponses})");

                Assert.True(brotliResponses > 0, "Expected at least one Brotli-encoded response from static host.");
                Assert.True(totalCompressedBytes is > 0 and < CompressedBudgetBytes,
                    $"Expected Avalonia WASM compressed first-load bytes between 1 and {CompressedBudgetBytes:N0}, got {totalCompressedBytes:N0}.");

                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"GET_CATALOG"})""").ConfigureAwait(true);
                JsonElement catalog = await WaitForMessageTypeAsync(page, ComposerMessageTypes.A2UiCatalog, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
                Assert.True(catalog.GetProperty("payload").TryGetProperty("catalogId", out _));

                await page.EvaluateAsync("""() => window.__composerHarness.clear()""").ConfigureAwait(true);
                string renderJson = """
                    {
                      "type": "RENDER_A2UI",
                      "renderId": "av-1",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"av1","catalogId":"__CATALOG_ID__"}},
                        {"version":"1.0","updateComponents":{"surfaceId":"av1","components":[
                          {"id":"root","component":"Card","child":"col"},
                          {"id":"col","component":"Column","children":["t1","b1"]},
                          {"id":"t1","component":"Text","text":"Hello Avalonia WASM"},
                          {"id":"b1","component":"Button","child":"bl1","action":{"event":{"name":"ping"}}},
                          {"id":"bl1","component":"Text","text":"Ping"}
                        ]}}
                      ]
                    }
                    """.Replace("__CATALOG_ID__", A2UiProtocol.BasicCatalogIdV10, StringComparison.Ordinal);
                await page.EvaluateAsync($"() => window.__composerHarness.send({renderJson})").ConfigureAwait(true);
                JsonElement renderOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
                Assert.Equal("av-1", renderOk.GetProperty("renderId").GetString());
                JsonElement resize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
                Assert.True(resize.GetProperty("payload").GetProperty("contentReady").GetBoolean());
                Assert.True(resize.GetProperty("payload").GetProperty("height").GetInt32() > 32);

                await page.EvaluateAsync("""() => window.__composerHarness.send({"type":"SET_THEME","payload":{"theme":"dark"}})""").ConfigureAwait(true);
                byte[] png = await page.FrameLocator("#renderer").Locator("canvas").First.ScreenshotAsync().ConfigureAwait(true);
                Assert.True(png.Length > 1000, $"Expected rendered canvas PNG > 1000 bytes, got {png.Length}.");

                Assert.Empty(cspViolations);
                Assert.Empty(pageErrors);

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
        await page.WaitForFunctionAsync(
            "(msgType) => window.__composerMessages.some(m => m && m.type === msgType)",
            type,
            new PageWaitForFunctionOptions { Timeout = (float)timeout.TotalMilliseconds }
        ).ConfigureAwait(false);
        string json = await page.EvaluateAsync<string>(
            "(msgType) => { const list = window.__composerMessages.filter(m => m && m.type === msgType); return JSON.stringify(list[list.length - 1]); }",
            type
        ).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
