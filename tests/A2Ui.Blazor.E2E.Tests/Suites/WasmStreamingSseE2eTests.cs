using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Deque.AxeCore.Commons;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Suites;

/// <summary>
/// End-to-end Playwright verification of progressive browser-streaming SSE rendering
/// and outbound <c>/a2a</c> action dispatch in Blazor WebAssembly.
/// </summary>
[Collection("PlaywrightE2E")]
[Trait("Category", "E2E")]
public sealed class WasmStreamingSseE2eTests(
    BlazorGalleryWebFactory factory,
    PlaywrightHostFixture browserFixture
)
{
    private readonly BlazorGalleryWebFactory _factory = factory;
    private readonly PlaywrightHostFixture _browserFixture = browserFixture;

    [Fact]
    public async Task WasmStreamDemo_RendersChunk1WhileOpen_CompletesOnChunk2_AndPostsActionToA2aAsync()
    {
        this._factory.StreamHook.Reset();
        this._factory.StreamHook.HoldSecondChunk();

        try
        {
            PlaywrightPageScope scope = await this._browserFixture
                .OpenPageAsync("wasm-streaming-sse")
                .ConfigureAwait(true);
            await using (scope.ConfigureAwait(true))
            {
                string url = new Uri(this._factory.ServerAddress, "wasm-stream").ToString();
                await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                    .ConfigureAwait(true);

                await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
                    .ConfigureAwait(true);

                await this._factory.StreamHook.WaitForFirstChunkFlushedAsync(TimeSpan.FromSeconds(30))
                    .ConfigureAwait(true);

                ILocator chunk1 = scope.Page.GetByText("Streamed from /agui/sse", new PageGetByTextOptions { Exact = false });
                ILocator chunk2 = scope.Page.GetByText("Chunk 2 streamed", new PageGetByTextOptions { Exact = false });
                ILocator streamRoot = scope.Page.Locator("main[data-a2ui-stream-status]").First;

                await chunk1
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15_000 })
                    .ConfigureAwait(true);

                Assert.True(await chunk1.IsVisibleAsync().ConfigureAwait(true));
                Assert.False(await chunk2.IsVisibleAsync().ConfigureAwait(true));
                Assert.Equal("streaming", await streamRoot.GetAttributeAsync("data-a2ui-stream-status").ConfigureAwait(true));

                this._factory.StreamHook.ReleaseSecondChunk();

                await chunk2
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15_000 })
                    .ConfigureAwait(true);
                await scope.Page.Locator("main[data-a2ui-stream-status='done']")
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                    .ConfigureAwait(true);

                Assert.Equal("done", await streamRoot.GetAttributeAsync("data-a2ui-stream-status").ConfigureAwait(true));

                ILocator sendActionButton = scope.Page.Locator(".a2ui-surface").GetByRole(
                    AriaRole.Button,
                    new LocatorGetByRoleOptions { Name = "Send Action" }
                );

                IResponse a2aResponse = await scope.Page.RunAndWaitForResponseAsync(
                    () => sendActionButton.ClickAsync(),
                    response => response.Url.EndsWith("/a2a", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(response.Request.Method, "POST", StringComparison.OrdinalIgnoreCase)
                ).ConfigureAwait(true);

                Assert.True(a2aResponse.Ok, $"Expected HTTP 2xx from /a2a POST, got {a2aResponse.Status}.");

                await scope.Page.Locator("main[data-a2ui-last-action*='stream_ping']")
                    .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 10_000 })
                    .ConfigureAwait(true);

                Assert.Contains(
                    this._factory.StreamHook.CapturedA2aBodies,
                    body => body.Contains("stream_ping", StringComparison.Ordinal)
                );

                AxeResult result = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
                AxeScan.AssertNoAxeViolations(result, "WASM streaming demo");

                scope.MarkPassed();
            }
        }
        finally
        {
            this._factory.StreamHook.Reset();
        }
    }
}
