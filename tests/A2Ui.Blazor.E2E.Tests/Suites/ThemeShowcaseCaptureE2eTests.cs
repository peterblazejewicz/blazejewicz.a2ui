using Blazejewicz.A2Ui.Blazor.E2E.Tests.Drivers;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Gallery.Shared.VisualShowcase;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Suites;

/// <summary>
/// Captures all 16 Blazor Theme Showcase Matrix screenshots (4 scenarios × 2 presets × 2 modes)
/// using a single navigation per scenario on <c>/test-harness/{sessionId}</c>.
/// No-ops immediately when <c>A2UI_VISUAL_CAPTURE_DIR</c> is unset.
/// </summary>
[Collection("PlaywrightE2E")]
[Trait("Category", "Visual")]
[Trait("Layer", "VisualCapture")]
public sealed class ThemeShowcaseCaptureE2eTests(
    BlazorGalleryWebFactory factory,
    PlaywrightHostFixture browserFixture
)
{
    private readonly BlazorGalleryWebFactory _factory = factory;
    private readonly PlaywrightHostFixture _browserFixture = browserFixture;

    public static TheoryData<string> ScenarioIds()
    {
        var data = new TheoryData<string>();
        foreach (ThemeShowcaseScenario scenario in ThemeShowcaseMatrix.CreateScenarios())
        {
            data.Add(scenario.ScenarioId);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ScenarioIds))]
    public async Task ShowcaseScenario_CapturesAllFourPresetModeCellsAsync(string scenarioId)
    {
        string? captureDir = Environment.GetEnvironmentVariable("A2UI_VISUAL_CAPTURE_DIR");
        if (string.IsNullOrWhiteSpace(captureDir))
        {
            return;
        }

        string? filter = Environment.GetEnvironmentVariable("A2UI_VISUAL_FILTER");
        (string Preset, string Mode)[] cells =
        [
            ("fluent2", "light"),
            ("fluent2", "dark"),
            ("composer", "dark"),
            ("composer", "light"),
        ];

        List<(string Preset, string Mode, string Key)> activeCells = [];
        foreach ((string preset, string mode) in cells)
        {
            string key = ThemeShowcaseMatrix.BuildScenarioKey("blazor", "web", preset, mode, scenarioId);
            if (string.IsNullOrEmpty(filter) || key.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                activeCells.Add((preset, mode, key));
            }
        }

        if (activeCells.Count == 0)
        {
            return;
        }

        ThemeShowcaseScenario scenario = ThemeShowcaseMatrix.CreateScenarios()
            .Single(s => string.Equals(s.ScenarioId, scenarioId, StringComparison.Ordinal));
        Directory.CreateDirectory(captureDir);

        IBrowserContext context = await this._browserFixture.Browser.NewContextAsync(
            new BrowserNewContextOptions
            {
                ViewportSize = new ViewportSize
                {
                    Width = ThemeShowcaseMatrix.ViewportWidth,
                    Height = ThemeShowcaseMatrix.ViewportHeight,
                },
                DeviceScaleFactor = 1,
                ReducedMotion = ReducedMotion.Reduce,
            }
        ).ConfigureAwait(true);

        try
        {
            IPage page = await context.NewPageAsync().ConfigureAwait(true);
            // Intercept placeholder media URLs so captures never make external network requests.
            await page.RouteAsync(
                "https://example.com/**",
                route => route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 404,
                    ContentType = "text/plain",
                    Body = string.Empty,
                })
            ).ConfigureAwait(true);

            string sessionId = Guid.NewGuid().ToString("N");
            var surfaceManager = new SurfaceManager();
            var session = new E2eHarnessSession(sessionId, surfaceManager, E2eHarnessSession.ExtractFirstSurfaceId(scenario.Messages));
            session.ProcessPayloads(scenario.Messages);
            this._factory.HarnessStore.Register(session);

            try
            {
                string url = new Uri(this._factory.ServerAddress, $"test-harness/{sessionId}").ToString();
                await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                    .ConfigureAwait(true);

                ILocator surface = page.Locator(".a2ui-surface[data-a2ui-interactive='true']");
                await surface.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                    .ConfigureAwait(true);

                await page.EvaluateAsync("() => document.fonts.ready").ConfigureAwait(true);
                await page.EvaluateAsync(
                    """
                    () => Promise.all(
                        Array.from(document.querySelectorAll('video, audio')).map(el => {
                            if (el.error !== null
                                || el.readyState >= 1
                                || el.networkState === HTMLMediaElement.NETWORK_NO_SOURCE
                                || el.networkState === HTMLMediaElement.NETWORK_EMPTY) {
                                return Promise.resolve();
                            }

                            return new Promise(resolve => {
                                const done = () => {
                                    el.removeEventListener('error', done);
                                    el.removeEventListener('loadedmetadata', done);
                                    el.removeEventListener('abort', done);
                                    clearTimeout(timer);
                                    resolve();
                                };
                                const timer = setTimeout(done, 2000);
                                el.addEventListener('error', done, { once: true });
                                el.addEventListener('loadedmetadata', done, { once: true });
                                el.addEventListener('abort', done, { once: true });
                            });
                        })
                    )
                    """
                ).ConfigureAwait(true);

                bool composerLoaded = false;
                foreach ((string preset, string mode, string key) in activeCells)
                {
                    await page.EvaluateAsync(
                        "t => { document.documentElement.dataset.a2uiTheme = t; }",
                        mode
                    ).ConfigureAwait(true);

                    if (string.Equals(preset, "composer", StringComparison.Ordinal) && !composerLoaded)
                    {
                        bool loaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(
                            page,
                            PlaywrightRendererTestDriver.ComposerCssHref
                        ).ConfigureAwait(true);
                        Assert.True(loaded);
                        composerLoaded = true;
                    }

                    await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(page).ConfigureAwait(true);
                    await surface.ScreenshotAsync(new LocatorScreenshotOptions
                    {
                        Path = Path.Combine(captureDir, $"{key}.png"),
                        Animations = ScreenshotAnimations.Disabled,
                    }).ConfigureAwait(true);
                }
            }
            finally
            {
                this._factory.HarnessStore.Remove(sessionId);
            }
        }
        finally
        {
            await context.DisposeAsync().ConfigureAwait(true);
        }
    }
}
