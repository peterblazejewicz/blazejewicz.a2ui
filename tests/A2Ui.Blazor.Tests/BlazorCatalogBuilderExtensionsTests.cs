using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Blazor.Components;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.CustomCatalog.Sample;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

/// <summary>
/// Unit tests for <see cref="A2UiBlazorCatalogBuilderExtensions"/> and additive repeated
/// <see cref="A2UiBlazorOptions.RegisterCatalog"/> calls.
/// </summary>
public sealed class BlazorCatalogBuilderExtensionsTests
{
    private const string CustomCatalogId = SampleCustomCatalog.CatalogId;

    [Fact]
    public async Task RegisterCatalog_WithBuilderExtensions_MergesAdditivelyAndRendersAsync()
    {
        BunitContext ctx = new();
        await using (ctx.ConfigureAwait(false))
        {
            ctx.Services.AddA2UiBlazor(options =>
            {
                options
                    .RegisterCatalog(CustomCatalogId, static sub => sub.Register<MetricCard>(SampleCustomCatalog.MetricCardType))
                    .RegisterCatalog(CustomCatalogId, static sub => sub
                        .Register<RatingBar>(SampleCustomCatalog.RatingBarType)
                        .Register("InlineBadge", static _ => builder => builder.AddContent(0, "BADGE")));
            });

            SurfaceManager manager = ctx.Services.GetRequiredService<SurfaceManager>();
            manager.Process($$$$$$"""
                {
                  "version": "1.0",
                  "createSurface": {
                    "surfaceId": "s1",
                    "catalogId": "{{{{{{A2UiProtocol.BasicCatalogIdV10}}}}}}",
                    "components": [
                      { "id": "root", "component": "Column", "children": ["m", "r", "b"] },
                      { "id": "m", "component": "MetricCard", "@catalogId": "{{{{{{CustomCatalogId}}}}}}", "title": "CPU", "value": "12" },
                      { "id": "r", "component": "RatingBar", "@catalogId": "{{{{{{CustomCatalogId}}}}}}", "label": "Rate", "value": 4 },
                      { "id": "b", "component": "InlineBadge", "@catalogId": "{{{{{{CustomCatalogId}}}}}}" }
                    ]
                  }
                }
                """);

            ctx.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            ctx.JSInterop.SetupModule("./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js");
            IRenderedComponent<A2UiSurface> cut = ctx.Render<A2UiSurface>(p => p.Add(s => s.SurfaceId, "s1"));

            Assert.Contains("CPU", cut.Markup, StringComparison.Ordinal);
            Assert.Contains("12", cut.Markup, StringComparison.Ordinal);
            Assert.Equal(5, cut.FindAll("button.sample-rating-star").Count);
            Assert.Contains("BADGE", cut.Markup, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task BuilderExtensions_RegisterOrReplace_ReplacesExistingComponentAsync()
    {
        BunitContext ctx = new();
        await using (ctx.ConfigureAwait(false))
        {
            ctx.Services.AddA2UiBlazor(options =>
                options.RegisterCatalog(CustomCatalogId, static sub => sub
                    .Register<MetricCard>("Widget")
                    .RegisterOrReplace<RatingBar>("Widget"))
            );

            SurfaceManager manager = ctx.Services.GetRequiredService<SurfaceManager>();
            manager.Process($$$"""
                {
                  "version": "1.0",
                  "createSurface": {
                    "surfaceId": "s1",
                    "catalogId": "{{{A2UiProtocol.BasicCatalogIdV10}}}",
                    "components": [
                      { "id": "root", "component": "Widget", "@catalogId": "{{{CustomCatalogId}}}", "label": "Replaced", "value": 3 }
                    ]
                  }
                }
                """);

            ctx.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            ctx.JSInterop.SetupModule("./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js");
            IRenderedComponent<A2UiSurface> cut = ctx.Render<A2UiSurface>(p => p.Add(s => s.SurfaceId, "s1"));
            Assert.Contains("Replaced", cut.Markup, StringComparison.Ordinal);
            Assert.Equal(5, cut.FindAll("button.sample-rating-star").Count);
        }
    }

    [Fact]
    public void RegisterCatalog_VersionMismatch_ThrowsInvalidOperationException()
    {
        var options = new A2UiBlazorOptions()
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register<MetricCard>(SampleCustomCatalog.MetricCardType), A2UiProtocol.Version10)
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register<RatingBar>(SampleCustomCatalog.RatingBarType), A2UiProtocol.Version09);

        var builder = new CatalogRegistryBuilder<A2UiBlazorCatalogEntry>();
        Assert.Throws<InvalidOperationException>(() => options.ApplyTo(builder));
    }

    [Fact]
    public void RegisterCatalog_DuplicateComponentType_ThrowsArgumentException()
    {
        var options = new A2UiBlazorOptions()
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register<MetricCard>("Dup"))
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register<RatingBar>("Dup"));

        var builder = new CatalogRegistryBuilder<A2UiBlazorCatalogEntry>();
        Assert.Throws<ArgumentException>(() => options.ApplyTo(builder));
    }
}
