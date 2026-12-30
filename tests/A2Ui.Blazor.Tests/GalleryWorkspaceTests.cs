using System.Text;
using Blazejewicz.A2Ui.Blazor.Gallery.Client.Components;
using Blazejewicz.A2Ui.Blazor.Gallery.Client.Services;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;
using Blazejewicz.A2Ui.Gallery.Shared.Corpus;
using Blazejewicz.A2Ui.Gallery.Shared.Payloads;
using Blazejewicz.A2Ui.Gallery.Shared.Telemetry;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

public sealed class GalleryWorkspaceTests : BunitContext
{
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

        // Act: switch to Live JSON tab, paste v1.0 payload, render.
        cut.Find("button[data-tab='live-json']").Click();
        cut.Find("textarea.gallery-json-input").Input(SampleV10Json);
        cut.Find("button.gallery-json-render").Click();

        // Assert: verify rendered surface frame directly (not textarea echo), DataModel JSON, and stepper.
        Assert.Contains("Hello", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
        cut.Find("button[data-tab='log']").Click();
        Assert.Contains("\"greeting\"", cut.Find(".gallery-data-model-json").TextContent, StringComparison.Ordinal);

        cut.Find("button[data-action='step-reset']").Click();
        Assert.Contains("0 / 3", cut.Find(".gallery-step-count").TextContent, StringComparison.Ordinal);

        cut.Find("button[data-action='step-one']").Click();
        Assert.Contains("1 / 3", cut.Find(".gallery-step-count").TextContent, StringComparison.Ordinal);

        cut.Find("button[data-action='step-all']").Click();
        Assert.Contains("3 / 3", cut.Find(".gallery-step-count").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryWorkspace_PayloadLink_LoadsValidAndRejectsOver64KiB()
    {
        // Arrange
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();
        cut.Find("button[data-tab='live-json']").Click();

        // Act: valid #payload= token with distinct surface text
        const string HashJson = """[{"version":"1.0","createSurface":{"surfaceId":"ws-hash","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json"}},{"version":"1.0","updateComponents":{"surfaceId":"ws-hash","components":[{"id":"root","component":"Text","text":"FromHashPayload"}]}}]""";
        string validFragment = GalleryPayloadCodec.FragmentPrefix + GalleryPayloadCodec.Encode(HashJson);
        cut.Find("input.gallery-payload-input").Input(validFragment);
        cut.Find("button.gallery-payload-load").Click();

        // Assert
        Assert.Contains("FromHashPayload", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".gallery-payload-error"));

        // Act: > 64 KiB decoded payload
        string oversized = """{"p":""" + "\"" + new string('a', GalleryPayloadCodec.MaxDecodedBytes) + "\"}";
        string overToken = System.Buffers.Text.Base64Url.EncodeToString(Encoding.UTF8.GetBytes(oversized));
        cut.Find("input.gallery-payload-input").Input(GalleryPayloadCodec.FragmentPrefix + overToken);
        cut.Find("button.gallery-payload-load").Click();

        // Assert
        Assert.Contains("64 KiB", cut.Find(".gallery-payload-error").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryWorkspace_KitchenSinkCustomCatalogPresetTelemetryAndHostCodeWork()
    {
        // Arrange
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();

        // Kitchen Sink
        cut.Find("button.gallery-kitchen-sink-btn").Click();
        Assert.Contains("Basic Catalog Text", cut.Markup, StringComparison.Ordinal);

        // Custom catalog toggle
        cut.Find("button.gallery-custom-catalog-toggle").Click();
        Assert.Contains("P95 Latency", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("Satisfaction", cut.Markup, StringComparison.Ordinal);

        // Preset toggle (Fluent 2 <-> Composer)
        cut.Find("button.gallery-preset-toggle").Click();
        Assert.Equal("composer", cut.Find(".gallery-shell").GetAttribute("data-a2ui-preset"));

        // Telemetry panel captures live spans/operations
        cut.Find("button[data-tab='telemetry']").Click();
        Assert.NotEmpty(cut.FindAll(".gallery-telemetry-panel"));
        Assert.NotEmpty(cut.FindAll(".gallery-telemetry-table tbody tr"));

        // Host Integration Code tab
        cut.Find("button[data-tab='host-code']").Click();
        Assert.Contains("AddA2UiBlazor", cut.Find(".gallery-host-code").TextContent, StringComparison.Ordinal);
        Assert.Contains("AddA2UiAvalonia", cut.Find(".gallery-host-code").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void GalleryWorkspace_ToggleCustomCatalogOffAfterKitchenSink_FallsBackToFirstExample()
    {
        // Arrange
        IRenderedComponent<GalleryWorkspace> cut = this.Render<GalleryWorkspace>();
        cut.Find("button.gallery-kitchen-sink-btn").Click();

        // Act: toggle Custom Catalog On, then Off with no prior example selected.
        cut.Find("button.gallery-custom-catalog-toggle").Click();
        Assert.Contains("P95 Latency", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);

        cut.Find("button.gallery-custom-catalog-toggle").Click();

        // Assert: falls back to the first example instead of leaving Custom Catalog rendered.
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
    public async Task GalleryWorkspace_DefaultExample_PrefersV10LoginFormOverLegacySimpleTextAsync()
    {
        await using BunitContext ctx = CreateContext(new StaticExampleSource(CreateLegacyAndLoginExamples()));
        IRenderedComponent<GalleryWorkspace> cut = ctx.Render<GalleryWorkspace>();

        Assert.Equal("Login Form", cut.Find(".gallery-preview-header h2").TextContent.Trim());
        Assert.Contains("Welcome back", cut.Find(".gallery-surface-frame").TextContent, StringComparison.Ordinal);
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

        tcs.SetResult(CreateLegacyAndLoginExamples());
        cut.WaitForAssertion(() =>
            Assert.Contains("All (2)", cut.Find("#gallery-version-filter").TextContent, StringComparison.Ordinal));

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

        tcs.SetResult(CreateLegacyAndLoginExamples());
        cut.WaitForAssertion(() =>
            Assert.Contains("All (2)", cut.Find("#gallery-version-filter").TextContent, StringComparison.Ordinal));

        Assert.NotEmpty(cut.FindAll(".gallery-payload-error"));
        Assert.Empty(cut.FindAll(".gallery-surface-frame"));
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

    private static IReadOnlyList<GalleryExampleItem> CreateLegacyAndLoginExamples() =>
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
    ];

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
