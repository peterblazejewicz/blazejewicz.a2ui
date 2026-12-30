using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.TestHelpers;
using Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Wasm.E2E.Tests.Suites;

[Collection(WasmPlaywrightCollection.Name)]
[Trait("Category", "E2E")]
[Trait("Layer", "PagesStaticSite")]
public sealed class GitHubPagesStaticSiteE2eTests(WasmPlaywrightFixture fixture)
{
    private const string DefaultSiteBaseUrl = "https://peterblazejewicz.github.io/blazejewicz.a2ui";
    private const string HostedComposerOrigin = "https://a2ui-project.github.io";
    private const long BlazorGzipBudgetBytes = 2_936_012;       // 2.8 MiB (_framework/)
    private const long BlazorTotalHostBudgetBytes = 3_145_728;  // 3.0 MiB (incl. uncompressed catalog/css/html)
    private const long AvaloniaGzipBudgetBytes = 7_864_320;     // 7.5 MiB
    private static readonly string[] s_expectedDemoNames =
    [
        "Interactive Button",
        "Profile Form",
        "Validated Signup Form",
        "Tabs, List & Modal",
        "Media & Icons Showcase",
    ];

    [Fact]
    public async Task GitHubPagesStaticSite_PassesPlainStaticSmokeAndSecurityChecksAsync()
    {
        (string siteDir, bool ownsTempDir) = ResolveOrAssembleSite();
        string repoRoot = FindRepoRoot();
        string expectedBaseUrl = (Environment.GetEnvironmentVariable("A2UI_PAGES_BASE_URL") ?? DefaultSiteBaseUrl).TrimEnd('/');
        string expectedBaseEncoded = Uri.EscapeDataString(expectedBaseUrl);
        string expectedPagesOrigin = new Uri(expectedBaseUrl).GetLeftPart(UriPartial.Authority);
        string expectedVersion = ReadVersionPrefix(repoRoot);

        try
        {
            PlainStaticSiteServer server = await PlainStaticSiteServer.StartAsync(siteDir).ConfigureAwait(true);
            await using (server.ConfigureAwait(true))
            {
                await this.VerifyUnmodifiedSiteArtifactsAsync(server, siteDir, repoRoot, expectedPagesOrigin).ConfigureAwait(true);
                await this.VerifyLandingPageAsync(server, expectedBaseEncoded, expectedVersion).ConfigureAwait(true);
                await this.VerifyPlaygroundAsync(server).ConfigureAwait(true);
                await this.VerifySameOriginComposerAsync(server).ConfigureAwait(true);

                foreach (string hostSlug in new[] { "blazor-composer", "avalonia-composer" })
                {
                    await this.VerifyDirectTopLevelNoticeAsync(server, hostSlug).ConfigureAwait(true);
                    await this.VerifyUntrustedOriginRejectedAsync(server, hostSlug).ConfigureAwait(true);
                }

                foreach (string hostSlug in new[] { "blazor-composer", "avalonia-composer" })
                {
                    await this.VerifyTrustedComposerFlowAsync(server, siteDir, hostSlug).ConfigureAwait(true);
                }
            }
        }
        finally
        {
            if (ownsTempDir && Directory.Exists(siteDir))
            {
                Directory.Delete(siteDir, recursive: true);
            }
        }
    }

