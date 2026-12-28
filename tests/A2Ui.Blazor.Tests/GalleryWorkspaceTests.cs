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
