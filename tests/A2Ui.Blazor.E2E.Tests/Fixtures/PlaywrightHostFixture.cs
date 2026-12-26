using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;

/// <summary>
/// Manages a shared headless Chromium <see cref="IBrowser"/> via direct <c>Microsoft.Playwright</c>
/// (avoiding <c>Microsoft.Playwright.Xunit</c> which targets xUnit v2).
/// Each test creates an isolated <see cref="IBrowserContext"/> and <see cref="IPage"/>.
/// </summary>
public sealed class PlaywrightHostFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    /// <summary>Gets the shared Chromium browser instance.</summary>
    public IBrowser Browser => this._browser
        ?? throw new InvalidOperationException("PlaywrightHostFixture has not been initialized.");

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        this._playwright = await Playwright.CreateAsync().ConfigureAwait(false);
        this._browser = await this._playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions { Headless = true }
        ).ConfigureAwait(false);
    }

    /// <inheritdoc />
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

    /// <summary>Opens an isolated browser context and page with Playwright tracing enabled.</summary>
    public async Task<PlaywrightPageScope> OpenPageAsync(string testName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(testName);

        IBrowserContext context = await this.Browser.NewContextAsync(
            new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 } }
        ).ConfigureAwait(false);

        await context.Tracing.StartAsync(new TracingStartOptions
        {
            Screenshots = true,
            Snapshots = true,
            Sources = false,
        }).ConfigureAwait(false);

        IPage page = await context.NewPageAsync().ConfigureAwait(false);
        return new PlaywrightPageScope(context, page, testName);
    }
}

/// <summary>
/// Per-test Playwright <see cref="IBrowserContext"/> + <see cref="IPage"/> scope that saves
/// trace and screenshot artifacts when disposed after a failed test.
/// </summary>
public sealed class PlaywrightPageScope(
    IBrowserContext context,
    IPage page,
    string testName
) : IAsyncDisposable
{
    private readonly string _testName = SanitizeFileName(testName);
    private bool _completedSuccessfully;
    private bool _disposed;

    /// <summary>Gets the isolated browser context for this test.</summary>
    public IBrowserContext Context { get; } = context;

    /// <summary>Gets the isolated page for this test.</summary>
    public IPage Page { get; } = page;

    /// <summary>Marks the test scope as passed so failure trace artifacts are discarded.</summary>
    public void MarkPassed() => this._completedSuccessfully = true;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        try
        {
            if (!this._completedSuccessfully)
            {
                string dir = Path.Combine(AppContext.BaseDirectory, "TestResults", "playwright-failures");
                Directory.CreateDirectory(dir);
                string timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture);
                string prefix = Path.Combine(dir, $"{this._testName}-{timestamp}");

                try
                {
                    await this.Page.ScreenshotAsync(new PageScreenshotOptions
                    {
                        Path = prefix + ".png",
                        FullPage = true,
                    }).ConfigureAwait(false);
                }
                catch (PlaywrightException)
                {
                    // Page may already be closed during teardown.
                }

                await this.Context.Tracing.StopAsync(new TracingStopOptions
                {
                    Path = prefix + ".zip",
                }).ConfigureAwait(false);
            }
            else
            {
                await this.Context.Tracing.StopAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            await this.Context.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static string SanitizeFileName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        char[] chars = name.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        string result = new(chars);
        return result.Length > 80 ? result[..80] : result;
    }
}