    private async Task VerifyUnmodifiedSiteArtifactsAsync(PlainStaticSiteServer server, string siteDir, string repoRoot, string expectedPagesOrigin)
    {
        Assert.True(File.Exists(Path.Combine(siteDir, ".nojekyll")), "Missing .nojekyll at assembled site root.");
        Assert.True(File.Exists(Path.Combine(siteDir, "css", "site.css")), "Missing css/site.css in assembled site.");
        Assert.True(File.Exists(Path.Combine(siteDir, "playground", "index.html")), "Missing playground/index.html in assembled site.");
        Assert.True(File.Exists(Path.Combine(siteDir, "playground", "examples.json")), "Missing playground/examples.json in assembled site.");

        string composerIndexPath = Path.Combine(siteDir, "composer", "index.html");
        string composer404Path = Path.Combine(siteDir, "composer", "404.html");
        Assert.True(File.Exists(composerIndexPath), "Missing composer/index.html (same-origin Composer must be assembled).");
        Assert.True(File.Exists(composer404Path), "Missing composer/404.html SPA fallback.");
        string composerIndexHtml = await File.ReadAllTextAsync(composerIndexPath).ConfigureAwait(true);
        string composer404Html = await File.ReadAllTextAsync(composer404Path).ConfigureAwait(true);
        Assert.Equal(composerIndexHtml, composer404Html);
        Assert.DoesNotContain("googletagmanager.com", composerIndexHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gtag(", composerIndexHtml, StringComparison.OrdinalIgnoreCase);

        IBrowserContext ctx = await fixture.Browser.NewContextAsync().ConfigureAwait(true);
        await using (ctx.ConfigureAwait(true))
        {
            IAPIResponse catalogResponse = await ctx.APIRequest.GetAsync($"{server.LandingPageUrl}catalogs/basic/v1/catalog.json").ConfigureAwait(true);
            Assert.Equal(200, catalogResponse.Status);
            AssertNoCustomHostingHeaders(catalogResponse.Headers, "catalog.json");

            byte[] servedCatalogBytes = await catalogResponse.BodyAsync().ConfigureAwait(true);
            byte[] upstreamCatalogBytes = await File.ReadAllBytesAsync(Path.Combine(repoRoot, "catalogs", "basic", "v1", "catalog.json")).ConfigureAwait(true);
            Assert.Equal(upstreamCatalogBytes, servedCatalogBytes);
            using JsonDocument catalogDoc = JsonDocument.Parse(servedCatalogBytes);
            Assert.Equal(JsonValueKind.Object, catalogDoc.RootElement.ValueKind);

            foreach (string hostSlug in new[] { "blazor-composer", "avalonia-composer" })
            {
                string hostDir = Path.Combine(siteDir, hostSlug);
                string[] brSidecars = Directory.GetFiles(hostDir, "*.br", SearchOption.AllDirectories);
                Assert.Empty(brSidecars);

                string frameworkDir = Path.Combine(hostDir, "_framework");
                string[] nativeWasms = Directory.GetFiles(frameworkDir, "dotnet.native.*.wasm", SearchOption.TopDirectoryOnly);
                Assert.True(nativeWasms.Length == 1, $"Expected exactly 1 dotnet.native.*.wasm in {hostSlug}/_framework/, found {nativeWasms.Length}: {string.Join(", ", nativeWasms)}");

                IAPIResponse cfgResponse = await ctx.APIRequest.GetAsync($"{server.LandingPageUrl}{hostSlug}/composer-config.json").ConfigureAwait(true);
                Assert.Equal(200, cfgResponse.Status);
                AssertNoCustomHostingHeaders(cfgResponse.Headers, $"{hostSlug}/composer-config.json");
                using JsonDocument cfgDoc = JsonDocument.Parse(await cfgResponse.TextAsync().ConfigureAwait(true));
                string[] allowedOrigins = [.. cfgDoc.RootElement.GetProperty("allowedOrigins").EnumerateArray().Select(e => e.GetString() ?? string.Empty)];
                string[] expectedOrigins = string.Equals(expectedPagesOrigin, HostedComposerOrigin, StringComparison.Ordinal)
                    ? [HostedComposerOrigin]
                    : [expectedPagesOrigin, HostedComposerOrigin];
                Assert.Equal(expectedOrigins, allowedOrigins);
            }
        }
    }

    private async Task VerifyLandingPageAsync(PlainStaticSiteServer server, string expectedBaseEncoded, string expectedVersion)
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
            var externalRequests = new List<string>();

            page.Console += (_, msg) =>
            {
                if (msg.Type == "error")
                {
                    consoleErrors.Add(msg.Text);
                }
            };
            page.PageError += (_, err) => pageErrors.Add(err);
            page.Request += (_, req) =>
            {
                if (!req.Url.StartsWith(server.SiteOrigin + "/", StringComparison.Ordinal))
                {
                    externalRequests.Add(req.Url);
                }
            };
            await page.ExposeFunctionAsync("__reportCspViolation", (string detail) => cspViolations.Add(detail)).ConfigureAwait(true);
            await page.AddInitScriptAsync("""
                document.addEventListener("securitypolicyviolation", (e) => {
                  window.__reportCspViolation(`${e.violatedDirective}: ${e.blockedURI}`);
                });
                """).ConfigureAwait(true);

            IResponse? response = await page.GotoAsync(server.LandingPageUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            Assert.NotNull(response);
            Assert.Equal(200, response.Status);
            AssertNoCustomHostingHeaders(response.Headers, "landing page");

            Assert.Equal(0, await page.Locator("script").CountAsync().ConfigureAwait(true));
            Assert.Equal(0, await page.Locator("style").CountAsync().ConfigureAwait(true));
            Assert.Equal(0, await page.Locator("[style]").CountAsync().ConfigureAwait(true));

            string rawHtml = await response.TextAsync().ConfigureAwait(true);
            Assert.DoesNotContain("{{VERSION", rawHtml, StringComparison.Ordinal);
            Assert.DoesNotContain("{{SITE_BASE_URL", rawHtml, StringComparison.Ordinal);

            string[] hrefs = await page.Locator("a[href]").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href') || '')").ConfigureAwait(true);

            string[] expectedDeepLinks =
            [
                $"./composer/?renderer={expectedBaseEncoded}%2Fblazor-composer%2F",
                $"./composer/?renderer={expectedBaseEncoded}%2Fblazor-composer%2F%3Fpreset%3Dcomposer",
                $"./composer/?renderer={expectedBaseEncoded}%2Favalonia-composer%2F",
                $"./composer/?renderer={expectedBaseEncoded}%2Favalonia-composer%2F%3Fpreset%3Dcomposer",
            ];
            foreach (string deepLink in expectedDeepLinks)
            {
                Assert.Contains(deepLink, hrefs);
            }

            foreach (string relativeLink in new[] { "./playground/", "./composer/", "./blazor-composer/", "./avalonia-composer/", "./catalogs/basic/v1/catalog.json" })
            {
                Assert.Contains(relativeLink, hrefs);
                string resolvedUrl = $"{server.LandingPageUrl}{relativeLink[2..]}";
                IAPIResponse linkResp = await context.APIRequest.GetAsync(resolvedUrl).ConfigureAwait(true);
                Assert.Equal(200, linkResp.Status);
            }

            Assert.Contains("https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/getting-started.md", hrefs);
            Assert.Contains("https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/custom-catalogs.md", hrefs);
            Assert.Contains("https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/theming.md", hrefs);
            Assert.Contains("https://github.com/peterblazejewicz/blazejewicz.a2ui/blob/main/docs/composer-dx.md", hrefs);

            JsonElement[] images = await page.Locator("img[src]").EvaluateAllAsync<JsonElement[]>(
                "els => els.map(e => ({ src: e.getAttribute('src') || '', complete: e.complete, naturalWidth: e.naturalWidth }))"
            ).ConfigureAwait(true);
            Assert.True(images.Length >= 4, $"Expected at least 4 showcase img[src] elements on landing page, found {images.Length}.");
            foreach (JsonElement img in images)
            {
                string src = img.GetProperty("src").GetString() ?? string.Empty;
                bool complete = img.GetProperty("complete").GetBoolean();
                int naturalWidth = img.GetProperty("naturalWidth").GetInt32();
                Assert.StartsWith("./images/", src, StringComparison.Ordinal);
                Assert.True(complete && naturalWidth > 0, $"Showcase image '{src}' failed to decode (complete={complete}, naturalWidth={naturalWidth}).");
                IAPIResponse imgResp = await context.APIRequest.GetAsync($"{server.LandingPageUrl}{src[2..]}").ConfigureAwait(true);
                Assert.Equal(200, imgResp.Status);
            }

            string bodyText = await page.Locator("body").InnerTextAsync().ConfigureAwait(true);
            foreach (string expectedToken in new[]
            {
                expectedVersion,
                "0.2.0-preview.1",
                "tools/pack.sh --local",
                "tools/pack.ps1 -Local",
                "dotnet pack -o ./artifacts/local-feed",
                $"dotnet add package Blazejewicz.A2Ui.Blazor --version {expectedVersion}-local.",
                $"dotnet add package Blazejewicz.A2Ui.Avalonia --version {expectedVersion}-local.",
                "Core included transitively",
                "canvas",
                "ARIA",
                "WCAG 2.2 AA",
            })
            {
                Assert.Contains(expectedToken, bodyText, StringComparison.Ordinal);
            }
            Assert.DoesNotContain("dotnet add package Blazejewicz.A2Ui.Core", bodyText, StringComparison.Ordinal);

            Assert.Empty(externalRequests);
            Assert.Empty(cspViolations);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);
        }
    }

