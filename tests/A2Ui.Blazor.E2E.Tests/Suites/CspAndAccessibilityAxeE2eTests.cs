using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Drivers;
using Blazejewicz.A2Ui.Blazor.E2E.Tests.Fixtures;
using Blazejewicz.A2Ui.Blazor.Gallery.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Surfaces;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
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

        Assert.Empty(violations);
        Assert.Empty(consoleErrors);
        Assert.Empty(pageErrors);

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
            AxeResult result = await RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AssertNoAxeViolations(result, "Card + Form surface");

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
            AxeResult initialResult = await RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AssertNoAxeViolations(initialResult, "Tabs + Modal surface (initial)");

            await scope.Page.Locator("[data-a2ui-id='tabsControl'] [role='tab']").Nth(1).ClickAsync().ConfigureAwait(true);
            await scope.Page.Locator("[data-a2ui-id='openModalBtn'] button").First.ClickAsync().ConfigureAwait(true);
            await scope.Page.WaitForFunctionAsync(
                "() => { const d = document.querySelector(\"[data-a2ui-id='actionsModal'] dialog.a2ui-modal\"); return Boolean(d && d.open); }"
            ).ConfigureAwait(true);

            AxeResult modalOpenResult = await RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AssertNoAxeViolations(modalOpenResult, "Tabs + Modal surface (dialog open)");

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
                "children": ["defaultBtn", "primaryBtn", "borderlessBtn", "dangerBtn"]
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
                "id": "dangerBtn",
                "component": "Button",
                "variant": "danger",
                "child": "dangerBtnLabel",
                "action": { "event": { "name": "danger_action", "context": {} } }
              },
              { "id": "dangerBtnLabel", "component": "Text", "text": "Danger" },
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

            AxeResult result = await RunWcag22AaScanAsync(scope.Page).ConfigureAwait(true);
            AssertNoAxeViolations(result, $"Nested cards + buttons + validation ({theme})");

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
            Assert.Equal("#f5f5f5", canvasBg);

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

    private static Task<AxeResult> RunWcag22AaScanAsync(IPage page) =>
        page.RunAxe(new AxeRunOptions
        {
            RunOnly = RunOnlyOptions.Tags("wcag2a", "wcag2aa", "wcag21aa", "wcag22aa"),
        });

    private static void AssertNoAxeViolations(AxeResult result, string surfaceLabel)
    {
        if (result.Violations is not { Length: > 0 })
        {
            return;
        }

        StringBuilder sb = new();
        sb.Append(CultureInfo.InvariantCulture, $"WCAG 2.2 AA violations on '{surfaceLabel}' ({result.Violations.Length}):");
        foreach (AxeResultItem violation in result.Violations)
        {
            sb.AppendLine();
            sb.Append(CultureInfo.InvariantCulture, $"- [{violation.Impact ?? "unknown"}] {violation.Id}: {violation.Help}");
            foreach (AxeResultNode node in violation.Nodes)
            {
                string target = node.Target is not null ? node.Target.ToString() : "(unknown target)";
                sb.AppendLine();
                sb.Append(CultureInfo.InvariantCulture, $"    target: {target} | html: {node.Html}");
            }
        }

        Assert.Fail(sb.ToString());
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
