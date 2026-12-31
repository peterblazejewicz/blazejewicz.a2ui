using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Blazejewicz.A2Ui.Blazor.Gallery.Client.Components;
using Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;
using Blazejewicz.A2Ui.Gallery.Shared.Corpus;
using Blazejewicz.A2Ui.Gallery.Shared.KitchenSink;
using Blazejewicz.A2Ui.Gallery.Shared.Payloads;
using Blazejewicz.A2Ui.Gallery.Shared.Telemetry;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

public sealed class GalleryWorkspaceTests : BunitContext
{
    // bUnit writes handler and element ids into the markup, and they are new on every render.
    private static readonly Regex s_renderIds = new(" blazor:[^=]+=\"[^\"]*\"");

    private const string SampleV10Json = """
        [
          {"version":"1.0","createSurface":{"surfaceId":"ws-test","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},
          {"version":"1.0","updateDataModel":{"surfaceId":"ws-test","path":"/","value":{"greeting":"Hello"}}},
          {"version":"1.0","updateComponents":{"surfaceId":"ws-test","components":[{"id":"root","component":"Column","children":["lbl","btn"]},{"id":"lbl","component":"Text","text":{"@path":"/greeting"}},{"id":"btn","component":"Button","child":"btnLbl","action":{"event":{"name":"greet","context":{"g":{"@path":"/greeting"}}}}},{"id":"btnLbl","component":"Text","text":"Greet"}]}}
        ]
        """;