    private async Task VerifyPlaygroundAsync(PlainStaticSiteServer server)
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
            var externalRequests = new List<string>();

            page.Console += (_, msg) =>
            {
                if (msg.Type == "error")
                {
                    consoleErrors.Add(msg.Text);
                }
            };
            page.PageError += (_, err) => pageErrors.Add(err);
            page.Request += (_, req) =>
            {
                if (!req.Url.StartsWith(server.SiteOrigin + "/", StringComparison.Ordinal)
                    && !req.Url.StartsWith("data:", StringComparison.Ordinal)
                    && !req.Url.StartsWith("blob:", StringComparison.Ordinal))
                {
                    externalRequests.Add(req.Url);
                }
            };
            await page.ExposeFunctionAsync("__reportCspViolation", (string detail) => cspViolations.Add(detail)).ConfigureAwait(true);
            await page.AddInitScriptAsync("""
                document.addEventListener("securitypolicyviolation", (e) => {
                  window.__reportCspViolation(`${e.violatedDirective}: ${e.blockedURI}`);
                });
                """).ConfigureAwait(true);

            IResponse? response = await page.GotoAsync($"{server.LandingPageUrl}playground/", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            Assert.NotNull(response);
            Assert.Equal(200, response.Status);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "A2UI Blazor Playground" })).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30000 }).ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Login Form" })).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30000 }).ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Welcome back" })).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30000 }).ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "All (79)" })).ToBeAttachedAsync().ConfigureAwait(true);
            Assert.Empty(externalRequests);
            Assert.Empty(cspViolations);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);
        }

        IBrowserContext payloadContext = await fixture.Browser.NewContextAsync(
            new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 900 } }
        ).ConfigureAwait(true);
        await using (payloadContext.ConfigureAwait(true))
        {
            IPage page = await payloadContext.NewPageAsync().ConfigureAwait(true);
            var consoleErrors = new List<string>();
            var pageErrors = new List<string>();
            var cspViolations = new List<string>();
            var externalRequests = new List<string>();

            page.Console += (_, msg) =>
            {
                if (msg.Type == "error")
                {
                    consoleErrors.Add(msg.Text);
                }
            };
            page.PageError += (_, err) => pageErrors.Add(err);
            page.Request += (_, req) =>
            {
                if (!req.Url.StartsWith(server.SiteOrigin + "/", StringComparison.Ordinal)
                    && !req.Url.StartsWith("data:", StringComparison.Ordinal)
                    && !req.Url.StartsWith("blob:", StringComparison.Ordinal))
                {
                    externalRequests.Add(req.Url);
                }
            };
            await page.ExposeFunctionAsync("__reportCspViolation", (string detail) => cspViolations.Add(detail)).ConfigureAwait(true);
            await page.AddInitScriptAsync("""
                document.addEventListener("securitypolicyviolation", (e) => {
                  window.__reportCspViolation(`${e.violatedDirective}: ${e.blockedURI}`);
                });
                """).ConfigureAwait(true);

            const string PayloadJson = """[{"version":"1.0","createSurface":{"surfaceId":"pg-hash","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},{"version":"1.0","updateComponents":{"surfaceId":"pg-hash","components":[{"id":"root","component":"Text","text":"FromHashStaticSite"}]}}]""";
            string token = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(PayloadJson));
            IResponse? response = await page.GotoAsync($"{server.LandingPageUrl}playground/#payload={token}", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            Assert.NotNull(response);
            Assert.Equal(200, response.Status);
            await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "All (79)" })).ToBeAttachedAsync(new LocatorAssertionsToBeAttachedOptions { Timeout = 30000 }).ConfigureAwait(true);
            await Assertions.Expect(page.GetByText("FromHashStaticSite")).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30000 }).ConfigureAwait(true);
            Assert.Equal(0, await page.Locator(".gallery-payload-error").CountAsync().ConfigureAwait(true));
            Assert.Empty(externalRequests);
            Assert.Empty(cspViolations);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);
        }
    }

    private async Task VerifySameOriginComposerAsync(PlainStaticSiteServer server)
    {
        string rendererUrl = $"{server.LandingPageUrl}blazor-composer/";
        string targetUrl = $"{server.LandingPageUrl}composer/?renderer={Uri.EscapeDataString(rendererUrl)}";
        string sameOriginConfigJson = $$"""{"allowedOrigins":["{{server.SiteOrigin}}","{{HostedComposerOrigin}}"]}""";

        IBrowserContext context = await fixture.Browser.NewContextAsync(
            new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 900 } }
        ).ConfigureAwait(true);
        await using (context.ConfigureAwait(true))
        {
            await context.RouteAsync("**/composer-config.json", route =>
                route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = sameOriginConfigJson,
                })
            ).ConfigureAwait(true);

            IPage page = await context.NewPageAsync().ConfigureAwait(true);
            var consoleErrors = new List<string>();
            var pageErrors = new List<string>();
            var trackerRequests = new List<string>();

            page.Console += (_, msg) =>
            {
                if (msg.Type == "error")
                {
                    consoleErrors.Add(msg.Text);
                }
            };
            page.PageError += (_, err) => pageErrors.Add(err);
            page.Request += (_, req) =>
            {
                if (req.Url.Contains("googletagmanager.com", StringComparison.OrdinalIgnoreCase)
                    || req.Url.Contains("google-analytics.com", StringComparison.OrdinalIgnoreCase))
                {
                    trackerRequests.Add(req.Url);
                }
            };

            await page.GotoAsync(targetUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }).ConfigureAwait(true);

            ILocator demosLink = page.Locator("a[href$='/demos'], a[href='/demos']").First;
            await demosLink.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 30000 }).ConfigureAwait(true);
            await demosLink.ClickAsync().ConfigureAwait(true);

            await page.WaitForFunctionAsync("() => document.querySelectorAll('.demo-card').length >= 5", null, new PageWaitForFunctionOptions { Timeout = 30000 }).ConfigureAwait(true);
            Assert.Equal(0, await page.Locator("#allow-origin-btn").CountAsync().ConfigureAwait(true));

            // Direct nested route load exercises composer/404.html SPA fallback with subpath <base href>.
            await page.GotoAsync($"{server.LandingPageUrl}composer/demos", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }).ConfigureAwait(true);
            await page.Locator("a[href$='/gallery'], a[href='/gallery']").First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 30000 }).ConfigureAwait(true);

            Assert.Empty(trackerRequests);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);
        }
    }

    private async Task VerifyDirectTopLevelNoticeAsync(PlainStaticSiteServer server, string hostSlug)
    {
        IBrowserContext context = await fixture.Browser.NewContextAsync().ConfigureAwait(true);
        await using (context.ConfigureAwait(true))
        {
            IPage page = await context.NewPageAsync().ConfigureAwait(true);
            var frameworkBinaryRequests = new List<string>();
            page.Request += (_, req) =>
            {
                string pathOnly = req.Url.Split('?')[0];
                if (pathOnly.Contains("/_framework/", StringComparison.Ordinal)
                    && (pathOnly.EndsWith(".wasm", StringComparison.OrdinalIgnoreCase)
                        || pathOnly.EndsWith(".wasm.gz", StringComparison.OrdinalIgnoreCase)
                        || pathOnly.EndsWith(".webcil", StringComparison.OrdinalIgnoreCase)
                        || pathOnly.EndsWith(".webcil.gz", StringComparison.OrdinalIgnoreCase)))
                {
                    frameworkBinaryRequests.Add(req.Url);
                }
            };

            var consoleErrors = new List<string>();
            var pageErrors = new List<string>();
            page.Console += (_, msg) =>
            {
                if (msg.Type == "error")
                {
                    consoleErrors.Add(msg.Text);
                }
            };
            page.PageError += (_, err) => pageErrors.Add(err);

            await page.GotoAsync($"{server.LandingPageUrl}{hostSlug}/", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            ILocator notice = page.Locator("#a2ui-standalone-notice");
            await Assertions.Expect(notice).ToBeVisibleAsync().ConfigureAwait(true);
            LocatorBoundingBoxResult? box = await notice.BoundingBoxAsync().ConfigureAwait(true);
            Assert.NotNull(box);
            Assert.InRange(box.Y, 0, 300);
            string[] links = await notice.Locator("a[href]").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href') || '')").ConfigureAwait(true);
            Assert.Contains("../composer/", links);
            Assert.Contains("../playground/", links);
            Assert.Empty(frameworkBinaryRequests);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);
        }
    }

    private async Task VerifyUntrustedOriginRejectedAsync(PlainStaticSiteServer server, string hostSlug)
    {
        IBrowserContext attackerContext = await fixture.Browser.NewContextAsync().ConfigureAwait(true);
        await using (attackerContext.ConfigureAwait(true))
        {
            IPage attackerPage = await attackerContext.NewPageAsync().ConfigureAwait(true);
            await attackerPage.GotoAsync(server.GetAttackerUrl(hostSlug), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            await attackerPage.EvaluateAsync("() => window.__trySpoof()").ConfigureAwait(true);
            await attackerPage.WaitForTimeoutAsync(1000).ConfigureAwait(true);
            int received = await attackerPage.EvaluateAsync<int>("() => window.__receivedFromVictim.length").ConfigureAwait(true);
            Assert.Equal(0, received);
        }
    }

    private async Task VerifyTrustedComposerFlowAsync(PlainStaticSiteServer server, string siteDir, string hostSlug)
    {
        bool isBlazor = string.Equals(hostSlug, "blazor-composer", StringComparison.Ordinal);
        string hostBaseUrl = $"{server.LandingPageUrl}{hostSlug}/";
        string harnessConfigJson = $$"""{"allowedOrigins":["{{server.HarnessOrigin}}"]}""";

        IBrowserContext context = await fixture.Browser.NewContextAsync(
            new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 900 } }
        ).ConfigureAwait(true);
        await using (context.ConfigureAwait(true))
        {
            // Override only composer-config.json so the runtime bridge allows the loopback harness
            // while every HTML/CSS/JS/WASM/webcil/catalog asset streams unmodified from PlainStaticSiteServer.
            await context.RouteAsync("**/composer-config.json", route =>
                route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = harnessConfigJson,
                })
            ).ConfigureAwait(true);

            IPage page = await context.NewPageAsync().ConfigureAwait(true);
            var consoleErrors = new List<string>();
            var pageErrors = new List<string>();
            var cspViolations = new List<string>();
            var headerViolations = new ConcurrentBag<string>();
            var pendingFrameworkSizeTasks = new ConcurrentBag<Task<long>>();
            var pendingTotalSizeTasks = new ConcurrentBag<Task<long>>();
            var gzipFrameworkUrls = new ConcurrentBag<string>();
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

            page.Response += (_, resp) =>
            {
                if (!resp.Url.StartsWith(hostBaseUrl, StringComparison.Ordinal))
                {
                    return;
                }

                string urlPath = resp.Url.Split('?')[0];
                if (urlPath.Equals(hostBaseUrl, StringComparison.Ordinal)
                    || urlPath.EndsWith("/index.html", StringComparison.OrdinalIgnoreCase))
                {
                    CollectCustomHostingHeaderViolations(resp.Headers, $"{hostSlug} index.html", headerViolations);
                }

                if (resp.Headers.TryGetValue("content-encoding", out string? enc) && enc.Contains("br", StringComparison.OrdinalIgnoreCase))
                {
                    Interlocked.Increment(ref brotliResponses);
                }

                Task<long> sizeTask = GetResponseBodySizeAsync(resp);
                pendingTotalSizeTasks.Add(sizeTask);
                if (urlPath.Contains("/_framework/", StringComparison.Ordinal))
                {
                    pendingFrameworkSizeTasks.Add(sizeTask);
                    if (urlPath.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) && resp.Ok)
                    {
                        gzipFrameworkUrls.Add(urlPath);
                    }
                }
            };

            IFrameLocator frame = page.FrameLocator("#renderer");

            await page.GotoAsync(server.GetHarnessUrl(hostSlug), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            JsonElement ready = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
            Assert.True(ready.GetProperty("supportsHighlight").GetBoolean());
            await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "fluent2").ConfigureAwait(true);

            long totalHostTransferBytes = (await Task.WhenAll(pendingTotalSizeTasks.ToArray()).ConfigureAwait(true)).Sum();
            long frameworkTransferBytes = (await Task.WhenAll(pendingFrameworkSizeTasks.ToArray()).ConfigureAwait(true)).Sum();
            string[] uniqueGzipUrls = [.. gzipFrameworkUrls.Distinct(StringComparer.Ordinal)];
            Assert.NotEmpty(uniqueGzipUrls);
            Assert.Contains(uniqueGzipUrls, static u => u.EndsWith(".wasm.gz", StringComparison.OrdinalIgnoreCase));

            long frameworkUncompressedBytes = frameworkTransferBytes;
            foreach (string gzUrl in uniqueGzipUrls)
            {
                string relGz = gzUrl[hostBaseUrl.Length..];
                string diskGz = Path.Combine(siteDir, hostSlug, relGz.Replace('/', Path.DirectorySeparatorChar));
                string diskRaw = diskGz[..^3];
                if (File.Exists(diskGz) && File.Exists(diskRaw))
                {
                    frameworkUncompressedBytes += new FileInfo(diskRaw).Length - new FileInfo(diskGz).Length;
                }
            }

            double frameworkReduction = frameworkUncompressedBytes > 0
                ? 1.0 - ((double)frameworkTransferBytes / frameworkUncompressedBytes)
                : 0;
            long frameworkBudget = isBlazor ? BlazorGzipBudgetBytes : AvaloniaGzipBudgetBytes;
            long totalHostBudget = isBlazor ? BlazorTotalHostBudgetBytes : AvaloniaGzipBudgetBytes;
            Console.WriteLine($"[PAGES GZIP SIZE] {hostSlug} _framework: {frameworkTransferBytes:N0} / {frameworkUncompressedBytes:N0} ({frameworkReduction:P1} reduction, .gz files: {uniqueGzipUrls.Length}); total host: {totalHostTransferBytes:N0}; Brotli: {brotliResponses}");
            Assert.Equal(0, brotliResponses);
            Assert.True(frameworkTransferBytes > 0 && frameworkTransferBytes <= frameworkBudget,
                $"Expected {hostSlug} plain-static gzip _framework cold-start <= {frameworkBudget:N0} bytes, got {frameworkTransferBytes:N0}.");
            Assert.True(frameworkReduction >= 0.55,
                $"Expected >= 55% _framework cold-start transfer reduction for {hostSlug}, got {frameworkReduction:P1}.");
            Assert.True(totalHostTransferBytes <= totalHostBudget,
                $"Expected {hostSlug} total host plain-static transfer <= {totalHostBudget:N0} bytes, got {totalHostTransferBytes:N0}.");

            await SendToRendererAsync(page, """{"type":"GET_CATALOG"}""").ConfigureAwait(true);
            JsonElement catalog = await WaitForMessageTypeAsync(page, ComposerMessageTypes.A2UiCatalog, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
            Assert.True(catalog.GetProperty("payload").TryGetProperty("catalogId", out _));

            await SendToRendererAsync(page, """{"type":"GET_DEMOS"}""").ConfigureAwait(true);
            JsonElement demos = await WaitForMessageTypeAsync(page, ComposerMessageTypes.Demos, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
            JsonElement demosPayload = demos.GetProperty("payload");
            Assert.Equal(5, demosPayload.GetArrayLength());
            string[] demoNames = [.. demosPayload.EnumerateArray().Select(d => d.GetProperty("name").GetString()!)];
            foreach (string expectedName in s_expectedDemoNames)
            {
                Assert.Contains(expectedName, demoNames);
            }

            await SendToRendererAsync(page, """{"type":"GET_COMPONENT_USAGES"}""").ConfigureAwait(true);
            JsonElement usages = await WaitForMessageTypeAsync(page, ComposerMessageTypes.ComponentUsages, TimeSpan.FromSeconds(5)).ConfigureAwait(true);
            JsonElement usagesPayload = usages.GetProperty("payload");
            Assert.Equal(BasicCatalogSchemaLoader.ComponentNames.Count, usagesPayload.EnumerateObject().Count());
            foreach (string component in BasicCatalogSchemaLoader.ComponentNames)
            {
                Assert.True(usagesPayload.TryGetProperty(component, out _), $"Missing component usage '{component}' on {hostSlug}.");
            }

            await ClearMessagesAsync(page).ConfigureAwait(true);
            string renderId = $"{hostSlug}-all18";
            await SendToRendererAsync(page, ComposerE2ePayloads.BuildAll18ComponentsRenderJson(renderId)).ConfigureAwait(true);
            JsonElement renderOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
            Assert.Equal(renderId, renderOk.GetProperty("renderId").GetString());
            JsonElement resize = await WaitForMessageTypeAsync(page, ComposerMessageTypes.SurfaceResize, TimeSpan.FromSeconds(8)).ConfigureAwait(true);
            Assert.True(resize.GetProperty("payload").GetProperty("contentReady").GetBoolean());
            Assert.True(resize.GetProperty("payload").GetProperty("height").GetInt32() > 32);

            await SendToRendererAsync(page, """{"type":"SET_THEME","payload":{"theme":"dark"}}""").ConfigureAwait(true);
            if (isBlazor)
            {
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-theme", "dark").ConfigureAwait(true);
            }

            await SendToRendererAsync(page, """{"type":"SET_THEME","payload":{"theme":"light"}}""").ConfigureAwait(true);
            if (isBlazor)
            {
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-theme", "light").ConfigureAwait(true);
            }

            await ClearMessagesAsync(page).ConfigureAwait(true);
            await SendToRendererAsync(page, $$$"""
                {
                  "type": "RENDER_A2UI",
                  "renderId": "{{{hostSlug}}}-hl",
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
            JsonElement hlOk = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RenderSuccess, TimeSpan.FromSeconds(10)).ConfigureAwait(true);
            Assert.Equal($"{hostSlug}-hl", hlOk.GetProperty("renderId").GetString());

            await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"title","label":"<b>Title</b>"}}""").ConfigureAwait(true);
            if (isBlazor)
            {
                ILocator s1Title = frame.Locator("[data-a2ui-surface-id='s1'] [data-a2ui-id='title']");
                ILocator s2Title = frame.Locator("[data-a2ui-surface-id='s2'] [data-a2ui-id='title']");
                ILocator s2Note = frame.Locator("[data-a2ui-surface-id='s2'] [data-a2ui-id='note']");
                await Assertions.Expect(s2Title).ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);
                await Assertions.Expect(s2Title).ToHaveAttributeAsync("data-a2ui-highlight-label", "<b>Title</b>").ConfigureAwait(true);
                await Assertions.Expect(s1Title).Not.ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);
                Assert.Equal(0, await frame.Locator("b").CountAsync().ConfigureAwait(true));

                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"note"}}""").ConfigureAwait(true);
                await Assertions.Expect(s2Note).ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);
                await Assertions.Expect(s2Title).Not.ToHaveAttributeAsync("data-a2ui-highlighted", "true").ConfigureAwait(true);

                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"missing","componentId":"note"}}""").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("[data-a2ui-highlighted='true']")).ToHaveCountAsync(0).ConfigureAwait(true);

                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":null}""").ConfigureAwait(true);
                await Assertions.Expect(frame.Locator("[data-a2ui-highlighted='true']")).ToHaveCountAsync(0).ConfigureAwait(true);
            }
            else
            {
                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"note"}}""").ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"missing","componentId":"note"}}""").ConfigureAwait(true);
                await SendToRendererAsync(page, """{"type":"HIGHLIGHT_COMPONENT","payload":null}""").ConfigureAwait(true);
                await page.WaitForTimeoutAsync(200).ConfigureAwait(true);
            }

            await page.GotoAsync(server.GetHarnessUrl(hostSlug, "composer"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            JsonElement composerReady = await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
            Assert.True(composerReady.GetProperty("supportsHighlight").GetBoolean());
            await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "composer").ConfigureAwait(true);
            await SendToRendererAsync(page, """{"type":"SET_THEME","payload":{"theme":"dark"}}""").ConfigureAwait(true);
            await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "composer").ConfigureAwait(true);
            if (isBlazor)
            {
                await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-theme", "dark").ConfigureAwait(true);
            }

            await page.GotoAsync(server.GetHarnessUrl(hostSlug, "unknown"), new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            await WaitForMessageTypeAsync(page, ComposerMessageTypes.RendererReady, TimeSpan.FromSeconds(45)).ConfigureAwait(true);
            await Assertions.Expect(frame.Locator("html")).ToHaveAttributeAsync("data-a2ui-preset", "fluent2").ConfigureAwait(true);

            Assert.Equal(0, brotliResponses);
            Assert.Empty(headerViolations);
            Assert.Empty(cspViolations);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);
        }
    }

    private static void CollectCustomHostingHeaderViolations(IReadOnlyDictionary<string, string> headers, string label, ConcurrentBag<string> violations)
    {
        foreach (string forbidden in new[]
        {
            "content-security-policy",
            "cross-origin-opener-policy",
            "cross-origin-embedder-policy",
            "x-content-type-options",
        })
        {
            if (headers.ContainsKey(forbidden))
            {
                violations.Add($"Unexpected custom HTTP header '{forbidden}' on {label}.");
            }
        }

        if (headers.TryGetValue("content-encoding", out string? encoding) && encoding.Contains("br", StringComparison.OrdinalIgnoreCase))
        {
            violations.Add($"Unexpected Brotli content-encoding '{encoding}' on {label}.");
        }
    }

    private static void AssertNoCustomHostingHeaders(IReadOnlyDictionary<string, string> headers, string label)
    {
        var violations = new ConcurrentBag<string>();
        CollectCustomHostingHeaderViolations(headers, label, violations);
        Assert.Empty(violations);
    }

    private static (string SiteDir, bool OwnsTempDir) ResolveOrAssembleSite()
    {
        string? envSiteDir = Environment.GetEnvironmentVariable("A2UI_PAGES_SITE_DIR");
        if (!string.IsNullOrWhiteSpace(envSiteDir))
        {
            string fullEnvDir = Path.GetFullPath(envSiteDir);
            if (!Directory.Exists(fullEnvDir))
            {
                throw new DirectoryNotFoundException($"A2UI_PAGES_SITE_DIR was set, but directory does not exist: '{fullEnvDir}'");
            }

            return (fullEnvDir, false);
        }

        string repoRoot = FindRepoRoot();
        string avaloniaWwwroot = Path.Combine(repoRoot, "samples", "A2Ui.Avalonia.Composer.Host", "bin", "Release", "net10.0-browser", "publish", "wwwroot");
        if (!Directory.Exists(avaloniaWwwroot))
        {
            Assert.Skip("Avalonia WASM publish output not found. Install wasm-tools-net10 and publish samples/A2Ui.Avalonia.Composer.Host first.");
        }

        string blazorWwwroot = Path.Combine(repoRoot, "samples", "A2Ui.Blazor.Composer.Host", "bin", "Release", "net10.0", "publish", "wwwroot");
        if (!Directory.Exists(blazorWwwroot))
        {
            Assert.Skip("Blazor WASM publish output not found. Publish samples/A2Ui.Blazor.Composer.Host first.");
        }

        string playgroundWwwroot = Path.Combine(repoRoot, "samples", "A2Ui.Blazor.Gallery.Client", "bin", "Release", "net10.0", "publish", "wwwroot");
        if (!Directory.Exists(playgroundWwwroot))
        {
            Assert.Skip("Playground WASM publish output not found. Run tools/assemble-pages.{ps1,sh} or publish samples/A2Ui.Blazor.Gallery.Client first.");
        }

        string galleryAssembly = Path.Combine(repoRoot, "samples", "A2Ui.Blazor.Gallery", "bin", "Release", "net10.0", "A2Ui.Blazor.Gallery.dll");
        if (!File.Exists(galleryAssembly))
        {
            Assert.Skip("A2Ui.Blazor.Gallery Release build output not found. Build samples/A2Ui.Blazor.Gallery in Release or run tools/assemble-pages.{ps1,sh} first.");
        }

        string composerIndex = Path.Combine(repoRoot, ".composer-src", "shell", "dist", "a2ui-composer-pages", "browser", "index.html");
        if (!File.Exists(composerIndex))
        {
            Assert.Skip("Same-origin Composer bundle not found. Run tools/assemble-pages.ps1 -BuildComposer (or tools/assemble-pages.sh --build-composer) first, or set A2UI_PAGES_SITE_DIR.");
        }

        string tempDir = Path.Combine(Path.GetTempPath(), "a2ui-pages-smoke-" + Guid.NewGuid().ToString("N"));
        ProcessStartInfo psi;
        if (OperatingSystem.IsWindows())
        {
            string scriptPath = Path.Combine(repoRoot, "tools", "assemble-pages.ps1");
            string shell = FindOnPath("pwsh.exe") ?? "powershell.exe";
            psi = new ProcessStartInfo(shell)
            {
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(scriptPath);
            psi.ArgumentList.Add("-Output");
            psi.ArgumentList.Add(tempDir);
            psi.ArgumentList.Add("-SkipPublish");
        }
        else
        {
            string scriptPath = Path.Combine(repoRoot, "tools", "assemble-pages.sh");
            psi = new ProcessStartInfo("bash")
            {
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add(scriptPath);
            psi.ArgumentList.Add("--output");
            psi.ArgumentList.Add(tempDir);
            psi.ArgumentList.Add("--skip-publish");
        }

        using Process proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start site assembly script.");
        Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = proc.StandardError.ReadToEndAsync();
        proc.WaitForExit();
        string stdout = stdoutTask.GetAwaiter().GetResult();
        string stderr = stderrTask.GetAwaiter().GetResult();
        if (proc.ExitCode != 0)
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }

            throw new InvalidOperationException($"assemble-pages failed (exit {proc.ExitCode}):\n{stdout}\n{stderr}");
        }

        return (tempDir, true);
    }

    private static string? FindOnPath(string executableName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(pathEnv))
        {
            return null;
        }

        foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(dir, executableName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string ReadVersionPrefix(string repoRoot)
    {
        XDocument props = XDocument.Load(Path.Combine(repoRoot, "Directory.Build.props"));
        string? value = props.Descendants("VersionPrefix").FirstOrDefault()?.Value.Trim();
        Assert.False(string.IsNullOrWhiteSpace(value), "Directory.Build.props must declare <VersionPrefix>.");
        return value;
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

        string json = await page.EvaluateAsync<string>(
            "(msgType) => { const list = window.__composerMessages.filter(m => m && m.type === msgType); return JSON.stringify(list[list.length - 1]); }",
            type
        ).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
