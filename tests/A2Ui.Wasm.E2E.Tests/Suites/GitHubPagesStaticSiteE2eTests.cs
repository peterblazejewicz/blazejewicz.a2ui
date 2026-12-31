using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.TestHelpers;
using Blazejewicz.A2Ui.Wasm.E2E.Tests.Fixtures;
using Deque.AxeCore.Commons;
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
    private const string WorkspacePreview = "a2ui-composer-workspace a2ui-composer-guest-frame";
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
        string expectedVersion = ReadMsBuildProperty(repoRoot, "Directory.Build.props", "VersionPrefix");

        try
        {
            PlainStaticSiteServer server = await PlainStaticSiteServer.StartAsync(siteDir).ConfigureAwait(true);
            await using (server.ConfigureAwait(true))
            {
                await this.VerifyUnmodifiedSiteArtifactsAsync(server, siteDir, repoRoot, expectedPagesOrigin).ConfigureAwait(true);
                await this.VerifySiteHeadersAsync(server, expectedVersion).ConfigureAwait(true);
                await this.VerifyLandingPageAsync(server, repoRoot, expectedBaseEncoded, expectedVersion).ConfigureAwait(true);
                await this.VerifyPlaygroundAsync(server).ConfigureAwait(true);
                await this.VerifySameOriginComposerAsync(server, siteDir, expectedBaseUrl).ConfigureAwait(true);

                foreach (string hostSlug in new[] { "blazor-composer", "avalonia-composer" })
                {
                    await this.VerifyDirectTopLevelNoticeAsync(server, hostSlug, expectedBaseEncoded).ConfigureAwait(true);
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
        foreach (string sharedFile in new[]
        {
            "css/site.css",
            "css/site-shared.css",
            "fonts/inter-latin-wght-normal.woff2",
            "fonts/inter-latin-ext-wght-normal.woff2",
            "fonts/inter-LICENSE.txt",
            "fonts/jetbrains-mono-latin-wght-normal.woff2",
            "fonts/jetbrains-mono-latin-ext-wght-normal.woff2",
            "fonts/jetbrains-mono-LICENSE.txt",
        })
        {
            Assert.True(File.Exists(Path.Combine(siteDir, sharedFile)), $"Missing {sharedFile} in assembled site.");
        }

        Assert.True(File.Exists(Path.Combine(siteDir, "playground", "index.html")), "Missing playground/index.html in assembled site.");
        Assert.Empty(Directory.GetFiles(Path.Combine(siteDir, "playground"), "playground.html*"));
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

    private async Task VerifySiteHeadersAsync(PlainStaticSiteServer server, string expectedVersion)
    {
        (string Path, string Root, string? CurrentLink)[] pages =
        [
            ("index.html", "./", "Overview"),
            ("playground/index.html", "../", "Playground"),
            ("composer/index.html", "../", "Composer"),
            ("composer/404.html", "../", "Composer"),
            ("blazor-composer/index.html", "../", null),
            ("avalonia-composer/index.html", "../", null),
        ];

        // Scripts stay off, so this reads each page as assembled and starts no app.
        IBrowserContext context = await fixture.Browser.NewContextAsync(
            new BrowserNewContextOptions { JavaScriptEnabled = false }
        ).ConfigureAwait(true);
        await using (context.ConfigureAwait(true))
        {
            IPage page = await context.NewPageAsync().ConfigureAwait(true);
            foreach ((string path, string root, string? currentLink) in pages)
            {
                // Composer's own fonts come from another site, so this does not wait for them.
                IResponse? response = await page.GotoAsync(
                    $"{server.LandingPageUrl}{path}",
                    new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }
                ).ConfigureAwait(true);
                Assert.NotNull(response);
                Assert.DoesNotContain("{{", await response.TextAsync().ConfigureAwait(true), StringComparison.Ordinal);

                string iconUrl = await page.Locator("link[rel='icon']").EvaluateAsync<string>("el => el.href").ConfigureAwait(true);
                IAPIResponse iconResponse = await context.APIRequest.GetAsync(iconUrl).ConfigureAwait(true);
                Assert.Equal(200, iconResponse.Status);
                Assert.Equal("image/svg+xml", iconResponse.Headers["content-type"]);

                ILocator header = page.Locator(".site-header");
                await Assertions.Expect(header).ToHaveCountAsync(1).ConfigureAwait(true);
                await Assertions.Expect(header.Locator(".site-version")).ToHaveTextAsync(expectedVersion).ConfigureAwait(true);
                await Assertions.Expect(header.Locator(".site-name")).ToHaveAttributeAsync("href", root).ConfigureAwait(true);

                string[] links = await header.Locator("nav a").EvaluateAllAsync<string[]>(
                    "els => els.map(e => `${e.textContent}: ${e.getAttribute('href')}`)"
                ).ConfigureAwait(true);
                string[] expectedLinks =
                [
                    $"Overview: {root}",
                    $"Playground: {root}playground/",
                    $"Composer: {root}composer/",
                    $"Docs: {root}#docs",
                    "GitHub: https://github.com/peterblazejewicz/blazejewicz.a2ui",
                ];
                Assert.Equal(expectedLinks, links);

                string[] currentLinks = await header.Locator("[aria-current]").EvaluateAllAsync<string[]>(
                    "els => els.map(e => `${e.textContent}: ${e.getAttribute('aria-current')}`)"
                ).ConfigureAwait(true);
                string[] expectedCurrentLinks = currentLink is null ? [] : [$"{currentLink}: page"];
                Assert.Equal(expectedCurrentLinks, currentLinks);
            }
        }
    }

    private async Task VerifyLandingPageAsync(PlainStaticSiteServer server, string repoRoot, string expectedBaseEncoded, string expectedVersion)
    {
        const string ComposerCsproj = "src/A2Ui.Composer/A2Ui.Composer.csproj";
        string expectedComposerVersion = $"{ReadMsBuildProperty(repoRoot, ComposerCsproj, "VersionPrefix")}-{ReadMsBuildProperty(repoRoot, ComposerCsproj, "VersionSuffix")}";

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

            string[] hrefs = await page.Locator("a[href]").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href') || '')").ConfigureAwait(true);

            (string Name, string Href)[] expectedDeepLinks =
            [
                ("Fluent 2, Blazor in Composer", $"./composer/?renderer={expectedBaseEncoded}%2Fblazor-composer%2F"),
                ("Composer look, Blazor in Composer", $"./composer/?renderer={expectedBaseEncoded}%2Fblazor-composer%2F%3Fpreset%3Dcomposer"),
                ("Fluent 2, Avalonia in Composer", $"./composer/?renderer={expectedBaseEncoded}%2Favalonia-composer%2F"),
                ("Composer look, Avalonia in Composer", $"./composer/?renderer={expectedBaseEncoded}%2Favalonia-composer%2F%3Fpreset%3Dcomposer"),
            ];
            foreach ((string name, string href) in expectedDeepLinks)
            {
                await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = name, Exact = true })).ToHaveAttributeAsync("href", href).ConfigureAwait(true);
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
                expectedComposerVersion,
                "tools/pack.sh --local",
                "tools/pack.ps1 -Local",
                "dotnet pack src/A2Ui.Composer -o ./artifacts/local-feed",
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
            Assert.DoesNotContain("--source", bodyText, StringComparison.Ordinal);

            string gettingStarted = await File.ReadAllTextAsync(Path.Combine(repoRoot, "docs", "getting-started.md")).ConfigureAwait(true);
            string[] expectedFeeds = ReadFeedLines(gettingStarted);
            Assert.Equal(2, expectedFeeds.Length);
            Assert.Equal(expectedFeeds, ReadFeedLines(bodyText));

            ILocator main = page.GetByRole(AriaRole.Main);
            foreach (ILocator visibleOnArrival in new[]
            {
                main.GetByRole(AriaRole.Heading, new() { Level = 1 }),
                main.GetByText("A2UI is an open protocol where AI agents send UI as data, not code."),
                main.GetByRole(AriaRole.Link, new() { Name = "Open the Playground" }),
                main.GetByRole(AriaRole.Link, new() { Name = "Get started" }),
                main.GetByText("Pre-1.0 and not on nuget.org yet."),
            })
            {
                await Assertions.Expect(visibleOnArrival).ToBeInViewportAsync(new() { Ratio = 1 }).ConfigureAwait(true);
            }

            await VerifyFlightStatusPicturesAsync(page, repoRoot).ConfigureAwait(true);
            await VerifyAuthorNameFontAsync(page).ConfigureAwait(true);

            Assert.Empty(externalRequests);
            Assert.Empty(cspViolations);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);

            await AssertAccessibleInSystemThemesAsync(page, "landing page").ConfigureAwait(true);
            await AssertNoSidewaysScrollingAsync(page).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Compares every drawn flight screen and code panel with the upstream example they illustrate.
    /// </summary>
    private static async Task VerifyFlightStatusPicturesAsync(IPage page, string repoRoot)
    {
        string example = await File.ReadAllTextAsync(Path.Combine(repoRoot, "catalogs", "basic", "v1", "examples", "flight-status.json")).ConfigureAwait(true);
        using var document = JsonDocument.Parse(example);
        JsonElement[] messages = [.. document.RootElement.GetProperty("messages").EnumerateArray()];

        string[] expectedSteps = [.. messages.Select(static (message, index) => $"{index + 1} {message.EnumerateObject().Last().Name}")];
        Assert.Equal(expectedSteps, await page.Locator("main ol h3").AllInnerTextsAsync().ConfigureAwait(true));

        JsonElement flight = messages[2].GetProperty("updateDataModel").GetProperty("value");
        string number = Text("flightNumber");
        string route = $"{Text("origin")} \u2192 {Text("destination")}";
        string times = $"Departs {Date("departureTime", "h:mm tt")} Status {Text("status")} Arrives {Date("arrivalTime", "h:mm tt")}";

        string[] screens = [.. (await page.Locator(".flight").AllInnerTextsAsync().ConfigureAwait(true)).Select(static text => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))];
        string[] expectedScreens =
        [
            .. Enumerable.Repeat($"{route} {number} {times}", 4),
            $"{number} {Date("date", "ddd, MMM d")} {route} {times}",
        ];
        Assert.Equal(expectedScreens, screens);

        // Every line of the code panels is in the example. Lines with an ellipsis are shortened on purpose.
        string compactExample = RemoveWhitespace(example);
        string[] codeLines = [.. (await page.Locator(".diagram pre, main ol pre").AllInnerTextsAsync().ConfigureAwait(true))
            .SelectMany(static panel => panel.Split('\n'))
            .Where(static line => !line.Contains('\u2026', StringComparison.Ordinal))];
        Assert.Equal(12, codeLines.Length);
        Assert.All(codeLines, line => Assert.Contains(RemoveWhitespace(line).TrimEnd(','), compactExample, StringComparison.Ordinal));

        // Assistive technology gets the diagram as one image, and none of the drawn screens.
        ILocator diagram = page.GetByRole(AriaRole.Img, new()
        {
            Name = "One updateDataModel message updates the same flight screen in Blazor and Avalonia, in the browser and on the desktop.",
            Exact = true,
        });
        await Assertions.Expect(diagram).ToHaveCountAsync(1).ConfigureAwait(true);
        string accessibilityTree = await page.Locator("main").AriaSnapshotAsync().ConfigureAwait(true);
        Assert.DoesNotContain(route, accessibilityTree, StringComparison.Ordinal);
        Assert.DoesNotContain("Empty surface", accessibilityTree, StringComparison.Ordinal);
        Assert.DoesNotContain("Departs", accessibilityTree, StringComparison.Ordinal);

        await page.SetViewportSizeAsync(760, 900).ConfigureAwait(true);
        await Assertions.Expect(diagram).ToHaveCountAsync(0).ConfigureAwait(true);
        await page.SetViewportSizeAsync(761, 900).ConfigureAwait(true);
        await Assertions.Expect(diagram).ToBeVisibleAsync().ConfigureAwait(true);
        await page.SetViewportSizeAsync(1280, 900).ConfigureAwait(true);

        string Text(string name) => flight.GetProperty(name).GetString()!;

        string Date(string name, string format) =>
            DateTimeOffset.Parse(Text(name), CultureInfo.InvariantCulture).ToString(format, CultureInfo.InvariantCulture);

        static string RemoveWhitespace(string text) => string.Concat(text.Where(static ch => !char.IsWhiteSpace(ch)));
    }

    /// <summary>
    /// The author's name needs letters from both Inter files, so a missing file or range shows up as a second font.
    /// </summary>
    private static async Task VerifyAuthorNameFontAsync(IPage page)
    {
        await Assertions.Expect(page.GetByRole(AriaRole.Contentinfo).GetByRole(AriaRole.Link, new() { Name = "Piotr B\u0142a\u017Cejewicz", Exact = true })).ToBeVisibleAsync().ConfigureAwait(true);
        string[] interStates = await page.EvaluateAsync<string[]>(
            "async () => { await document.fonts.ready; return [...document.fonts].filter(f => f.family === 'Inter').map(f => f.status); }"
        ).ConfigureAwait(true);
        Assert.Equal(["loaded", "loaded"], interStates);

        ICDPSession devTools = await page.Context.NewCDPSessionAsync(page).ConfigureAwait(true);
        await devTools.SendAsync("DOM.enable").ConfigureAwait(true);
        await devTools.SendAsync("CSS.enable").ConfigureAwait(true);
        JsonElement? domTree = await devTools.SendAsync("DOM.getDocument").ConfigureAwait(true);
        JsonElement? authorNode = await devTools.SendAsync("DOM.querySelector", new Dictionary<string, object>
        {
            ["nodeId"] = domTree!.Value.GetProperty("root").GetProperty("nodeId").GetInt32(),
            ["selector"] = "footer p a",
        }).ConfigureAwait(true);
        JsonElement? usedFonts = await devTools.SendAsync("CSS.getPlatformFontsForNode", new Dictionary<string, object>
        {
            ["nodeId"] = authorNode!.Value.GetProperty("nodeId").GetInt32(),
        }).ConfigureAwait(true);
        JsonElement[] fonts = [.. usedFonts!.Value.GetProperty("fonts").EnumerateArray()];
        Assert.NotEmpty(fonts);
        Assert.All(fonts, static font =>
        {
            Assert.True(font.GetProperty("isCustomFont").GetBoolean(), $"Author name uses a system font: {font}");
            Assert.StartsWith("Inter", font.GetProperty("familyName").GetString(), StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// Scans the page as it is now. Run it after the CSP assertions, because axe-core adds inline styles.
    /// </summary>
    private static async Task AssertAccessibleAsync(IPage page, string label)
    {
        AxeResult result = await AxeScan.RunWcag22AaScanAsync(page).ConfigureAwait(true);
        AxeScan.AssertNoAxeViolations(result, label);
    }

    /// <summary>
    /// Scans a page that follows the system theme. The narrow scan covers code areas while they scroll
    /// sideways and need the keyboard.
    /// </summary>
    private static async Task AssertAccessibleInSystemThemesAsync(IPage page, string label)
    {
        var backgrounds = new HashSet<string>();
        foreach ((ColorScheme colorScheme, int width) in new[] { (ColorScheme.Light, 1280), (ColorScheme.Dark, 320) })
        {
            await page.EmulateMediaAsync(new() { ColorScheme = colorScheme }).ConfigureAwait(true);
            await page.SetViewportSizeAsync(width, 900).ConfigureAwait(true);
            backgrounds.Add(await page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor").ConfigureAwait(true));
            await AssertAccessibleAsync(page, $"{label}, {colorScheme}, {width}px").ConfigureAwait(true);
        }

        Assert.Equal(2, backgrounds.Count);
    }

    private static async Task AssertNoSidewaysScrollingAsync(IPage page)
    {
        foreach (int width in (int[])[320, 390, 768, 1024, 1280, 1440])
        {
            await page.SetViewportSizeAsync(width, 900).ConfigureAwait(true);
            int overflow = await page.EvaluateAsync<int>(
                "() => document.documentElement.scrollWidth - document.documentElement.clientWidth"
            ).ConfigureAwait(true);
            Assert.True(overflow == 0, $"{page.Url} scrolls sideways by {overflow}px at {width}px wide.");
        }
    }

    private static string[] ReadFeedLines(string text) =>
        [.. text.Split('\n').Select(static line => line.Trim()).Where(static line => line.StartsWith("<add key=", StringComparison.Ordinal))];

    private async Task VerifyPlaygroundAsync(PlainStaticSiteServer server)
    {
        IBrowserContext context = await fixture.Browser.NewContextAsync(
            new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 390, Height = 844 } }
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

            IResponse? response = await page.GotoAsync($"{server.LandingPageUrl}playground/?from=test", new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            Assert.NotNull(response);
            Assert.Equal(200, response.Status);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "A2UI Blazor Playground" })).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30000 }).ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Flight Status" })).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30000 }).ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "New York" })).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30000 }).ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Option, new() { Name = "All (79)" })).ToBeAttachedAsync().ConfigureAwait(true);

            await Assertions.Expect(page.Locator(".gallery-example-list [aria-current='true']")).ToHaveTextAsync("Flight Status").ConfigureAwait(true);
            await Assertions.Expect(page.Locator(".gallery-example-list [aria-current='true']")).ToBeInViewportAsync(new() { Ratio = 1 }).ConfigureAwait(true);
            Assert.Equal(0, await page.EvaluateAsync<int>("() => window.scrollY").ConfigureAwait(true));

            // Neighbouring columns share a 1px line.
            LocatorBoundingBoxResult[] stacked = await ReadColumnsAsync(page).ConfigureAwait(true);
            Assert.True(
                stacked[0].Y + stacked[0].Height <= stacked[1].Y + 1 && stacked[1].Y + stacked[1].Height <= stacked[2].Y + 1,
                "Examples, surface and inspector must stack in that order at 390px.");

            await page.GetByRole(AriaRole.Link, new() { Name = "Skip to content" }).FocusAsync().ConfigureAwait(true);
            await page.Keyboard.PressAsync("Enter").ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Main)).ToBeFocusedAsync().ConfigureAwait(true);
            Assert.Equal($"{server.LandingPageUrl}playground/?from=test#main", page.Url);

            await page.SetViewportSizeAsync(1280, 900).ConfigureAwait(true);
            LocatorBoundingBoxResult[] sideBySide = await ReadColumnsAsync(page).ConfigureAwait(true);
            Assert.True(
                sideBySide[0].X + sideBySide[0].Width <= sideBySide[1].X + 1 && sideBySide[1].X + sideBySide[1].Width <= sideBySide[2].X + 1,
                "Examples, surface and inspector must stand side by side at 1280px.");

            Assert.Empty(externalRequests);
            Assert.Empty(cspViolations);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);

            await AssertNoSidewaysScrollingAsync(page).ConfigureAwait(true);

            // The narrow scan covers the tab row and code areas while they scroll sideways and need the keyboard.
            await page.SetViewportSizeAsync(1280, 900).ConfigureAwait(true);
            await AssertAccessibleAsync(page, "Playground, light, 1280px").ConfigureAwait(true);
            await page.Locator(".gallery-theme-toggle").ClickAsync().ConfigureAwait(true);
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-a2ui-theme", "dark").ConfigureAwait(true);
            await page.SetViewportSizeAsync(320, 900).ConfigureAwait(true);
            await AssertAccessibleAsync(page, "Playground, dark, 320px").ConfigureAwait(true);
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

    private static async Task<LocatorBoundingBoxResult[]> ReadColumnsAsync(IPage page)
    {
        List<LocatorBoundingBoxResult> columns = [];
        foreach (string selector in (string[])["aside[aria-label='Examples']", "main", "section[aria-label='Inspector']"])
        {
            columns.Add(await ReadBoxAsync(page, selector).ConfigureAwait(true));
        }

        return [.. columns];
    }

    private static async Task<LocatorBoundingBoxResult> ReadBoxAsync(IPage page, string selector) =>
        Assert.IsType<LocatorBoundingBoxResult>(await page.Locator(selector).BoundingBoxAsync().ConfigureAwait(true));

    private async Task VerifySameOriginComposerAsync(PlainStaticSiteServer server, string siteDir, string expectedBaseUrl)
    {
        string sameOriginConfigJson = $$"""{"allowedOrigins":["{{server.SiteOrigin}}","{{HostedComposerOrigin}}"]}""";

        // The frame matches the address the site was assembled for, and this server has another one.
        string composerCss = await File.ReadAllTextAsync(Path.Combine(siteDir, "css", "composer.css")).ConfigureAwait(true);
        composerCss = composerCss.Replace($"{expectedBaseUrl}/", server.LandingPageUrl, StringComparison.Ordinal);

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
            await context.RouteAsync("**/css/composer.css", route =>
                route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "text/css", Body = composerCss })
            ).ConfigureAwait(true);
            await context.RouteAsync($"{server.AttackerOrigin}/**", route =>
                route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "text/html", Body = "<title>Another site</title>" })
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

            await OpenRendererInComposerAsync(page, server, $"{server.LandingPageUrl}avalonia-composer/").ConfigureAwait(true);
            await AssertPreviewFrameAsync(page, "Avalonia renderer by Blazejewicz.A2Ui").ConfigureAwait(true);

            // The frame says who made the renderer, so no other page may get it: not another page of
            // this site, and not a page elsewhere, even with this site's address inside its own.
            foreach (string otherUrl in new[]
            {
                $"{server.LandingPageUrl}playground/",
                $"{server.AttackerOrigin}/{server.LandingPageUrl}blazor-composer/",
                $"{server.AttackerOrigin}/{server.LandingPageUrl}avalonia-composer/",
            })
            {
                await OpenRendererInComposerAsync(page, server, otherUrl).ConfigureAwait(true);
                await AssertNoPreviewFramesAsync(page.Locator(WorkspacePreview)).ConfigureAwait(true);
            }

            await OpenRendererInComposerAsync(page, server, $"{server.LandingPageUrl}blazor-composer/").ConfigureAwait(true);
            await AssertPreviewFrameAsync(page, "Blazor renderer by Blazejewicz.A2Ui").ConfigureAwait(true);
            await Assertions.Expect(page.Locator(".a2ui-site-bar-note"))
                .ToHaveTextAsync("A teal frame marks our renderer. Everything else is A2UI Composer.").ConfigureAwait(true);
            await Assertions.Expect(page.Locator(".a2ui-site-bar-note a"))
                .ToHaveAttributeAsync("href", "https://github.com/a2ui-project/composer").ConfigureAwait(true);
            await AssertComposerFillsWindowBelowBarAsync(page).ConfigureAwait(true);
            await AssertBarAndFrameFollowComposerThemeAsync(page).ConfigureAwait(true);

            ILocator demosLink = page.Locator("a[href$='/demos'], a[href='/demos']").First;
            await demosLink.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 30000 }).ConfigureAwait(true);
            await demosLink.ClickAsync().ConfigureAwait(true);

            await page.WaitForFunctionAsync("() => document.querySelectorAll('.demo-card').length >= 5", null, new PageWaitForFunctionOptions { Timeout = 30000 }).ConfigureAwait(true);
            Assert.Equal(0, await page.Locator("#allow-origin-btn").CountAsync().ConfigureAwait(true));
            ILocator demoPreviews = page.Locator(".demo-card a2ui-composer-guest-frame:has(> iframe[src*='/blazor-composer/'])");
            await demoPreviews.First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached }).ConfigureAwait(true);
            await AssertNoPreviewFramesAsync(demoPreviews).ConfigureAwait(true);

            // Direct nested route load exercises composer/404.html SPA fallback with subpath <base href>.
            await page.GotoAsync($"{server.LandingPageUrl}composer/demos", new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }).ConfigureAwait(true);
            await page.Locator("a[href$='/gallery'], a[href='/gallery']").First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 30000 }).ConfigureAwait(true);

            Assert.Empty(trackerRequests);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);

            await page.Locator(".a2ui-site-bar").GetByRole(AriaRole.Link, new LocatorGetByRoleOptions { Name = "Overview" }).ClickAsync().ConfigureAwait(true);
            await page.WaitForURLAsync(server.LandingPageUrl).ConfigureAwait(true);
        }
    }

    private static async Task OpenRendererInComposerAsync(IPage page, PlainStaticSiteServer server, string rendererUrl)
    {
        await page.GotoAsync(
            $"{server.LandingPageUrl}composer/?renderer={Uri.EscapeDataString(rendererUrl)}",
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }
        ).ConfigureAwait(true);
        await page.Locator($"{WorkspacePreview} > iframe[src^='{rendererUrl}']")
            .WaitForAsync(new LocatorWaitForOptions { Timeout = 30000 }).ConfigureAwait(true);
    }

    private static async Task AssertPreviewFrameAsync(IPage page, string expectedLabel)
    {
        string[] frame = await page.Locator(WorkspacePreview).EvaluateAsync<string[]>("""
            el => {
              const style = getComputedStyle(el);
              const label = getComputedStyle(el, "::after");
              const preview = el.querySelector("iframe").getBoundingClientRect();
              return [style.borderWidth, style.borderStyle, label.content, label.height, label.bottom, `${el.getBoundingClientRect().bottom - preview.bottom}px`];
            }
            """).ConfigureAwait(true);

        // The preview ends above the label (32px) and the bottom border (2px), so neither covers it.
        string[] expectedFrame = ["2px", "solid", $"\"{expectedLabel}\"", "32px", "0px", "34px"];
        Assert.Equal(expectedFrame, frame);
    }

    private static async Task AssertNoPreviewFramesAsync(ILocator previews)
    {
        string[] frames = await previews.EvaluateAllAsync<string[]>(
            "els => els.map(el => `${getComputedStyle(el).borderWidth} ${getComputedStyle(el, '::after').content}`)"
        ).ConfigureAwait(true);
        Assert.NotEmpty(frames);
        Assert.All(frames, static frame => Assert.Equal("0px none", frame));
    }

    private static async Task AssertComposerFillsWindowBelowBarAsync(IPage page)
    {
        const int WindowHeight = 900;
        foreach ((int width, bool wraps) in ((int, bool)[])[(768, true), (1280, false)])
        {
            await page.SetViewportSizeAsync(width, WindowHeight).ConfigureAwait(true);
            LocatorBoundingBoxResult bar = await ReadBoxAsync(page, ".a2ui-site-bar").ConfigureAwait(true);
            LocatorBoundingBoxResult header = await ReadBoxAsync(page, ".a2ui-site-bar .site-header").ConfigureAwait(true);
            LocatorBoundingBoxResult note = await ReadBoxAsync(page, ".a2ui-site-bar-note").ConfigureAwait(true);
            LocatorBoundingBoxResult composer = await ReadBoxAsync(page, "a2ui-composer-root").ConfigureAwait(true);
            Assert.Equal(wraps, note.Y >= header.Y + header.Height);
            Assert.Equal((0f, 0f, width), (bar.X, bar.Y, bar.Width));
            Assert.Equal((0f, bar.Height, width), (composer.X, composer.Y, composer.Width));
            Assert.Equal(WindowHeight, composer.Y + composer.Height);
            Assert.Equal(
                [width, WindowHeight],
                await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, document.documentElement.scrollHeight]").ConfigureAwait(true));
        }

        LocatorBoundingBoxResult sentence = await ReadBoxAsync(page, ".a2ui-site-bar-note").ConfigureAwait(true);
        Assert.InRange(1280 - (sentence.X + sentence.Width), 16, 24);
        LocatorBoundingBoxResult docsLink = await ReadBoxAsync(page, ".a2ui-site-bar a[href='../#docs']").ConfigureAwait(true);
        LocatorBoundingBoxResult gitHubLink = await ReadBoxAsync(page, ".a2ui-site-bar .site-nav a:last-child").ConfigureAwait(true);
        Assert.InRange(gitHubLink.X - (docsLink.X + docsLink.Width), 0, 32);
    }

    private static async Task AssertBarAndFrameFollowComposerThemeAsync(IPage page)
    {
        const string ReadColours = $$"""
            () => {
              const bar = getComputedStyle(document.querySelector(".a2ui-site-bar"));
              const accent = getComputedStyle(document.querySelector(".a2ui-site-bar-note strong")).color;
              const guest = document.querySelector("{{WorkspacePreview}}");
              const label = getComputedStyle(guest, "::after");
              return [accent, bar.borderBottomColor, getComputedStyle(guest).borderTopColor, bar.backgroundColor, label.backgroundColor, label.color];
            }
            """;

        // The browser asks for dark, so a bar that followed the system would be dark from the start.
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark }).ConfigureAwait(true);
        await Assertions.Expect(page.Locator(".a2ui-site-bar")).ToHaveCSSAsync("color-scheme", "light").ConfigureAwait(true);
        string[] light = await page.EvaluateAsync<string[]>(ReadColours).ConfigureAwait(true);
        AxeScan.AssertNoAxeViolations(await AxeScan.RunWcag22AaScanAsync(page.Locator(".a2ui-site-bar")).ConfigureAwait(true), "Composer site bar (light)");

        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Switch to dark theme" }).ClickAsync().ConfigureAwait(true);
        await Assertions.Expect(page.Locator(".a2ui-site-bar")).ToHaveCSSAsync("color-scheme", "dark").ConfigureAwait(true);
        string[] dark = await page.EvaluateAsync<string[]>(ReadColours).ConfigureAwait(true);
        AxeScan.AssertNoAxeViolations(await AxeScan.RunWcag22AaScanAsync(page.Locator(".a2ui-site-bar")).ConfigureAwait(true), "Composer site bar (dark)");

        Assert.All(light.Zip(dark), static colours => Assert.NotEqual(colours.First, colours.Second));

        // The frame has the colour of the words "teal frame", and its label the background of the bar.
        Assert.All((string[][])[light, dark], static colours =>
        {
            Assert.All(colours[..3], colour => Assert.Equal(colours[0], colour));
            Assert.Equal(colours[3], colours[4]);
        });
    }

    private async Task VerifyDirectTopLevelNoticeAsync(PlainStaticSiteServer server, string hostSlug, string expectedBaseEncoded)
    {
        IBrowserContext context = await fixture.Browser.NewContextAsync().ConfigureAwait(true);
        await using (context.ConfigureAwait(true))
        {
            IPage page = await context.NewPageAsync().ConfigureAwait(true);
            var frameworkBinaryRequests = new List<string>();
            var externalRequests = new List<string>();
            page.Request += (_, req) =>
            {
                if (!req.Url.StartsWith(server.SiteOrigin + "/", StringComparison.Ordinal))
                {
                    externalRequests.Add(req.Url);
                }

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
            var cspViolations = new List<string>();
            await page.ExposeFunctionAsync("__reportCspViolation", (string detail) => cspViolations.Add(detail)).ConfigureAwait(true);
            await page.AddInitScriptAsync("""
                document.addEventListener("securitypolicyviolation", (e) => {
                  window.__reportCspViolation(`${e.violatedDirective}: ${e.blockedURI}`);
                });
                """).ConfigureAwait(true);

            string pageUrl = $"{server.LandingPageUrl}{hostSlug}/?preset=composer";
            await page.GotoAsync(pageUrl, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle }).ConfigureAwait(true);
            ILocator notice = page.Locator("#a2ui-standalone-notice");
            await Assertions.Expect(notice).ToBeVisibleAsync().ConfigureAwait(true);
            LocatorBoundingBoxResult? box = await notice.BoundingBoxAsync().ConfigureAwait(true);
            Assert.NotNull(box);
            Assert.InRange(box.Y, 0, 300);
            string[] links = await notice.Locator("a[href]").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href') || '')").ConfigureAwait(true);
            Assert.Contains("../composer/", links);
            Assert.Contains("../playground/", links);

            ILocator main = page.GetByRole(AriaRole.Main);
            string renderer = string.Equals(hostSlug, "blazor-composer", StringComparison.Ordinal) ? "Blazor" : "Avalonia";
            await Assertions.Expect(main.Locator("code").First).ToHaveTextAsync($"/{hostSlug}/").ConfigureAwait(true);
            await Assertions.Expect(main.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("This page runs inside A2UI Composer").ConfigureAwait(true);
            await Assertions.Expect(main.Locator("p"))
                .ToHaveTextAsync($"It is the {renderer} renderer that Composer loads in a frame. Opened on its own, it has no messages to draw, so it does not start.").ConfigureAwait(true);
            await Assertions.Expect(main.GetByRole(AriaRole.Link, new() { Name = "Open it in Composer" }))
                .ToHaveAttributeAsync("href", $"../composer/?renderer={expectedBaseEncoded}%2F{hostSlug}%2F").ConfigureAwait(true);
            await Assertions.Expect(main.Locator("tbody th, tbody td")).ToHaveTextAsync(
            [
                "?preset=fluent2", "Fluent 2 theme, used by default",
                "?preset=composer", "Matches the look of A2UI Composer",
                "?catalog=sample", "Adds the MetricCard and RatingBar custom components",
            ]).ConfigureAwait(true);

            string[] interStates = await page.EvaluateAsync<string[]>(
                "async () => { await document.fonts.ready; return [...document.fonts].filter(f => f.family === 'Inter').map(f => f.status); }"
            ).ConfigureAwait(true);
            Assert.Contains("loaded", interStates);

            await page.Keyboard.PressAsync("Tab").ConfigureAwait(true);
            await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Skip to content" })).ToBeFocusedAsync().ConfigureAwait(true);
            await page.Keyboard.PressAsync("Enter").ConfigureAwait(true);
            Assert.Equal($"{pageUrl}#main", page.Url);

            Assert.Empty(frameworkBinaryRequests);
            Assert.Empty(externalRequests);
            Assert.Empty(cspViolations);
            Assert.Empty(pageErrors);
            Assert.Empty(consoleErrors);

            await AssertAccessibleInSystemThemesAsync(page, $"{hostSlug} opened directly").ConfigureAwait(true);
            await AssertNoSidewaysScrollingAsync(page).ConfigureAwait(true);

            // The Avalonia host turns page scrolling off when embedded.
            await page.SetViewportSizeAsync(320, 400).ConfigureAwait(true);
            await page.Mouse.MoveAsync(160, 200).ConfigureAwait(true);
            await page.Mouse.WheelAsync(0, 200).ConfigureAwait(true);
            await page.WaitForFunctionAsync("() => window.scrollY > 0", null, new PageWaitForFunctionOptions { Timeout = 5000 }).ConfigureAwait(true);

            await page.RouteAsync("**/host-page.css", static route => route.AbortAsync()).ConfigureAwait(true);
            await page.ReloadAsync().ConfigureAwait(true);
            await Assertions.Expect(notice).ToBeVisibleAsync().ConfigureAwait(true);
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
            var directPageRequests = new List<string>();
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

            page.Request += (_, req) =>
            {
                if (req.Url.EndsWith("/host-page.css", StringComparison.Ordinal)
                    || req.Url.EndsWith("/site-shared.css", StringComparison.Ordinal)
                    || req.Url.EndsWith(".woff2", StringComparison.Ordinal))
                {
                    directPageRequests.Add(req.Url);
                }
            };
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
            await Assertions.Expect(frame.Locator("#a2ui-standalone-notice")).ToBeHiddenAsync().ConfigureAwait(true);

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
            Assert.Empty(directPageRequests);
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

    private static string ReadMsBuildProperty(string repoRoot, string relativePath, string name)
    {
        var document = XDocument.Load(Path.Combine(repoRoot, relativePath));
        string? value = document.Descendants(name).FirstOrDefault()?.Value.Trim();
        Assert.False(string.IsNullOrWhiteSpace(value), $"{relativePath} must declare <{name}>.");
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
