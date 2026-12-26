using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;

public sealed class WasmPlaywrightFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public IBrowser Browser => this._browser
        ?? throw new InvalidOperationException("WasmPlaywrightFixture has not been initialized.");

    public async ValueTask InitializeAsync()
    {
        this._playwright = await Playwright.CreateAsync().ConfigureAwait(false);
        this._browser = await this._playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions { Headless = true }
        ).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (this._browser is not null)
        {
            await this._browser.DisposeAsync().ConfigureAwait(false);
            this._browser = null;
        }

        this._playwright?.Dispose();
        this._playwright = null;
    }
}

[CollectionDefinition(Name)]
public sealed class WasmPlaywrightCollection : ICollectionFixture<WasmPlaywrightFixture>
{
    public const string Name = "WasmPlaywright";
}
