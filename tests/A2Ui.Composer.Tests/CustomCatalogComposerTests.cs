using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia;
using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.CustomCatalog.Sample;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Avalonia;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Blazor;
using Blazejewicz.A2Ui.CustomCatalog.Sample.Composer;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Composer.Tests;

/// <summary>
/// Regression and integration tests verifying custom <c>@catalogId</c> schemas, demos, usages,
/// strict-CSP Blazor rendering, and Avalonia <c>A2UiComposerHost</c> attachment ordering.
/// </summary>
public sealed class CustomCatalogComposerTests
{
    [Fact]
    public void MergeSampleCustomCatalog_PreservesBasicUsagesAndExposesCustomSchema()
    {
        var options = new A2UiComposerOptions()
            .PopulateBasicCatalogDefaults()
            .MergeSampleCustomCatalog();

        Assert.Equal(20, options.ComponentUsages.Count);
        Assert.True(options.ComponentUsages.ContainsKey(SampleCustomCatalog.MetricCardType));
        Assert.True(options.ComponentUsages.ContainsKey(SampleCustomCatalog.RatingBarType));
        Assert.Contains(options.Demos, d => d.Id == "sample-custom-metrics");
        Assert.Contains(
            options.Catalogs,
            c => c.TryGetProperty("$id", out JsonElement idEl) && idEl.GetString() == SampleCustomCatalog.CatalogId
        );
    }

    [Fact]
    public async Task BlazorComposerHost_RendersSampleCustomCatalog_WithStrictCspAndGetCatalogAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var ctx = new BunitContext();
            await using (ctx.ConfigureAwait(true))
            {
                ctx.Services.AddA2UiComposerBlazor(options =>
                {
                    options.AllowedOrigins.Add("https://a2ui-project.github.io");
                    options.PopulateBasicCatalogDefaults().MergeSampleCustomCatalog();
                });
                ctx.Services.Configure<A2UiBlazorOptions>(static o => o.AddSampleCustomCatalog());
                ctx.Services.AddSingleton<IComposerBridgeTransport>(transport);
                ctx.Renderer.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("WebAssembly", isInteractive: true));
                ctx.JSInterop.SetupModule("./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js");

                IRenderedComponent<Blazor.A2UiComposerHost> cut = ctx.Render<Blazor.A2UiComposerHost>();

                await cut.InvokeAsync(() => transport.SimulateInboundAsync("""{"type":"GET_CATALOG"}""").AsTask()).ConfigureAwait(true);
                JsonElement? catalogMsg = transport.FindLastByType(ComposerMessageTypes.A2UiCatalog);
                Assert.NotNull(catalogMsg);
                Assert.Contains(SampleCustomCatalog.CatalogId, catalogMsg.Value.GetRawText(), StringComparison.Ordinal);

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(BuildSampleRenderPayload("b-custom-1")).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() =>
                {
                    Assert.Contains("Latency", cut.Markup, StringComparison.Ordinal);
                    Assert.Contains("42", cut.Markup, StringComparison.Ordinal);
                    Assert.Equal(5, cut.FindAll("button.sample-rating-star").Count);
                });

                Assert.DoesNotContain("style=", cut.Markup, StringComparison.OrdinalIgnoreCase);

                string sampleBlazorDir = FindSampleBlazorDirectory();
                foreach (string file in Directory.EnumerateFiles(sampleBlazorDir, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(static f => f.EndsWith(".razor", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
                {
                    string source = File.ReadAllText(file);
                    Assert.DoesNotContain("MarkupString", source, StringComparison.Ordinal);
                    Assert.DoesNotContain("style=", source, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    private static string FindSampleBlazorDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "samples", "A2Ui.CustomCatalog.Sample.Blazor", "Blazor");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate samples/A2Ui.CustomCatalog.Sample.Blazor/Blazor directory.");
    }

    [AvaloniaFact]
    public async Task AvaloniaComposerHost_RendersSampleCustomCatalogSurface_WithoutThrowingCatalogExceptionAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var services = new ServiceCollection();
            services.AddA2UiComposerAvalonia(options =>
            {
                options.AllowedOrigins.Add("https://a2ui-project.github.io");
                options.PopulateBasicCatalogDefaults().MergeSampleCustomCatalog();
            });
            services.Configure<A2UiAvaloniaOptions>(static options => options.AddSampleCustomCatalog());
            services.AddSingleton<IComposerBridgeTransport>(transport);
            ServiceProvider sp = services.BuildServiceProvider();
            await using (sp.ConfigureAwait(true))
            {
                ComposerBridgeSession session = sp.GetRequiredService<ComposerBridgeSession>();
                using var host = new Avalonia.A2UiComposerHost(session, sp);
                var window = new Window { Content = host };
                window.Show();
                try
                {
                    await host.StartAsync(Xunit.TestContext.Current.CancellationToken).ConfigureAwait(true);

                    await transport.SimulateInboundAsync(BuildSampleRenderPayload("a-custom-1")).ConfigureAwait(true);
                    window.UpdateLayout();

                    StackPanel surfacePanel = Assert.IsType<StackPanel>(host.Content);
                    var surfaceHost = Assert.IsType<A2Ui.Avalonia.Controls.A2UiSurface>(surfacePanel.Children[0]);
                    StackPanel column = Assert.IsType<StackPanel>(surfaceHost.Content);
                    Assert.Equal(2, column.Children.Count);
                    Assert.IsType<Border>(column.Children[0]);
                    Assert.IsType<StackPanel>(column.Children[1]);
                }
                finally
                {
                    window.Close();
                }
            }
        }
    }

    private static string BuildSampleRenderPayload(string renderId) =>
        $$$$$$"""
        {
          "type": "RENDER_A2UI",
          "renderId": "{{{{{{renderId}}}}}}",
          "payload": [
            {"version":"1.0","createSurface":{"surfaceId":"sample-metrics","catalogId":"{{{{{{A2UiProtocol.BasicCatalogIdV10}}}}}}"}},
            {"version":"1.0","updateDataModel":{"surfaceId":"sample-metrics","path":"/","value":{"latency":"42","rating":3}}},
            {"version":"1.0","updateComponents":{"surfaceId":"sample-metrics","components":[
              {"id":"root","component":"Column","children":["card","rating"]},
              {"id":"card","component":"MetricCard","@catalogId":"{{{{{{SampleCustomCatalog.CatalogId}}}}}}","title":"Latency","value":{"@path":"/latency"},"unit":"ms","trend":"down"},
              {"id":"rating","component":"RatingBar","@catalogId":"{{{{{{SampleCustomCatalog.CatalogId}}}}}}","label":"Satisfaction","value":{"@path":"/rating"},"max":5,"action":{"event":{"name":"rate_demo","context":{"rating":{"@path":"/rating"}}}}}
            ]}}
          ]
        }
        """;
}