    public GalleryWorkspaceTests()
    {
        this.JSInterop.Mode = JSRuntimeMode.Loose;
        this.Services.AddA2UiBlazor(static options => options.AddSampleCustomCatalog());
        this.Services.AddSingleton<GalleryTelemetryCollector>();
        this.Services.AddSingleton<IGalleryExampleSource>(new FakeExampleSource());
        this.AddBunitPersistentComponentState();
        this.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("WebAssembly", true));
    }

    [Fact]
    public void GalleryWorkspace_RendersLiveJsonStepperAndDataModelInspector()
    {
        // Arrange
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>(p => p.Add(c => c.ModeLabel, "Test"));

        // Act: paste v1.0 payload into the JSON tab, which is open first, and render.
        cut.Find("textarea.gallery-json-input").Input(SampleV10Json);
        cut.Find("button.gallery-json-render").Click();

        // Assert: verify rendered surface frame directly (not textarea echo), DataModel JSON, and stepper.
        Assert.Contains("Hello", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
        Assert.Equal("Your JSON", cut.Find(".gallery-preview-header h2").TextContent);
        cut.Find("button[data-tab='data-model']").Click();
        Assert.Contains("\"greeting\"", cut.Find(".gallery-data-model-json").TextContent, StringComparison.Ordinal);

        cut.Find("button[data-action='step-reset']").Click();
        Assert.Equal("0 of 3 messages applied", StepCount(cut));
        Assert.Equal("polite", cut.Find(".gallery-step-count").GetAttribute("aria-live"));

        cut.Find("button[data-action='step-one']").Click();
        Assert.Equal("1 of 3 messages applied", StepCount(cut));

        ChooseMessage(cut, 3);
        Assert.Equal("3 of 3 messages applied", StepCount(cut));
    }

    [Fact]
    public async Task GalleryWorkspace_PayloadLink_LoadsValidAndRejectsOver64KiBAsync()
    {
        // Arrange
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();

        // Act: valid #payload= token with distinct surface text
        const string HashJson = """[{"version":"1.0","createSurface":{"surfaceId":"ws-hash","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},{"version":"1.0","updateComponents":{"surfaceId":"ws-hash","components":[{"id":"root","component":"Text","text":"FromHashPayload"}]}}]""";
        string validFragment = GalleryPayloadCodec.FragmentPrefix + GalleryPayloadCodec.Encode(HashJson);
        await cut.InvokeAsync(() => cut.Instance.OnHashChangedAsync(validFragment)).ConfigureAwait(true);

        // Assert
        Assert.Contains("FromHashPayload", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
        Assert.Equal("Shared JSON", cut.Find(".gallery-preview-header h2").TextContent);
        Assert.StartsWith("[\n  {\n    \"version\": \"1.0\",\n", JsonText(cut), StringComparison.Ordinal);
        Assert.Contains("FromHashPayload", JsonText(cut), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("[aria-current='true']"));
        Assert.Empty(cut.FindAll(".gallery-payload-error"));

        // Act: > 64 KiB decoded payload
        string oversized = """{"p":""" + "\"" + new string('a', GalleryPayloadCodec.MaxDecodedBytes) + "\"}";
        string overToken = System.Buffers.Text.Base64Url.EncodeToString(Encoding.UTF8.GetBytes(oversized));
        await cut.InvokeAsync(() => cut.Instance.OnHashChangedAsync(GalleryPayloadCodec.FragmentPrefix + overToken)).ConfigureAwait(true);

        // Assert: the error is shown, and the earlier surface stays.
        Assert.Contains("64 KiB", cut.Find(".gallery-payload-error").TextContent, StringComparison.Ordinal);
        Assert.Contains("FromHashPayload", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryWorkspace_KitchenSinkCustomCatalogPresetTelemetryAndHostCodeWork()
    {
        // Arrange
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();

        // Kitchen Sink
        cut.Find("button[data-example='kitchen-sink']").Click();
        Assert.Contains("Basic Catalog Text", cut.Markup, StringComparison.Ordinal);

        // Custom catalog sample
        cut.Find("button[data-example='custom-catalog']").Click();
        Assert.Contains("P95 Latency", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("Satisfaction", cut.Markup, StringComparison.Ordinal);

        // Preset (Fluent 2 <-> Composer)
        cut.Find("select.gallery-preset-select").Change("composer");
        Assert.Equal("composer", cut.Find(".gallery-shell").GetAttribute("data-a2ui-preset"));

        // Telemetry panel captures live spans/operations
        cut.Find("button[data-tab='telemetry']").Click();
        Assert.NotEmpty(cut.FindAll(".gallery-telemetry-panel"));
        Assert.NotEmpty(cut.FindAll(".gallery-telemetry-table tbody tr"));

        // Host Integration Code tab
        cut.Find("button[data-tab='host-code']").Click();
        Assert.Contains("AddA2UiBlazor", cut.Find(".gallery-host-code").TextContent, StringComparison.Ordinal);
        Assert.EndsWith("/docs/getting-started.md", cut.Find(".gallery-host-code a").GetAttribute("href"), StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryWorkspace_ChoosingAnotherRow_ReplacesTheCustomCatalogSample()
    {
        // Arrange
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();
        cut.Find("button[data-example='kitchen-sink']").Click();
        cut.Find("button[data-example='custom-catalog']").Click();
        Assert.Contains("P95 Latency", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
        Assert.Equal("custom-catalog", cut.Find("[aria-current='true']").GetAttribute("data-example"));

        // Act
        ExampleRows(cut)[0].Click();

        // Assert
        string surfaceText = cut.Find(".gallery-surface-frame").TextContent;
        Assert.Contains("Initial Fake", surfaceText, StringComparison.Ordinal);
        Assert.DoesNotContain("P95 Latency", surfaceText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "A2UI Blazor Playground")]
    [InlineData(false, "A2UI Blazor Gallery")]
    public void GalleryWorkspace_Heading_MatchesStandalonePlaygroundParameter(bool isStandalonePlayground, string expectedHeading)
    {
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>(
            p => p.Add(c => c.IsStandalonePlayground, isStandalonePlayground));

        Assert.Equal(expectedHeading, cut.Find("header.gallery-header h1").TextContent.Trim());
    }

    [Fact]
    public async Task GalleryWorkspace_DefaultExample_PrefersV10FlightStatusAsync()
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource(CreateMixedExamples()));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();

        Assert.Equal("Flight Status", cut.Find(".gallery-preview-header h2").TextContent.Trim());
        Assert.Contains("New York", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GalleryWorkspace_AsyncCatalogLoad_PreservesValidHashPayloadAsync()
    {
        var tcs = new TaskCompletionSource<IReadOnlyList<GalleryExampleItem>>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using BunitContext ctx = CreateContext(new DeferredExampleSource(tcs.Task));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>(
            p => p.Add(c => c.IsStandalonePlayground, true));

        const string HashJson = """[{"version":"1.0","createSurface":{"surfaceId":"ws-race-valid","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},{"version":"1.0","updateComponents":{"surfaceId":"ws-race-valid","components":[{"id":"root","component":"Text","text":"DeferredCustomPayload"}]}}]""";
        string validFragment = GalleryPayloadCodec.FragmentPrefix + GalleryPayloadCodec.Encode(HashJson);

        await cut.InvokeAsync(() => cut.Instance.OnHashChangedAsync(validFragment)).ConfigureAwait(true);
        Assert.Contains("DeferredCustomPayload", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);

        tcs.SetResult(CreateMixedExamples());
        cut.WaitForAssertion(() =>
            Assert.Contains("All (3)", cut.Find("#gallery-version-filter").TextContent, StringComparison.Ordinal));

        Assert.Contains("DeferredCustomPayload", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".gallery-payload-error"));
    }

    [Fact]
    public async Task GalleryWorkspace_AsyncCatalogLoad_PreservesInvalidHashPayloadErrorAsync()
    {
        var tcs = new TaskCompletionSource<IReadOnlyList<GalleryExampleItem>>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using BunitContext ctx = CreateContext(new DeferredExampleSource(tcs.Task));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>(
            p => p.Add(c => c.IsStandalonePlayground, true));

        await cut.InvokeAsync(() => cut.Instance.OnHashChangedAsync("#payload=!!!invalid!!!")).ConfigureAwait(true);
        Assert.NotEmpty(cut.FindAll(".gallery-payload-error"));

        tcs.SetResult(CreateMixedExamples());
        cut.WaitForAssertion(() =>
            Assert.Contains("All (3)", cut.Find("#gallery-version-filter").TextContent, StringComparison.Ordinal));

        Assert.NotEmpty(cut.FindAll(".gallery-payload-error"));
        Assert.Empty(cut.FindAll(".gallery-surface-frame"));
    }

    [Fact]
    public async Task GalleryWorkspace_ChoosingMessageN_EqualsNSingleStepsForEveryExampleAsync()
    {
        IReadOnlyList<GalleryExampleItem> examples = GalleryCorpusLoader.LoadAll();
        await using BunitContext ctx = CreateContext(new StaticExampleSource(examples));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();
        SurfaceManager surfaces = ctx.Services.GetRequiredService<SurfaceManager>();
        cut.Find("#gallery-version-filter").Change("all");

        int rowCount = ExampleRows(cut).Count;
        Assert.Equal(79, rowCount);
        for (int row = 0; row < rowCount; row++)
        {
            ExampleRows(cut)[row].Click();
            string label = ExampleRows(cut)[row].TextContent;
            int messageCount = cut.FindAll("button.gallery-message").Count;

            List<string> stepped = [];
            cut.Find("button[data-action='step-reset']").Click();
            for (int number = 1; number <= messageCount; number++)
            {
                cut.Find("button[data-action='step-one']").Click();
                stepped.Add(Shown());
            }

            Assert.True(cut.Find("button[data-action='step-one']").HasAttribute("disabled"), label);
            for (int number = messageCount; number >= 1; number--)
            {
                ChooseMessage(cut, number);
                Assert.Equal($"{number} of {messageCount} messages applied", StepCount(cut));
                Assert.Equal(number, cut.FindAll("button.gallery-message[aria-pressed='true']").Count);
                Assert.True(stepped[number - 1] == Shown(), $"{label}: message {number} differs from {number} single steps.");
            }
        }

        string Shown() =>
            s_renderIds.Replace(cut.Find(".gallery-surface-frame").InnerHtml, string.Empty) + string.Concat(surfaces.GetSurfaces().Select(static surface => surface.DataModel.ToJson()));
    }

    [Fact]
    public async Task GalleryWorkspace_ChoosingMessageAfterTyping_DropsTheTypedValueAsync()
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource([CreateFormExample()]));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();
        cut.Find(".a2ui-surface input").Input("typed");
        Assert.Equal("typed", NameField(cut));

        ChooseMessage(cut, 2);
        Assert.True(string.IsNullOrEmpty(NameField(cut)));

        ChooseMessage(cut, 3);
        Assert.Equal("Ada", NameField(cut));
    }

    [Fact]
    public async Task GalleryWorkspace_Filters_CountExamplesAndKeepRowsDistinctAsync()
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource(GalleryCorpusLoader.LoadAll()));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();

        Assert.Equal(["v1.0 (36)", "v0.9 and v0.9.1 (43)", "All (79)"], cut.FindAll("#gallery-version-filter option").Select(static option => option.TextContent));
        Assert.Equal("v1.0", cut.Find("#gallery-version-filter").GetAttribute("value"));
        Assert.Equal(36, ExampleRows(cut).Count);
        Assert.Empty(cut.FindAll(".example-version"));
        Assert.Equal("Flight Status", cut.Find("[aria-current='true']").TextContent.Trim());

        cut.Find("#gallery-version-filter").Change("all");
        string[] labels = [.. ExampleRows(cut).Select(static row => string.Join(' ', row.Children.Select(static part => part.TextContent)))];
        Assert.Equal(79, labels.Distinct().Count());
        Assert.Equal(["Login Form v1.0", "Login Form v0.9.1", "Login Form v0.9.1, minimal"], labels.Where(static label => label.StartsWith("Login Form", StringComparison.Ordinal)));
        string[] titles = [.. ExampleRows(cut).Select(static row => row.QuerySelector(".example-title")!.TextContent)];
        Assert.Equal(titles.Order(StringComparer.OrdinalIgnoreCase), titles);

        // The first text matches titles only, and the second file names only.
        cut.Find("input[type='search']").Input("login form");
        Assert.Equal(["v1.0", "v0.9.1", "v0.9.1, minimal"], cut.FindAll(".example-version").Select(static version => version.TextContent));
        cut.Find("input[type='search']").Input("login-form");
        Assert.Equal(["v1.0", "v0.9.1"], cut.FindAll(".example-version").Select(static version => version.TextContent));
        ExampleRows(cut)[0].Click();
        Assert.StartsWith("[\n  {\n    \"version\": \"1.0\",\n", JsonText(cut), StringComparison.Ordinal);
        Assert.Contains("Don't have an account?", JsonText(cut), StringComparison.Ordinal);

        cut.Find("input[type='search']").Input("no such example");
        Assert.Empty(ExampleRows(cut));
        Assert.Contains("No example matches that name.", cut.Find(".gallery-example-list").TextContent, StringComparison.Ordinal);
        Assert.Equal($"Kitchen sink, all {GalleryKitchenSink.LoadBasicCatalogComponentNames().Count} components", cut.Find("button[data-example='kitchen-sink']").TextContent.Trim());
    }

    [Theory]
    [InlineData("{ not json", "Invalid JSON")]
    [InlineData("""[{"version":"1.0","updateDataModel":{"surfaceId":"form","path":"/name","value":"New"}}]""", "no createSurface message")]
    [InlineData("""[{"version":"1.0","createSurface":{}}]""", "surfaceId")]
    [InlineData("""[{"version":"1.0","createSurface":{"surfaceId":"own","catalogId":"https://example.com/own.json","components":[{"id":"root","component":"Text","text":"Hi"}]}}]""", "https://example.com/own.json")]
    [InlineData("""[{"version":"1.0","createSurface":{"surfaceId":"own"}},{"version":"1.0","updateComponents":{"surfaceId":"own","components":[{"id":"root","component":"Text","@catalogId":"https://example.com/own.json","text":"Hi"}]}}]""", "https://example.com/own.json")]
    public async Task GalleryWorkspace_RenderingBadJson_KeepsTextSurfaceAndTypedValueAsync(string badJson, string expectedError)
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource([CreateFormExample()]));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();
        cut.Find(".a2ui-surface input").Input("typed");

        cut.Find("textarea.gallery-json-input").Input(badJson);
        cut.Find("button.gallery-json-render").Click();

        IElement error = cut.Find(".gallery-json-error[role='alert']");
        Assert.Contains(expectedError, error.TextContent, StringComparison.Ordinal);
        Assert.Equal(error.Id, cut.Find("textarea.gallery-json-input").GetAttribute("aria-describedby"));
        Assert.Equal("true", cut.Find("textarea.gallery-json-input").GetAttribute("aria-invalid"));
        Assert.Equal(badJson, JsonText(cut));
        Assert.Equal("typed", NameField(cut));
        Assert.Equal("Form", cut.Find(".gallery-preview-header h2").TextContent);
        Assert.Equal("3 of 3 messages applied", StepCount(cut));
        Assert.Empty(cut.FindAll(".gallery-payload-error"));
    }

    [Fact]
    public void GalleryWorkspace_Share_ReportsCopiedBlockedAndOversized()
    {
        BunitJSModuleInterop module = this.JSInterop.SetupModule("./js/gallery-theme.js");
        module.Mode = JSRuntimeMode.Loose;
        module.Setup<bool>("copyText", static _ => true).SetResult(true);
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();

        cut.Find("button.gallery-share").Click();
        Assert.Equal("Link copied", cut.Find("[role='status']").TextContent.Trim());
        Assert.Empty(cut.FindAll("input.gallery-share-link"));
        string copied = Assert.IsType<string>(Assert.Single(module.VerifyInvoke("copyText").Arguments));
        Assert.StartsWith("http://localhost/#payload=", copied, StringComparison.Ordinal);
        ExampleRows(cut)[0].Click();
        Assert.Empty(cut.Find("[role='status']").TextContent.Trim());

        module.Setup<bool>("copyText", static _ => true).SetException(new Microsoft.JSInterop.JSException("Write permission denied."));
        cut.Find("button.gallery-share").Click();
        IElement link = cut.Find("input.gallery-share-link[readonly]");
        Assert.Equal(copied, link.GetAttribute("value"));
        Assert.Equal(JsonText(cut), GalleryPayloadCodec.Decode(copied).PayloadJson);
        Assert.DoesNotContain("Link copied", cut.Find("[role='status']").TextContent, StringComparison.Ordinal);

        cut.Find("textarea.gallery-json-input").Input(new string('a', GalleryPayloadCodec.MaxDecodedBytes + 1));
        cut.Find("button.gallery-share").Click();
        Assert.Contains("64 KiB", cut.Find(".gallery-json-error").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("input.gallery-share-link"));
        Assert.Contains("Initial Fake", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);

        ExampleRows(cut)[0].Click();
        Assert.Empty(cut.FindAll(".gallery-json-error"));
    }

    [Fact]
    public async Task GalleryWorkspace_BadLink_KeepsTheSurfaceUntilARowIsChosenAsync()
    {
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();

        await cut.InvokeAsync(() => cut.Instance.OnHashChangedAsync("#payload=!!!invalid!!!")).ConfigureAwait(true);
        Assert.NotEmpty(cut.FindAll(".gallery-payload-error[role='alert']"));
        Assert.Empty(cut.FindAll(".gallery-json-error"));
        Assert.Contains("Initial Fake", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);

        ExampleRows(cut)[0].Click();
        Assert.Empty(cut.FindAll(".gallery-payload-error"));
    }

    [Fact]
    public async Task GalleryWorkspace_PresetAndTheme_ChangeOnlyTheLookAsync()
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource([CreateFormExample()]));
        BunitJSModuleInterop module = ctx.JSInterop.SetupModule("./js/gallery-theme.js");
        module.Mode = JSRuntimeMode.Loose;
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();
        cut.Find("textarea.gallery-json-input").Input("edited");
        ChooseMessage(cut, 2);
        cut.Find(".a2ui-surface input").Input("typed");

        cut.Find("select.gallery-preset-select").Change("composer");
        cut.Find("button.gallery-theme-toggle").Click();

        Assert.Equal("composer", Assert.Single(module.VerifyInvoke("setGalleryPreset").Arguments));
        IElement shell = cut.Find(".gallery-shell");
        Assert.Equal("composer", shell.GetAttribute("data-a2ui-preset"));
        Assert.Equal("dark", shell.GetAttribute("data-a2ui-theme"));
        Assert.Equal("Light mode", cut.Find("button.gallery-theme-toggle").TextContent.Trim());
        Assert.Equal("Form", cut.Find(".gallery-preview-header h2").TextContent);
        Assert.Equal("2 of 3 messages applied", StepCount(cut));
        Assert.Equal("typed", NameField(cut));
        Assert.Equal("edited", JsonText(cut));
    }

    [Fact]
    public void GalleryWorkspace_Tabs_OpenOnJsonAndLinkToThePanel()
    {
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();

        Assert.Equal(["JSON", "Data model", "Events", "Telemetry", "Host code"], cut.FindAll("[role='tab']").Select(static tab => tab.TextContent.Trim()));
        foreach (string name in (string[])["live-json", "data-model", "log", "telemetry", "host-code"])
        {
            IElement selected = Assert.Single(cut.FindAll("[role='tab'][aria-selected='true']"));
            Assert.Equal(name, selected.GetAttribute("data-tab"));
            Assert.Equal(selected.Id, Assert.Single(cut.FindAll("[role='tab'][tabindex='0']")).Id);
            IElement panel = cut.Find("[role='tabpanel']");
            Assert.Equal(selected.Id, panel.GetAttribute("aria-labelledby"));
            Assert.All(cut.FindAll("[role='tab']"), tab => Assert.Equal(panel.Id, tab.GetAttribute("aria-controls")));

            // Open the next tab, if there is one.
            (selected.NextElementSibling ?? selected).Click();
        }
    }

    [Fact]
    public async Task GalleryWorkspace_Events_ShowNewestFirstUpToTheLimitAsync()
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource([CreateFormExample()]));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();
        cut.Find("button[data-tab='log']").Click();
        Assert.Contains("No events yet", cut.Find("[role='tabpanel']").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("Sign up", cut.Find("[role='tabpanel']").TextContent, StringComparison.Ordinal);

        cut.Find(".a2ui-surface input").Input("typed");
        cut.Find(".a2ui-surface button").Click();
        IReadOnlyList<IElement> entries = cut.FindAll("ol.gallery-event-log li");
        Assert.StartsWith("ACTION", entries[0].TextContent.Trim(), StringComparison.Ordinal);
        Assert.StartsWith("DATA", entries[1].TextContent.Trim(), StringComparison.Ordinal);

        for (int i = 0; i < 60; i++)
        {
            cut.Find(".a2ui-surface input").Input($"typed {i}");
        }

        Assert.Equal(50, cut.FindAll("ol.gallery-event-log li").Count);

        ExampleRows(cut)[0].Click();
        Assert.Empty(cut.FindAll("ol.gallery-event-log"));
    }

    [Fact]
    public async Task GalleryWorkspace_Events_SuggestWhatToTryOnLoginFormAsync()
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource(GalleryCorpusLoader.LoadAll()));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();
        cut.Find("button[data-tab='log']").Click();
        cut.Find("#gallery-version-filter").Change("all");
        cut.Find("input[type='search']").Input("login form");

        // The minimal example comes last. Its form has no Sign up button.
        bool[] hints = [.. Enumerable.Range(0, 3).Select(i =>
        {
            ExampleRows(cut)[i].Click();
            return cut.Find("[role='tabpanel']").TextContent.Contains("Type in the form or choose Sign up.", StringComparison.Ordinal);
        })];
        Assert.Equal([true, true, false], hints);
    }

    [Fact]
    public void GalleryWorkspace_SurfaceArea_ShowsHintsBeforeComponentsArrive()
    {
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();

        cut.Find("button[data-action='step-reset']").Click();
        Assert.Equal("Surface reset. Choose Next message to begin.", cut.Find(".gallery-surface-frame").TextContent.Trim());
        Assert.True(cut.Find("button[data-action='step-reset']").HasAttribute("disabled"));

        cut.Find("button[data-action='step-one']").Click();
        Assert.Equal("Empty surface, ready for components", cut.Find(".gallery-surface-frame").TextContent.Trim());
    }

    [Fact]
    public async Task GalleryWorkspace_LoadFailure_ShowsTheErrorWithoutASurfaceAreaAsync()
    {
        await using BunitContext ctx = CreateContext(new DeferredExampleSource(
            Task.FromException<IReadOnlyList<GalleryExampleItem>>(new HttpRequestException("offline"))));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();

        Assert.Contains("offline", cut.Find(".gallery-main [role='alert']").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".gallery-surface-frame"));
    }

    [Fact]
    public void GalleryWorkspace_DeletedSurface_MakesRoomForTheNextOne()
    {
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();
        const string Catalog = "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json";

        cut.Find("textarea.gallery-json-input").Input($$$"""
            [
              {"version":"1.0","createSurface":{"surfaceId":"first","catalogId":"{{{Catalog}}}"}},
              {"version":"1.0","deleteSurface":{"surfaceId":"first"}},
              {"version":"1.0","createSurface":{"surfaceId":"second","catalogId":"{{{Catalog}}}"}},
              {"version":"1.0","updateComponents":{"surfaceId":"second","components":[{"id":"root","component":"Text","text":"Second surface"}]}}
            ]
            """);
        cut.Find("button.gallery-json-render").Click();

        Assert.Contains("Second surface", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryWorkspace_MessageButtons_NameEachMessage()
    {
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();
        cut.Find("textarea.gallery-json-input").Input(SampleV10Json.Replace("updateDataModel", "unknownMessage", StringComparison.Ordinal));
        cut.Find("button.gallery-json-render").Click();

        Assert.Equal(["1 createSurface", "2 message", "3 updateComponents"], cut.FindAll("button.gallery-message").Select(static button => button.TextContent.Trim()));
        cut.Find("button[data-tab='log']").Click();
        Assert.StartsWith("DIAGNOSTIC", cut.Find("ol.gallery-event-log li").TextContent.Trim(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GalleryWorkspace_HostedAndPlayground_ShowTheirOwnParts(bool isStandalonePlayground)
    {
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>(p => p
            .Add(c => c.ModeLabel, "Test mode")
            .Add(c => c.IsStandalonePlayground, isStandalonePlayground));

        int hostedParts = isStandalonePlayground ? 0 : 1;
        Assert.Equal(hostedParts, cut.FindAll("nav.gallery-nav[aria-label='Render modes']").Count);
        Assert.Equal(hostedParts, cut.FindAll(".gallery-mode-badge").Count);
        Assert.Equal(hostedParts, cut.FindAll(".gallery-shell > a.site-skip-link:first-child[href='http://localhost/#main']").Count);
        Assert.Equal(isStandalonePlayground, cut.Markup.Contains("Your JSON is not sent to a server.", StringComparison.Ordinal));
        Assert.NotNull(cut.Find("main#main"));
    }

    private static BunitContext CreateContext(IGalleryExampleSource source)
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddA2UiBlazor(static options => options.AddSampleCustomCatalog());
        ctx.Services.AddSingleton<GalleryTelemetryCollector>();
        ctx.Services.AddSingleton(source);
        ctx.AddBunitPersistentComponentState();
        ctx.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("WebAssembly", true));
        return ctx;
    }

    private static IReadOnlyList<GalleryExampleItem> CreateMixedExamples() =>
    [
        new GalleryExampleItem(
            Id: "example_1",
            Name: "minimal/1_simple_text.json",
            Title: "Simple Text",
            Filename: "1_simple_text.json",
            Description: "Legacy minimal text example",
            ProtocolVersion: "v0.9.1",
            IsBasic: false,
            RawJsonMessages:
            [
                """{"version":"0.9.1","createSurface":{"surfaceId":"example_1","catalogId":"https://a2ui.org/specification/v0_9_1/minimal_catalog.json"}}""",
                """{"version":"0.9.1","updateComponents":{"surfaceId":"example_1","components":[{"id":"root","component":"Text","text":"Hello, Minimal Catalog!"}]}}""",
            ]),
        new GalleryExampleItem(
            Id: "gallery-login-form",
            Name: "v1_0/basic/login-form.json",
            Title: "Login Form",
            Filename: "login-form.json",
            Description: "Example of login form demonstrating validation checks and logic.",
            ProtocolVersion: "v1.0",
            IsBasic: true,
            RawJsonMessages:
            [
                """{"version":"1.0","createSurface":{"surfaceId":"gallery-login-form","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""",
                """{"version":"1.0","updateComponents":{"surfaceId":"gallery-login-form","components":[{"id":"root","component":"Text","text":"## Welcome back"}]}}""",
            ]),
        CreateExample(
            "Flight Status",
            "flight-status.json",
            """{"version":"1.0","createSurface":{"surfaceId":"flight","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""",
            """{"version":"1.0","updateComponents":{"surfaceId":"flight","components":[{"id":"root","component":"Text","text":"## New York"}]}}"""),
    ];

    private static GalleryExampleItem CreateExample(string title, string filename, params string[] messages) =>
        new(filename, $"v1_0/basic/{filename}", title, filename, $"{title} test example", "v1.0", IsBasic: true, messages);

    /// <summary>An example with a text field bound to <c>/name</c>, which only the last message fills in.</summary>
    private static GalleryExampleItem CreateFormExample() => CreateExample(
        "Form",
        "form.json",
        """{"version":"1.0","createSurface":{"surfaceId":"form","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""",
        """{"version":"1.0","updateComponents":{"surfaceId":"form","components":[{"id":"root","component":"Column","children":["name","send"]},{"id":"name","component":"TextField","label":"Name","value":{"@path":"/name"}},{"id":"send","component":"Button","child":"sendLabel","action":{"event":{"name":"send","context":{}}}},{"id":"sendLabel","component":"Text","text":"Send"}]}}""",
        """{"version":"1.0","updateDataModel":{"surfaceId":"form","path":"/name","value":"Ada"}}""");

    private static string StepCount(IRenderedComponent<GalleryWorkspace> cut) => cut.Find(".gallery-step-count").TextContent;

    private static string? JsonText(IRenderedComponent<GalleryWorkspace> cut) => cut.Find("textarea.gallery-json-input").GetAttribute("value");

    private static string? NameField(IRenderedComponent<GalleryWorkspace> cut) => cut.Find(".a2ui-surface input").GetAttribute("value");

    private static IReadOnlyList<IElement> ExampleRows(IRenderedComponent<GalleryWorkspace> cut) =>
        cut.FindAll(".gallery-example-list button:not([data-example])");

    private static void ChooseMessage(IRenderedComponent<GalleryWorkspace> cut, int number) =>
        cut.FindAll("button.gallery-message")[number - 1].Click();

    private sealed class StaticExampleSource(IReadOnlyList<GalleryExampleItem> items) : IGalleryExampleSource
    {
        public Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default) =>
            Task.FromResult(items);
    }

    private sealed class DeferredExampleSource(Task<IReadOnlyList<GalleryExampleItem>> task) : IGalleryExampleSource
    {
        public Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default) => task;
    }

    private sealed class FakeExampleSource : IGalleryExampleSource
    {
        public Task<IReadOnlyList<GalleryExampleItem>> LoadAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<GalleryExampleItem>>(
            [
                new GalleryExampleItem(
                    Id: "fake-1",
                    Name: "v1_0/basic/fake.json",
                    Title: "Fake Example",
                    Filename: "fake.json",
                    Description: "Fake test example",
                    ProtocolVersion: "v1.0",
                    IsBasic: true,
                    RawJsonMessages:
                    [
                        """{"version":"1.0","createSurface":{"surfaceId":"fake-1","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}}""",
                        """{"version":"1.0","updateComponents":{"surfaceId":"fake-1","components":[{"id":"root","component":"Text","text":"Initial Fake"}]}}""",
                    ]),
            ]);
    }
}
