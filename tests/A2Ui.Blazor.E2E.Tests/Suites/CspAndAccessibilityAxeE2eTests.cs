using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Drivers;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Deque.AxeCore.Commons;
using Microsoft.Playwright;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.E2E.Tests.Suites;

/// <summary>
/// End-to-end Playwright verification of strict CSP compliance across Blazor render modes
/// (<c>/server</c>, <c>/wasm</c>, <c>/auto</c>) and WCAG 2.2 AA accessibility via axe-core.
/// </summary>
[Collection("PlaywrightE2E")]
[Trait("Category", "E2E")]
public sealed class CspAndAccessibilityAxeE2eTests(
    BlazorGalleryWebFactory factory,
    PlaywrightHostFixture browserFixture
)
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;
    private const string NestedCardAndPrimaryButtonComponentsJson = """
        [
          { "id": "outerCard", "component": "Card", "child": "outerColumn" },
          { "id": "outerColumn", "component": "Column", "children": ["innerCard", "primaryBtn"] },
          { "id": "innerCard", "component": "Card", "child": "innerText" },
          { "id": "innerText", "component": "Text", "text": "Nested card" },
          {
            "id": "primaryBtn",
            "component": "Button",
            "variant": "primary",
            "child": "primaryLabel",
            "action": { "event": { "name": "primary_action", "context": {} } }
          },
          { "id": "primaryLabel", "component": "Text", "text": "Continue" }
        ]
        """;
    private const string CspViolationInitScript = """
        window.__cspViolations = [];
        document.addEventListener('securitypolicyviolation', event => {
            window.__cspViolations.push({
                violatedDirective: event.violatedDirective,
                effectiveDirective: event.effectiveDirective,
                blockedURI: event.blockedURI,
                sourceFile: event.sourceFile,
                lineNumber: event.lineNumber
            });
        });
        """;

    private readonly BlazorGalleryWebFactory _factory = factory;
    private readonly PlaywrightHostFixture _browserFixture = browserFixture;

    [Theory]
    [InlineData("/server")]
    [InlineData("/wasm")]
    [InlineData("/auto")]
    public async Task StrictCsp_NoViolationsConsoleErrorsOrPageErrorsAsync(string route)
    {
        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"StrictCsp-{route.TrimStart('/')}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);

        ConcurrentQueue<string> consoleErrors = new();
        ConcurrentQueue<string> pageErrors = new();

        scope.Page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                consoleErrors.Enqueue(message.Text);
            }
        };
        scope.Page.PageError += (_, error) => pageErrors.Enqueue(error);

        string url = new Uri(this._factory.ServerAddress, route.TrimStart('/')).ToString();
        IResponse? response = await scope.Page
            .GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
            .ConfigureAwait(true);

        Assert.NotNull(response);
        Assert.True(
            response.Headers.TryGetValue("content-security-policy", out string? cspHeader),
            $"Route '{route}' did not emit a Content-Security-Policy response header."
        );
        Assert.NotNull(cspHeader);
        Assert.Contains("default-src 'self'", cspHeader, StringComparison.Ordinal);
        Assert.Contains("script-src 'self' 'wasm-unsafe-eval'", cspHeader, StringComparison.Ordinal);
        Assert.Contains("style-src 'self'", cspHeader, StringComparison.Ordinal);
        Assert.DoesNotContain("'unsafe-inline'", cspHeader, StringComparison.OrdinalIgnoreCase);

        await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
            .ConfigureAwait(true);

        await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

        string[] violations = await GetCspViolationsAsync(scope.Page).ConfigureAwait(true);

        IAPIResponse sharedStylesheet = await scope.Page.Context.APIRequest
            .GetAsync(new Uri(this._factory.ServerAddress, "css/site-shared.css").ToString())
            .ConfigureAwait(true);
        Assert.Equal(200, sharedStylesheet.Status);
        string siteAccent = await scope.Page
            .EvaluateAsync<string>("() => getComputedStyle(document.documentElement).getPropertyValue('--site-accent')")
            .ConfigureAwait(true);
        Assert.NotEmpty(siteAccent);

        Assert.Empty(violations);
        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);

        scope.MarkPassed();
    }

    [Theory]
    [InlineData("/server")]
    [InlineData("/wasm")]
    [InlineData("/auto")]
    public async Task Gallery_LightAndDarkToggle_PassesStrictCspAndAxeWcag22AaAsync(string route)
    {
        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"GalleryAxeLightDark-{route.TrimStart('/')}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);

        ConcurrentQueue<string> consoleErrors = new();
        ConcurrentQueue<string> pageErrors = new();
        scope.Page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                consoleErrors.Enqueue(message.Text);
            }
        };
        scope.Page.PageError += (_, error) => pageErrors.Enqueue(error);

        string url = new Uri(this._factory.ServerAddress, route.TrimStart('/')).ToString();
        await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
            .ConfigureAwait(true);

        await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
            .ConfigureAwait(true);
        await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

        Assert.Equal("light", await scope.Page.EvaluateAsync<string>("() => document.documentElement.getAttribute('data-a2ui-theme')").ConfigureAwait(true));
        // Assert zero CSP violations before axe-core injects its own inline stylesheets.
        Assert.Empty(await GetCspViolationsAsync(scope.Page).ConfigureAwait(true));

        await scope.Page.Locator(".gallery-theme-toggle").ClickAsync().ConfigureAwait(true);
        await scope.Page.WaitForFunctionAsync(
            "() => document.documentElement.getAttribute('data-a2ui-theme') === 'dark'",
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 }
        ).ConfigureAwait(true);
        await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EvaluateAsync(
            "() => Promise.all(document.getAnimations().filter(a => a instanceof CSSTransition).map(a => a.finished.catch(() => {})))"
        ).ConfigureAwait(true);
        Assert.Empty(await GetCspViolationsAsync(scope.Page).ConfigureAwait(true));
        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);

        AxeResult darkResult = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
        AxeScan.AssertNoAxeViolations(darkResult, $"Gallery {route} Dark");

        await scope.Page.Locator(".gallery-theme-toggle").ClickAsync().ConfigureAwait(true);
        await scope.Page.WaitForFunctionAsync(
            "() => document.documentElement.getAttribute('data-a2ui-theme') === 'light'",
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 }
        ).ConfigureAwait(true);
        await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EvaluateAsync(
            "() => Promise.all(document.getAnimations().filter(a => a instanceof CSSTransition).map(a => a.finished.catch(() => {})))"
        ).ConfigureAwait(true);

        AxeResult lightResult = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
        AxeScan.AssertNoAxeViolations(lightResult, $"Gallery {route} Light");

        scope.MarkPassed();
    }

    [Theory]
    [InlineData("/wasm")]
    [InlineData("/auto")]
    public async Task Gallery_TelemetryPanelAndPayloadHash_WorkWithZeroCspViolationsAsync(string route)
    {
        const string PayloadJson = """[{"version":"1.0","createSurface":{"surfaceId":"hash-e2e","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},{"version":"1.0","updateComponents":{"surfaceId":"hash-e2e","components":[{"id":"root","component":"Text","text":"Loaded from hash payload"}]}}]""";
        string token = System.Buffers.Text.Base64Url.EncodeToString(Encoding.UTF8.GetBytes(PayloadJson));

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"GalleryPayloadTelemetry-{route.TrimStart('/')}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        ConcurrentQueue<string> consoleErrors = new();
        ConcurrentQueue<string> pageErrors = new();
        scope.Page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                consoleErrors.Enqueue(message.Text);
            }
        };
        scope.Page.PageError += (_, error) => pageErrors.Enqueue(error);

        string url = $"{this._factory.ServerAddress}{route.TrimStart('/')}#payload={token}";
        await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
            .ConfigureAwait(true);

        await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
            .ConfigureAwait(true);
        await scope.Page.GetByText("Loaded from hash payload")
            .WaitForAsync(new LocatorWaitForOptions { Timeout = 15_000 })
            .ConfigureAwait(true);

        string nextJson = PayloadJson.Replace("Loaded from hash payload", "Loaded from the next link", StringComparison.Ordinal);
        string nextHash = "#payload=" + System.Buffers.Text.Base64Url.EncodeToString(Encoding.UTF8.GetBytes(nextJson));
        await scope.Page.EvaluateAsync("hash => { location.hash = hash; }", nextHash).ConfigureAwait(true);
        await Assertions.Expect(scope.Page.Locator(".a2ui-surface")).ToContainTextAsync("Loaded from the next link").ConfigureAwait(true);

        // The editor formats the JSON, so its link differs from the one that opened it.
        await scope.Page.Locator("button.gallery-share").ClickAsync().ConfigureAwait(true);
        await scope.Page.WaitForFunctionAsync("opened => location.hash !== opened && location.hash.startsWith('#payload=')", nextHash)
            .ConfigureAwait(true);

        await scope.Page.Locator(".gallery-preset-select").SelectOptionAsync("composer").ConfigureAwait(true);
        await scope.Page.WaitForFunctionAsync("() => document.querySelector('link[data-a2ui-preset-css=\"composer\"]')?.sheet")
            .ConfigureAwait(true);

        await scope.Page.Locator("button[data-tab='telemetry']").ClickAsync().ConfigureAwait(true);
        await scope.Page.Locator(".gallery-telemetry-panel")
            .WaitForAsync(new LocatorWaitForOptions { Timeout = 10_000 })
            .ConfigureAwait(true);

        int spanRows = await scope.Page.Locator(".gallery-telemetry-table tbody tr").CountAsync().ConfigureAwait(true);
        Assert.True(spanRows > 0, $"Expected at least one live telemetry span row on {route}, found {spanRows}.");

        Assert.Empty(await GetCspViolationsAsync(scope.Page).ConfigureAwait(true));
        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);

        scope.MarkPassed();
    }

    [Fact]
    public async Task Gallery_SkipLink_MovesFocusAndKeepsTheSurfaceAsync()
    {
        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.Gallery_SkipLink_MovesFocusAndKeepsTheSurfaceAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        string url = new Uri(this._factory.ServerAddress, "server").ToString();
        await scope.Page.GotoAsync(url).ConfigureAwait(true);
        await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
            .ConfigureAwait(true);
        await scope.Page.Locator(".gallery-message").First.ClickAsync().ConfigureAwait(true);
        await Assertions.Expect(scope.Page.Locator(".gallery-step-count")).ToHaveTextAsync("1 of 3 messages applied").ConfigureAwait(true);

        await scope.Page.Locator(".site-skip-link").FocusAsync().ConfigureAwait(true);
        await scope.Page.Keyboard.PressAsync("Enter").ConfigureAwait(true);

        await Assertions.Expect(scope.Page.GetByRole(AriaRole.Main)).ToBeFocusedAsync().ConfigureAwait(true);
        Assert.Equal($"{url}#main", scope.Page.Url);
        await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);
        await Assertions.Expect(scope.Page.Locator(".gallery-step-count")).ToHaveTextAsync("1 of 3 messages applied").ConfigureAwait(true);

        scope.MarkPassed();
    }

    [Fact]
    public async Task Gallery_Surface_KeepsTheParagraphSpacingOfTheLibraryAsync()
    {
        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.Gallery_Surface_KeepsTheParagraphSpacingOfTheLibraryAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await scope.Page.GotoAsync(new Uri(this._factory.ServerAddress, "server").ToString()).ConfigureAwait(true);
        await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
            .ConfigureAwait(true);
        await scope.Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Markdown Text" }).ClickAsync().ConfigureAwait(true);

        await Assertions.Expect(scope.Page.Locator(".a2ui-text p:not(:last-child)").First).ToHaveCSSAsync("margin-bottom", "8px").ConfigureAwait(true);

        scope.MarkPassed();
    }

    [Fact]
    public async Task Gallery_LeavingBeforeTheScriptLoads_CausesNoErrorsAsync()
    {
        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.Gallery_LeavingBeforeTheScriptLoads_CausesNoErrorsAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        List<string> errors = [];
        scope.Page.PageError += (_, error) => errors.Add(error);
        scope.Page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(message.Text);
            }
        };
        TaskCompletionSource requested = new();
        TaskCompletionSource released = new();
        await scope.Page.RouteAsync("**/js/gallery-theme.js", async route =>
        {
            requested.TrySetResult();
            await released.Task.ConfigureAwait(true);
            await route.ContinueAsync().ConfigureAwait(true);
        }).ConfigureAwait(true);

        await scope.Page.GotoAsync(new Uri(this._factory.ServerAddress, "server").ToString()).ConfigureAwait(true);
        await requested.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken).ConfigureAwait(true);
        await scope.Page.GetByRole(AriaRole.Link, new PageGetByRoleOptions { Name = "WebAssembly" }).ClickAsync().ConfigureAwait(true);
        await Assertions.Expect(scope.Page.Locator(".gallery-mode-badge")).ToContainTextAsync("WebAssembly").ConfigureAwait(true);
        released.SetResult();

        await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
            .ConfigureAwait(true);
        await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);
        Assert.Empty(errors);

        scope.MarkPassed();
    }

    [Fact]
    public async Task Gallery_InspectorTabs_MoveWithArrowHomeAndEndKeysAsync()
    {
        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.Gallery_InspectorTabs_MoveWithArrowHomeAndEndKeysAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        // A low window lets the page scroll, which is what Home and End do without the tabs.
        await scope.Page.SetViewportSizeAsync(1280, 300).ConfigureAwait(true);
        await scope.Page.GotoAsync(new Uri(this._factory.ServerAddress, "server").ToString()).ConfigureAwait(true);
        await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
            .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 30_000 })
            .ConfigureAwait(true);
        await scope.Page.EvaluateAsync("() => window.scrollTo(0, 20)").ConfigureAwait(true);
        await scope.Page.Locator("[role='tab'][data-tab='live-json']").FocusAsync().ConfigureAwait(true);

        foreach ((string key, string expectedTab) in new[]
        {
            ("ArrowRight", "data-model"),
            ("ArrowLeft", "live-json"),
            ("ArrowLeft", "host-code"),
            ("ArrowRight", "live-json"),
            ("End", "host-code"),
            ("Home", "live-json"),
        })
        {
            await scope.Page.Keyboard.PressAsync(key).ConfigureAwait(true);
            ILocator tab = scope.Page.Locator($"[role='tab'][data-tab='{expectedTab}']");
            await Assertions.Expect(tab).ToBeFocusedAsync().ConfigureAwait(true);
            await Assertions.Expect(tab).ToHaveAttributeAsync("aria-selected", "true").ConfigureAwait(true);
            Assert.Equal(20, await scope.Page.EvaluateAsync<int>("() => window.scrollY").ConfigureAwait(true));
        }

        foreach (string modifier in new[] { "Alt", "Control", "Meta" })
        {
            await scope.Page.Keyboard.PressAsync($"{modifier}+ArrowRight").ConfigureAwait(true);
            await Assertions.Expect(scope.Page.Locator("[role='tab'][data-tab='live-json']")).ToBeFocusedAsync().ConfigureAwait(true);
        }

        scope.MarkPassed();
    }

    [Fact]
    public async Task AxeWcag22Aa_CardFormSurface_HasNoViolationsAsync()
    {
        string surfaceId = NewSurfaceId("axe-form");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Card", "child": "formColumn" },
              { "id": "formColumn", "component": "Column", "children": ["headingText", "nameField", "subscribeBox", "planPicker", "submitBtn"] },
              { "id": "headingText", "component": "Text", "text": "# Account Setup\n\nConfigure your workspace preferences." },
              {
                "id": "nameField",
                "component": "TextField",
                "label": "Full name",
                "variant": "shortText",
                "value": { "@path": "/profile/name" }
              },
              {
                "id": "subscribeBox",
                "component": "CheckBox",
                "label": "Send product updates",
                "value": { "@path": "/profile/subscribe" }
              },
              {
                "id": "planPicker",
                "component": "ChoicePicker",
                "label": "Plan tier",
                "variant": "mutuallyExclusive",
                "options": [
                  { "label": "Free", "value": "free" },
                  { "label": "Pro", "value": "pro" }
                ],
                "value": { "@path": "/profile/plan" }
              },
              {
                "id": "submitBtn",
                "component": "Button",
                "child": "submitLabel",
                "action": { "event": { "name": "submit_form", "context": {} } }
              },
              { "id": "submitLabel", "component": "Text", "text": "Save preferences" }
            ]
            """;
        const string DataModelJson = """
            {
              "profile": {
                "name": "Ada Lovelace",
                "subscribe": false,
                "plan": ["free"]
              }
            }
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.AxeWcag22Aa_CardFormSurface_HasNoViolationsAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, DataModelJson)
            .ConfigureAwait(true);
        try
        {
            AxeResult result = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(result, "Card + Form surface");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Fact]
    public async Task AxeWcag22Aa_TabsAndModalSurface_HasNoViolationsAsync()
    {
        string surfaceId = NewSurfaceId("axe-tabs-modal");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Column", "children": ["pageHeading", "tabsControl"] },
              { "id": "pageHeading", "component": "Text", "text": "# Workspace Controls" },
              {
                "id": "tabsControl",
                "component": "Tabs",
                "tabs": [
                  { "title": "Overview", "child": "overviewText" },
                  { "title": "Actions", "child": "actionsModal" }
                ]
              },
              { "id": "overviewText", "component": "Text", "text": "Review active workspace settings." },
              { "id": "actionsModal", "component": "Modal", "trigger": "openModalBtn", "content": "modalBody" },
              {
                "id": "openModalBtn",
                "component": "Button",
                "child": "openModalLabel",
                "action": { "event": { "name": "noop", "context": {} } }
              },
              { "id": "openModalLabel", "component": "Text", "text": "Open settings dialog" },
              { "id": "modalBody", "component": "Column", "children": ["modalHeading", "modalInput"] },
              { "id": "modalHeading", "component": "Text", "text": "## Dialog Settings" },
              {
                "id": "modalInput",
                "component": "TextField",
                "label": "Display name",
                "variant": "shortText",
                "value": { "@path": "/dialog/name" }
              }
            ]
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.AxeWcag22Aa_TabsAndModalSurface_HasNoViolationsAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, """{ "dialog": { "name": "" } }""")
            .ConfigureAwait(true);
        try
        {
            AxeResult initialResult = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(initialResult, "Tabs + Modal surface (initial)");

            await scope.Page.Locator("[data-a2ui-id='tabsControl'] [role='tab']").Nth(1).ClickAsync().ConfigureAwait(true);
            await scope.Page.Locator("[data-a2ui-id='openModalBtn'] button").First.ClickAsync().ConfigureAwait(true);
            await scope.Page.WaitForFunctionAsync(
                "() => { const d = document.querySelector(\"[data-a2ui-id='actionsModal'] dialog.a2ui-modal\"); return Boolean(d && d.open); }"
            ).ConfigureAwait(true);

            AxeResult modalOpenResult = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(modalOpenResult, "Tabs + Modal surface (dialog open)");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task AxeWcag22Aa_NestedCardsButtonsAndValidation_HasNoViolationsAsync(string theme)
    {
        string surfaceId = NewSurfaceId($"axe-theme-{theme}");
        const string ComponentsJson = """
            [
              { "id": "outerCard", "component": "Card", "child": "outerColumn" },
              {
                "id": "outerColumn",
                "component": "Column",
                "children": [
                  "headingText",
                  "captionText",
                  "innerCard",
                  "buttonRow",
                  "requiredField",
                  "warningField",
                  "infoField"
                ]
              },
              { "id": "headingText", "component": "Text", "text": "# Theme Review" },
              {
                "id": "captionText",
                "component": "Text",
                "variant": "caption",
                "text": "Caption guidance text for contrast verification."
              },
              { "id": "innerCard", "component": "Card", "child": "innerCardText" },
              {
                "id": "innerCardText",
                "component": "Text",
                "text": "Nested card content shifts tonally from the outer card."
              },
              {
                "id": "buttonRow",
                "component": "Row",
                "children": ["defaultBtn", "primaryBtn", "borderlessBtn"]
              },
              {
                "id": "defaultBtn",
                "component": "Button",
                "variant": "default",
                "child": "defaultBtnLabel",
                "action": { "event": { "name": "default_action", "context": {} } }
              },
              { "id": "defaultBtnLabel", "component": "Text", "text": "Default" },
              {
                "id": "primaryBtn",
                "component": "Button",
                "variant": "primary",
                "child": "primaryBtnLabel",
                "action": { "event": { "name": "primary_action", "context": {} } }
              },
              { "id": "primaryBtnLabel", "component": "Text", "text": "Primary" },
              {
                "id": "borderlessBtn",
                "component": "Button",
                "variant": "borderless",
                "child": "borderlessBtnLabel",
                "action": { "event": { "name": "borderless_action", "context": {} } }
              },
              { "id": "borderlessBtnLabel", "component": "Text", "text": "Borderless" },
              {
                "id": "requiredField",
                "component": "TextField",
                "label": "Required field",
                "variant": "shortText",
                "value": { "@path": "/form/name" },
                "@checks": [
                  {
                    "condition": { "@call": "required", "args": { "value": { "@path": "/form/name" } } },
                    "message": "This field is required."
                  }
                ]
              },
              {
                "id": "warningField",
                "component": "TextField",
                "label": "Warning field",
                "variant": "shortText",
                "value": { "@path": "/form/warningValue" },
                "@checks": [
                  {
                    "condition": { "@path": "/checks/warning" },
                    "message": "Verify this value before submitting."
                  }
                ]
              },
              {
                "id": "infoField",
                "component": "TextField",
                "label": "Info field",
                "variant": "shortText",
                "value": { "@path": "/form/infoValue" },
                "@checks": [
                  {
                    "condition": { "@path": "/checks/info" },
                    "message": "Optional metadata improves searchability."
                  }
                ]
              }
            ]
            """;
        const string DataModelJson = """
            {
              "form": {
                "name": "",
                "warningValue": "draft",
                "infoValue": "sample"
              },
              "checks": {
                "warning": {
                  "valid": false,
                  "severity": "warning",
                  "message": "Verify this value before submitting."
                },
                "info": {
                  "valid": false,
                  "severity": "info",
                  "message": "Optional metadata improves searchability."
                }
              }
            }
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"AxeTheme-{theme}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, DataModelJson)
            .ConfigureAwait(true);
        try
        {
            await scope.Page.EvaluateAsync(
                "t => { document.documentElement.dataset.a2uiTheme = t; }",
                theme
            ).ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            string[] cspViolations = await GetCspViolationsAsync(scope.Page).ConfigureAwait(true);
            Assert.Empty(cspViolations);

            Assert.Equal(
                1,
                await scope.Page.Locator("[data-a2ui-id='requiredField'] .a2ui-validation-error[data-severity='error']").CountAsync().ConfigureAwait(true)
            );
            Assert.Equal(
                1,
                await scope.Page.Locator("[data-a2ui-id='warningField'] .a2ui-validation-error[data-severity='warning']").CountAsync().ConfigureAwait(true)
            );
            Assert.Equal(
                1,
                await scope.Page.Locator("[data-a2ui-id='infoField'] .a2ui-validation-error[data-severity='info']").CountAsync().ConfigureAwait(true)
            );

            string[] cardBackgrounds = await scope.Page.EvaluateAsync<string[]>(
                "() => Array.from(document.querySelectorAll('.a2ui-surface .a2ui-card')).map(el => getComputedStyle(el).backgroundColor)"
            ).ConfigureAwait(true);
            Assert.Equal(2, cardBackgrounds.Length);
            Assert.NotEqual(cardBackgrounds[0], cardBackgrounds[1]);
            DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
            bool isDark = string.Equals(theme, "dark", StringComparison.Ordinal);
            string expectedOuterBg = tokens.GetCssRgb("color.bg.surface", dark: isDark);
            string expectedInnerBg = tokens.GetCssRgb("color.bg.surface-nested", dark: isDark);
            Assert.Equal(expectedOuterBg, cardBackgrounds[0]);
            Assert.Equal(expectedInnerBg, cardBackgrounds[1]);

            AxeResult result = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(result, $"Nested cards + buttons + validation ({theme})");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Fact]
    public async Task ExplicitLightTheme_OverridesOsDarkColorSchemeAsync()
    {
        string surfaceId = NewSurfaceId("theme-override");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Text", "text": "Theme override check" }
            ]
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.ExplicitLightTheme_OverridesOsDarkColorSchemeAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark })
            .ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson)
            .ConfigureAwait(true);
        try
        {
            await scope.Page.EvaluateAsync(
                "() => { document.documentElement.dataset.a2uiTheme = 'light'; }"
            ).ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            string[] cspViolations = await GetCspViolationsAsync(scope.Page).ConfigureAwait(true);
            Assert.Empty(cspViolations);

            string canvasBg = await scope.Page.EvaluateAsync<string>(
                "() => getComputedStyle(document.documentElement).getPropertyValue('--a2ui-color-bg-canvas').trim().toLowerCase()"
            ).ConfigureAwait(true);
            Assert.Equal(DesignTokenTestHelper.Default.GetCssValue("color.bg.canvas"), canvasBg);

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Fact]
    public async Task UnlayeredConsumerOverride_WinsWithoutImportantUnderStrictCspAsync()
    {
        string surfaceId = NewSurfaceId("unlayered-override");

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.UnlayeredConsumerOverride_WinsWithoutImportantUnderStrictCspAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce })
            .ConfigureAwait(true);
        await scope.Page.RouteAsync(
            "**/_custom/brand-override.css",
            route => route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "text/css",
                Body = ":root { --a2ui-color-brand-bg: rgb(18, 52, 86); --a2ui-radius-card: 14px; }",
            })
        ).ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, NestedCardAndPrimaryButtonComponentsJson)
            .ConfigureAwait(true);
        try
        {
            bool loaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(scope.Page, "/_custom/brand-override.css").ConfigureAwait(true);
            Assert.True(loaded);

            string primaryBg = await scope.Page.EvaluateAsync<string>(
                "() => getComputedStyle(document.querySelector('.a2ui-button[data-variant=\"primary\"]')).backgroundColor"
            ).ConfigureAwait(true);
            string cardRadius = await scope.Page.EvaluateAsync<string>(
                "() => getComputedStyle(document.querySelector('.a2ui-surface .a2ui-card')).borderTopLeftRadius"
            ).ConfigureAwait(true);
            string[] cspViolations = await GetCspViolationsAsync(scope.Page).ConfigureAwait(true);

            Assert.Equal("rgb(18, 52, 86)", primaryBg);
            Assert.Equal("14px", cardRadius);
            Assert.Empty(cspViolations);

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task ComposerOverlay_OverridesFluent2TokensInLightAndDarkAsync(string theme)
    {
        string surfaceId = NewSurfaceId($"composer-overlay-{theme}");

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"ComposerOverlay-{theme}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce })
            .ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, NestedCardAndPrimaryButtonComponentsJson)
            .ConfigureAwait(true);
        try
        {
            await scope.Page.EvaluateAsync(
                "t => { document.documentElement.dataset.a2uiTheme = t; }",
                theme
            ).ConfigureAwait(true);

            bool loaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(
                scope.Page,
                PlaywrightRendererTestDriver.ComposerCssHref
            ).ConfigureAwait(true);
            Assert.True(loaded);

            string primaryBg = await scope.Page.EvaluateAsync<string>(
                "() => getComputedStyle(document.querySelector('.a2ui-button[data-variant=\"primary\"]')).backgroundColor"
            ).ConfigureAwait(true);
            string outerCardRadius = await scope.Page.EvaluateAsync<string>(
                "() => getComputedStyle(document.querySelector('.a2ui-surface .a2ui-card')).borderTopLeftRadius"
            ).ConfigureAwait(true);
            string[] cardBackgrounds = await scope.Page.EvaluateAsync<string[]>(
                "() => Array.from(document.querySelectorAll('.a2ui-surface .a2ui-card')).map(el => getComputedStyle(el).backgroundColor)"
            ).ConfigureAwait(true);
            string[] cspViolations = await GetCspViolationsAsync(scope.Page).ConfigureAwait(true);

            DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
            bool isDark = string.Equals(theme, "dark", StringComparison.Ordinal);
            string expectedOuterBg = tokens.GetCssRgb("color.bg.surface", dark: isDark, composer: true);
            string expectedInnerBg = tokens.GetCssRgb("color.bg.surface-nested", dark: isDark, composer: true);

            Assert.Equal(tokens.GetCssRgb("color.brand.bg", dark: isDark, composer: true), primaryBg);
            Assert.Equal($"{tokens.GetDimensionPx("radius.card", composer: true).ToString("0.####", CultureInfo.InvariantCulture)}px", outerCardRadius);
            Assert.Equal(2, cardBackgrounds.Length);
            Assert.Equal(expectedOuterBg, cardBackgrounds[0]);
            Assert.Equal(expectedInnerBg, cardBackgrounds[1]);
            Assert.Empty(cspViolations);

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Theory]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task AxeWcag22Aa_ComposerOverlay_NestedCardsButtonsAndValidation_HasNoViolationsAsync(string theme)
    {
        string surfaceId = NewSurfaceId($"axe-composer-{theme}");
        const string ComponentsJson = """
            [
              { "id": "outerCard", "component": "Card", "child": "outerColumn" },
              { "id": "outerColumn", "component": "Column", "children": ["innerCard", "btnRow", "errorField", "warningField", "infoField"] },
              { "id": "innerCard", "component": "Card", "child": "innerText" },
              { "id": "innerText", "component": "Text", "text": "Nested card content under Composer" },
              { "id": "btnRow", "component": "Row", "children": ["defaultBtn", "primaryBtn", "borderlessBtn"] },
              { "id": "defaultBtn", "component": "Button", "child": "defaultLbl", "action": { "event": { "name": "default_act" } } },
              { "id": "defaultLbl", "component": "Text", "text": "Default" },
              { "id": "primaryBtn", "component": "Button", "variant": "primary", "child": "primaryLbl", "action": { "event": { "name": "primary_act" } } },
              { "id": "primaryLbl", "component": "Text", "text": "Primary" },
              { "id": "borderlessBtn", "component": "Button", "variant": "borderless", "child": "borderlessLbl", "action": { "event": { "name": "borderless_act" } } },
              { "id": "borderlessLbl", "component": "Text", "text": "Borderless" },
              {
                "id": "errorField",
                "component": "TextField",
                "label": "Error field",
                "variant": "shortText",
                "value": { "@path": "/form/errorValue" },
                "@checks": [{ "condition": { "@path": "/checks/error" }, "message": "Required value missing." }]
              },
              {
                "id": "warningField",
                "component": "TextField",
                "label": "Warning field",
                "variant": "shortText",
                "value": { "@path": "/form/warningValue" },
                "@checks": [{ "condition": { "@path": "/checks/warning" }, "message": "Verify this value before submitting." }]
              },
              {
                "id": "infoField",
                "component": "TextField",
                "label": "Info field",
                "variant": "shortText",
                "value": { "@path": "/form/infoValue" },
                "@checks": [{ "condition": { "@path": "/checks/info" }, "message": "Optional metadata improves searchability." }]
              }
            ]
            """;
        const string DataModelJson = """
            {
              "form": { "errorValue": "", "warningValue": "draft", "infoValue": "sample" },
              "checks": {
                "error": { "valid": false, "severity": "error", "message": "Required value missing." },
                "warning": { "valid": false, "severity": "warning", "message": "Verify this value before submitting." },
                "info": { "valid": false, "severity": "info", "message": "Optional metadata improves searchability." }
              }
            }
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"AxeComposer-{theme}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce })
            .ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, DataModelJson)
            .ConfigureAwait(true);
        try
        {
            await scope.Page.EvaluateAsync(
                "t => { document.documentElement.dataset.a2uiTheme = t; }",
                theme
            ).ConfigureAwait(true);
            bool loaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(
                scope.Page,
                PlaywrightRendererTestDriver.ComposerCssHref
            ).ConfigureAwait(true);
            Assert.True(loaded);

            string[] cspViolations = await GetCspViolationsAsync(scope.Page).ConfigureAwait(true);
            Assert.Empty(cspViolations);

            DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
            bool isDark = string.Equals(theme, "dark", StringComparison.Ordinal);
            string primaryBg = await scope.Page.EvaluateAsync<string>(
                "() => getComputedStyle(document.querySelector('.a2ui-button[data-variant=\"primary\"]')).backgroundColor"
            ).ConfigureAwait(true);
            Assert.Equal(tokens.GetCssRgb("color.brand.bg", dark: isDark, composer: true), primaryBg);

            Assert.Equal(1, await scope.Page.Locator("[data-a2ui-id='errorField'] .a2ui-validation-error[data-severity='error']").CountAsync().ConfigureAwait(true));
            Assert.Equal(1, await scope.Page.Locator("[data-a2ui-id='warningField'] .a2ui-validation-error[data-severity='warning']").CountAsync().ConfigureAwait(true));
            Assert.Equal(1, await scope.Page.Locator("[data-a2ui-id='infoField'] .a2ui-validation-error[data-severity='info']").CountAsync().ConfigureAwait(true));

            AxeResult result = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(result, $"Composer overlay nested cards + buttons + validation ({theme})");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Theory]
    [InlineData("fluent2", "light")]
    [InlineData("fluent2", "dark")]
    [InlineData("composer", "light")]
    [InlineData("composer", "dark")]
    public async Task AxeWcag22Aa_InteractiveStates_TabsModalChipsAndValidation_HasNoViolationsAsync(
        string preset,
        string theme
    )
    {
        string surfaceId = NewSurfaceId($"axe-interactive-{preset}-{theme}");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Column", "children": ["tabs", "chips", "errorField", "warningField", "infoField", "modal"] },
              {
                "id": "tabs",
                "component": "Tabs",
                "tabs": [
                  { "title": "Overview", "child": "tab1Text" },
                  { "title": "Details", "child": "tab2Text" }
                ]
              },
              { "id": "tab1Text", "component": "Text", "text": "Overview panel text" },
              { "id": "tab2Text", "component": "Text", "text": "Details panel text" },
              {
                "id": "chips",
                "component": "ChoicePicker",
                "label": "Filter tags",
                "variant": "multipleSelection",
                "displayStyle": "chips",
                "options": [
                  { "label": "Alpha", "value": "alpha" },
                  { "label": "Beta", "value": "beta" }
                ],
                "value": { "@path": "/tags" }
              },
              {
                "id": "errorField",
                "component": "TextField",
                "label": "Error field",
                "value": { "@path": "/form/error" },
                "@checks": [{ "condition": { "@path": "/checks/error" }, "message": "Enter a valid value." }]
              },
              {
                "id": "warningField",
                "component": "TextField",
                "label": "Warning field",
                "value": { "@path": "/form/warning" },
                "@checks": [{ "condition": { "@path": "/checks/warning" }, "message": "Double-check this value." }]
              },
              {
                "id": "infoField",
                "component": "TextField",
                "label": "Info field",
                "value": { "@path": "/form/info" },
                "@checks": [{ "condition": { "@path": "/checks/info" }, "message": "Helpful context message." }]
              },
              { "id": "modal", "component": "Modal", "trigger": "openBtn", "content": "modalBody" },
              { "id": "openBtn", "component": "Button", "variant": "primary", "child": "openLbl", "action": { "event": { "name": "open_modal" } } },
              { "id": "openLbl", "component": "Text", "text": "Open Dialog" },
              { "id": "modalBody", "component": "Text", "text": "Accessible dialog content." }
            ]
            """;
        const string DataModelJson = """
            {
              "tags": ["alpha"],
              "form": { "error": "", "warning": "draft", "info": "ok" },
              "checks": {
                "error": { "valid": false, "severity": "error", "message": "Enter a valid value." },
                "warning": { "valid": false, "severity": "warning", "message": "Double-check this value." },
                "info": { "valid": false, "severity": "info", "message": "Helpful context message." }
              }
            }
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"AxeInteractive-{preset}-{theme}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce })
            .ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, DataModelJson)
            .ConfigureAwait(true);
        try
        {
            await scope.Page.EvaluateAsync(
                "t => { document.documentElement.dataset.a2uiTheme = t; }",
                theme
            ).ConfigureAwait(true);

            if (string.Equals(preset, "composer", StringComparison.Ordinal))
            {
                bool loaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(
                    scope.Page,
                    PlaywrightRendererTestDriver.ComposerCssHref
                ).ConfigureAwait(true);
                Assert.True(loaded);
            }

            // Activate second tab so active/inactive tab states are scanned.
            await scope.Page.Locator("[role='tab']", new PageLocatorOptions { HasTextString = "Details" })
                .ClickAsync()
                .ConfigureAwait(true);

            // Toggle Beta chip and verify both pressed and unpressed chip states exist after clicking Alpha off.
            await scope.Page.Locator("button.a2ui-chip", new PageLocatorOptions { HasTextString = "Beta" })
                .ClickAsync()
                .ConfigureAwait(true);
            await scope.Page.Locator("button.a2ui-chip", new PageLocatorOptions { HasTextString = "Alpha" })
                .ClickAsync()
                .ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            Assert.Equal(1, await scope.Page.Locator("button.a2ui-chip[aria-pressed='true']").CountAsync().ConfigureAwait(true));
            Assert.Equal(1, await scope.Page.Locator("button.a2ui-chip[aria-pressed='false']").CountAsync().ConfigureAwait(true));
            Assert.Empty(await GetCspViolationsAsync(scope.Page).ConfigureAwait(true));

            AxeResult interactiveResult = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(interactiveResult, $"Interactive states tabs+chips+validation ({preset}/{theme})");

            // Clear any style-src-elem violations injected by axe-core itself before verifying modal open CSP.
            await scope.Page.EvaluateAsync("() => { window.__cspViolations = []; }").ConfigureAwait(true);

            // Open modal dialog and verify CSP + WCAG 2.2 AA with dialog open.
            await scope.Page.Locator("[data-a2ui-id='openBtn'] button, button[data-a2ui-id='openBtn']").First
                .ClickAsync()
                .ConfigureAwait(true);
            await scope.Page.Locator("dialog.a2ui-modal[open]")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5_000 })
                .ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            Assert.Empty(await GetCspViolationsAsync(scope.Page).ConfigureAwait(true));
            AxeResult modalResult = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(modalResult, $"Open modal dialog ({preset}/{theme})");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Theory]
    [InlineData("fluent2")]
    [InlineData("composer")]
    public async Task DarkMode_SvgIcons_InheritForegroundFillAndPreserveSizingAsync(string preset)
    {
        string surfaceId = NewSurfaceId($"dark-svg-icons-{preset}");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Card", "child": "layout" },
              { "id": "layout", "component": "Column", "children": ["caption", "iconRow", "btnRow"] },
              { "id": "caption", "component": "Text", "text": "Icons" },
              { "id": "iconRow", "component": "Row", "children": ["sendIcon", "starIcon"] },
              { "id": "sendIcon", "component": "Icon", "name": "send" },
              { "id": "starIcon", "component": "Icon", "name": "star" },
              { "id": "btnRow", "component": "Row", "children": ["defaultBtn", "primaryBtn", "borderlessBtn"] },
              { "id": "defaultBtn", "component": "Button", "child": "defaultBtnRow", "action": { "event": { "name": "default_act" } } },
              { "id": "defaultBtnRow", "component": "Row", "children": ["defaultBtnIcon", "defaultBtnLbl"] },
              { "id": "defaultBtnIcon", "component": "Icon", "name": "send" },
              { "id": "defaultBtnLbl", "component": "Text", "text": "Default" },
              { "id": "primaryBtn", "component": "Button", "variant": "primary", "child": "primaryBtnRow", "action": { "event": { "name": "primary_act" } } },
              { "id": "primaryBtnRow", "component": "Row", "children": ["primaryBtnIcon", "primaryBtnLbl"] },
              { "id": "primaryBtnIcon", "component": "Icon", "name": "star" },
              { "id": "primaryBtnLbl", "component": "Text", "text": "Primary" },
              { "id": "borderlessBtn", "component": "Button", "variant": "borderless", "child": "borderlessBtnRow", "action": { "event": { "name": "borderless_act" } } },
              { "id": "borderlessBtnRow", "component": "Row", "children": ["borderlessBtnIcon", "borderlessBtnLbl"] },
              { "id": "borderlessBtnIcon", "component": "Icon", "name": "send" },
              { "id": "borderlessBtnLbl", "component": "Text", "text": "Borderless" }
            ]
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"DarkSvgIcons-{preset}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce })
            .ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson)
            .ConfigureAwait(true);
        try
        {
            await scope.Page.EvaluateAsync("() => { document.documentElement.dataset.a2uiTheme = 'dark'; }")
                .ConfigureAwait(true);

            bool isComposer = string.Equals(preset, "composer", StringComparison.Ordinal);
            if (isComposer)
            {
                bool loaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(
                    scope.Page,
                    PlaywrightRendererTestDriver.ComposerCssHref
                ).ConfigureAwait(true);
                Assert.True(loaded);
            }

            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            DesignTokenTestHelper tokens = DesignTokenTestHelper.Default;
            string fgDefault = tokens.GetCssRgb("color.fg.default", dark: true, composer: isComposer);
            string brandFg = tokens.GetCssRgb("color.brand.fg", dark: true, composer: isComposer);
            string brandText = tokens.GetCssRgb("color.brand.text", dark: true, composer: isComposer);

            (string Id, string ExpectedColor)[] expectedIcons =
            [
                ("sendIcon", fgDefault),
                ("starIcon", fgDefault),
                ("defaultBtnIcon", fgDefault),
                ("primaryBtnIcon", brandFg),
                ("borderlessBtnIcon", brandText),
            ];

            string[][] actualIcons = await scope.Page.EvaluateAsync<string[][]>(
                """
                ids => ids.map(id => {
                    const svg = document.querySelector(`[data-a2ui-id="${id}"] svg.a2ui-icon`);
                    if (!svg) {
                        return [id, '', '', '', '', ''];
                    }
                    const path = svg.querySelector('path');
                    const svgStyle = getComputedStyle(svg);
                    const pathStyle = path ? getComputedStyle(path) : null;
                    return [
                        id,
                        svgStyle.fill,
                        svgStyle.color,
                        pathStyle ? pathStyle.fill : '',
                        svgStyle.width,
                        svgStyle.height
                    ];
                })
                """,
                expectedIcons.Select(item => item.Id).ToArray()
            ).ConfigureAwait(true);

            Assert.Equal(expectedIcons.Length, actualIcons.Length);
            for (int i = 0; i < expectedIcons.Length; i++)
            {
                (string id, string expectedRgb) = expectedIcons[i];
                string[] entry = actualIcons[i];
                Assert.Equal(id, entry[0]);
                Assert.NotEqual("rgb(0, 0, 0)", entry[1]);
                Assert.Equal(expectedRgb, entry[1]);
                Assert.Equal(entry[2], entry[1]);
                Assert.Equal(expectedRgb, entry[3]);
                Assert.Equal("24px", entry[4]);
                Assert.Equal("24px", entry[5]);
            }

            Assert.Empty(await GetCspViolationsAsync(scope.Page).ConfigureAwait(true));
            AxeResult result = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(result, $"Dark mode SVG icons ({preset})");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Fact]
    public async Task OmittedDefaultStylesheet_RendersFunctionalAndAccessibleSurfaceAsync()
    {
        string surfaceId = NewSurfaceId("omitted-stylesheet");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Card", "child": "formColumn" },
              { "id": "formColumn", "component": "Column", "children": ["nameField", "submitBtn"] },
              {
                "id": "nameField",
                "component": "TextField",
                "label": "Full name",
                "variant": "shortText",
                "value": { "@path": "/profile/name" }
              },
              {
                "id": "submitBtn",
                "component": "Button",
                "child": "submitLabel",
                "action": { "event": { "name": "submit_form", "context": {} } }
              },
              { "id": "submitLabel", "component": "Text", "text": "Submit" }
            ]
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync(nameof(this.OmittedDefaultStylesheet_RendersFunctionalAndAccessibleSurfaceAsync))
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, """{ "profile": { "name": "" } }""")
            .ConfigureAwait(true);
        try
        {
            // Disable the default stylesheet link so the surface renders with browser defaults only.
            int disabledCount = await scope.Page.EvaluateAsync<int>(
                """
                () => {
                    const links = Array.from(document.querySelectorAll('link[href*="a2ui-default.css"]'));
                    for (const link of links) {
                        link.disabled = true;
                    }
                    return links.length;
                }
                """
            ).ConfigureAwait(true);
            Assert.True(disabledCount > 0);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            ILocator input = scope.Page.GetByLabel("Full name");
            await input.FillAsync("Grace Hopper").ConfigureAwait(true);
            Assert.Equal("Grace Hopper", await input.InputValueAsync().ConfigureAwait(true));

            ILocator button = scope.Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" });
            await button.ClickAsync().ConfigureAwait(true);
            await session.RefreshOnCircuitAsync().ConfigureAwait(true);
            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            Assert.Single(session.Actions);
            Assert.Equal("submit_form", session.Actions[0].ActionName);

            AxeResult result = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(result, "Surface without default stylesheet");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    [Theory]
    [InlineData("fluent2", "light")]
    [InlineData("fluent2", "dark")]
    [InlineData("composer", "light")]
    [InlineData("composer", "dark")]
    public async Task ReconciledCss_AndCustomSecondaryVariant_VerifyComputedStylesAndStrictCspAsync(
        string preset,
        string mode
    )
    {
        string surfaceId = NewSurfaceId($"blz-parity-{preset}-{mode}");
        const string ComponentsJson = """
            [
              { "id": "root", "component": "Card", "child": "col" },
              { "id": "col", "component": "Column", "children": ["tf", "ta", "dt", "cp", "aud", "vid", "sl", "btnRow", "cb", "mdl"] },
              { "id": "tf", "component": "TextField", "label": "Name", "placeholder": "Enter name", "variant": "shortText", "value": { "@path": "/name" },
                "@checks": [{ "condition": { "@path": "/badCheck" }, "message": "Required field." }] },
              { "id": "ta", "component": "TextField", "label": "Notes", "variant": "longText", "value": { "@path": "/notes" } },
              { "id": "dt", "component": "DateTimeInput", "label": "When", "enableDate": true, "enableTime": true, "value": { "@path": "/when" } },
              { "id": "cp", "component": "ChoicePicker", "label": "Pick", "variant": "multipleSelection", "displayStyle": "chips", "filterable": true,
                "options": [{ "label": "Alpha", "value": "a" }, { "label": "Beta", "value": "b" }], "value": { "@path": "/pick" } },
              { "id": "aud", "component": "AudioPlayer", "url": "data:audio/wav;base64,UklGRiQAAABXQVZFZm10IBAAAAABAAEAQB8AAEAfAAABAAgAZGF0YQAAAAA=", "description": "Audio caption" },
              { "id": "vid", "component": "Video", "url": "https://example.com/v.mp4" },
              { "id": "sl", "component": "Slider", "label": "Volume", "min": 0, "max": 100, "value": { "@path": "/vol" } },
              { "id": "btnRow", "component": "Row", "children": ["btnPrimary", "btnSecondary", "btnBlocked"] },
              { "id": "btnPrimary", "component": "Button", "variant": "primary", "child": "btnPrimaryLbl", "action": { "event": { "name": "p" } } },
              { "id": "btnPrimaryLbl", "component": "Text", "text": "Primary", "variant": "body" },
              { "id": "btnSecondary", "component": "Button", "variant": "secondary", "child": "btnSecondaryLbl", "action": { "event": { "name": "s" } } },
              { "id": "btnSecondaryLbl", "component": "Text", "text": "Secondary", "variant": "body" },
              { "id": "btnBlocked", "component": "Button", "child": "btnBlockedLbl", "action": { "event": { "name": "b" } },
                "@checks": [{ "condition": { "@path": "/badCheck" }, "message": "Fix inputs." }] },
              { "id": "btnBlockedLbl", "component": "Text", "text": "Blocked" },
              { "id": "cb", "component": "CheckBox", "label": "Confirm", "value": { "@path": "/agree" },
                "@checks": [{ "condition": { "@path": "/badCheck" }, "message": "Must accept." }] },
              { "id": "mdl", "component": "Modal", "trigger": "mdlBtn", "content": "mdlBody" },
              { "id": "mdlBtn", "component": "Button", "child": "mdlBtnLbl", "action": { "event": { "name": "open_mdl" } } },
              { "id": "mdlBtnLbl", "component": "Text", "text": "Open modal" },
              { "id": "mdlBody", "component": "Text", "text": "Modal content" }
            ]
            """;
        const string DataModelJson = """
            {
              "name": "",
              "notes": "Hello",
              "when": "2026-06-15T14:30:00",
              "pick": ["a"],
              "vol": 55,
              "agree": false,
              "badCheck": { "valid": false, "severity": "error", "message": "Error" }
            }
            """;

        PlaywrightPageScope scope = await this._browserFixture
            .OpenPageAsync($"ReconciledCss-{preset}-{mode}")
            .ConfigureAwait(true);
        await using var _ = scope.ConfigureAwait(true);

        await AttachCspViolationListenerAsync(scope.Page).ConfigureAwait(true);
        await scope.Page.EmulateMediaAsync(new PageEmulateMediaOptions { ReducedMotion = ReducedMotion.Reduce })
            .ConfigureAwait(true);

        E2eHarnessSession session = await this
            .MountHarnessAsync(scope, surfaceId, ComponentsJson, DataModelJson)
            .ConfigureAwait(true);
        try
        {
            await scope.Page.EvaluateAsync("m => { document.documentElement.dataset.a2uiTheme = m; }", mode)
                .ConfigureAwait(true);
            if (string.Equals(preset, "composer", StringComparison.Ordinal))
            {
                bool loaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(
                    scope.Page,
                    PlaywrightRendererTestDriver.ComposerCssHref
                ).ConfigureAwait(true);
                Assert.True(loaded);
            }

            await scope.Page.RouteAsync(
                "**/a2ui-custom-secondary-test.css",
                route => route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "text/css",
                    Body = ":root { --custom-secondary-bg: rgb(114, 46, 209); --custom-secondary-fg: rgb(255, 255, 255); } .a2ui-button[data-variant=\"secondary\"] { background-color: var(--custom-secondary-bg); --_a2ui-text-color: var(--custom-secondary-fg); color: var(--_a2ui-text-color); border-color: var(--custom-secondary-bg); }",
                })
            ).ConfigureAwait(true);
            bool customLoaded = await PlaywrightRendererTestDriver.LoadStylesheetAsync(
                scope.Page,
                "/a2ui-custom-secondary-test.css"
            ).ConfigureAwait(true);
            Assert.True(customLoaded);

            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(true);

            // Assert zero CSP violations before RunWcag22AaScanAsync, because axe-core injects an inline <style> tag.
            string[] csp = await GetCspViolationsAsync(scope.Page).ConfigureAwait(true);
            Assert.Empty(csp);

            string[] failures = await scope.Page.EvaluateAsync<string[]>(
                """
                () => {
                    const errs = [];
                    const check = (cond, msg) => { if (!cond) errs.push(msg); };
                    const aud = document.querySelector('figure.a2ui-audio-player');
                    check(aud && getComputedStyle(aud).marginTop === '0px', 'audio figure marginTop != 0px');
                    check(aud && aud.firstElementChild?.tagName === 'FIGCAPTION', 'audio figcaption not above audio');

                    const vid = document.querySelector('.a2ui-video');
                    check(vid && parseFloat(getComputedStyle(vid).maxHeight) <= 400, 'video maxHeight not <= 400px');

                    const valErr = document.querySelector('.a2ui-validation-error');
                    if (!valErr) {
                        errs.push('missing .a2ui-validation-error');
                    } else {
                        const vs = getComputedStyle(valErr);
                        check(vs.borderTopWidth === '1px' && vs.borderRightWidth === '1px' && vs.borderBottomWidth === '1px' && vs.borderLeftWidth === '1px',
                              `validation border widths not all 1px: ${vs.borderTopWidth}/${vs.borderRightWidth}/${vs.borderBottomWidth}/${vs.borderLeftWidth}`);
                    }

                    const btnPrimary = document.querySelector('button.a2ui-button[data-variant="primary"]');
                    const btnText = btnPrimary?.querySelector('.a2ui-text');
                    check(btnPrimary && btnText && getComputedStyle(btnText).fontWeight === getComputedStyle(btnPrimary).fontWeight,
                          'button child .a2ui-text fontWeight does not match button fontWeight');

                    const btnSecondary = document.querySelector('button.a2ui-button[data-variant="secondary"]');
                    check(btnSecondary && getComputedStyle(btnSecondary).backgroundColor === 'rgb(114, 46, 209)',
                          `custom secondary variant bg mismatch: ${btnSecondary ? getComputedStyle(btnSecondary).backgroundColor : 'missing'}`);

                    const btnWrap = document.querySelector('.a2ui-button-wrapper');
                    check(btnWrap && getComputedStyle(btnWrap).flexDirection === 'column', 'button wrapper not flex column');

                    const cbWrap = document.querySelector('.a2ui-checkbox-wrapper');
                    check(cbWrap && getComputedStyle(cbWrap).flexDirection === 'column', 'checkbox wrapper not flex column');

                    const dtPair = document.querySelector('.a2ui-datetime-pair');
                    const dInput = dtPair?.querySelector('input[type="date"]');
                    const tInput = dtPair?.querySelector('input[type="time"]');
                    check(dInput && tInput, 'missing dual date/time inputs');
                    if (dInput && tInput) {
                        const dr = dInput.getBoundingClientRect();
                        const tr = tInput.getBoundingClientRect();
                        check(Math.abs(dr.top - tr.top) <= 2, `dual date/time inputs not side-by-side: ${dr.top} vs ${tr.top}`);
                        check(Math.abs(dr.width - tr.width) <= 2, `dual date/time inputs not equal width: ${dr.width} vs ${tr.width}`);
                    }

                    const slOut = document.querySelector('output.a2ui-slider-value');
                    check(slOut && slOut.textContent?.trim() === '55', `slider output mismatch: ${slOut?.textContent}`);

                    const tf = document.querySelector('input.a2ui-textfield');
                    check(tf && parseFloat(getComputedStyle(tf).borderTopWidth) >= 1 && parseFloat(getComputedStyle(tf).paddingLeft) > 0,
                          'textfield missing input token border/padding');

                    const filter = document.querySelector('input.a2ui-choice-picker-filter');
                    check(filter && parseFloat(getComputedStyle(filter).borderTopWidth) >= 1 && parseFloat(getComputedStyle(filter).paddingLeft) > 0,
                          'choice-picker filter missing input token border/padding');

                    const chips = document.querySelector('.a2ui-choice-picker-chip-list');
                    check(chips && getComputedStyle(chips).display === 'flex' && getComputedStyle(chips).flexWrap === 'wrap',
                          'choice-picker chip list not flex-wrap');

                    const modalClose = document.querySelector('.a2ui-modal-close');
                    check(modalClose && getComputedStyle(modalClose).display === 'flex',
                          'modal close button missing flex alignment rule');

                    return errs;
                }
                """
            ).ConfigureAwait(true);

            Assert.True(failures.Length == 0, $"Blazor parity style checks failed ({preset}/{mode}):\n{string.Join('\n', failures)}");

            AxeResult axe = await AxeScan.RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AxeScan.AssertNoAxeViolations(axe, $"ReconciledCss-{preset}-{mode}");

            scope.MarkPassed();
        }
        finally
        {
            this._factory.HarnessStore.Remove(session.SessionId);
        }
    }

    private static Task<IAsyncDisposable> AttachCspViolationListenerAsync(IPage page) =>
        page.AddInitScriptAsync(CspViolationInitScript);

    private static Task<string[]> GetCspViolationsAsync(IPage page) =>
        page.EvaluateAsync<string[]>(
            "() => (window.__cspViolations || []).map(v => `${v.effectiveDirective}: ${v.blockedURI} (${v.sourceFile}:${v.lineNumber})`)"
        );

    private async Task<E2eHarnessSession> MountHarnessAsync(
        PlaywrightPageScope scope,
        string surfaceId,
        string componentsJson,
        string dataModelJson = "{}"
    )
    {
        string sessionId = Guid.NewGuid().ToString("N");
        string envelope = CreateSurfaceEnvelope(surfaceId, componentsJson, dataModelJson);

        SurfaceManager surfaceManager = new();
        E2eHarnessSession session = new(sessionId, surfaceManager, surfaceId);
        session.ProcessPayloads([envelope]);
        this._factory.HarnessStore.Register(session);

        try
        {
            string url = new Uri(this._factory.ServerAddress, $"test-harness/{sessionId}").ToString();
            await scope.Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded })
                .ConfigureAwait(false);

            await scope.Page.Locator(".a2ui-surface[data-a2ui-interactive='true']")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached, Timeout = 15_000 })
                .ConfigureAwait(false);

            await PlaywrightRendererTestDriver.WaitForRenderSettleAsync(scope.Page).ConfigureAwait(false);
            return session;
        }
        catch
        {
            this._factory.HarnessStore.Remove(sessionId);
            throw;
        }
    }

    private static string NewSurfaceId(string slug) => $"{slug}-{Guid.NewGuid():N}";

    private static string CreateSurfaceEnvelope(string surfaceId, string componentsJson, string dataModelJson) =>
        $$"""
        {
          "version": "1.0",
          "createSurface": {
            "surfaceId": "{{surfaceId}}",
            "catalogId": "{{BasicCatalogV1}}",
            "components": {{componentsJson}},
            "dataModel": {{dataModelJson}}
          }
        }
        """;
}
