using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Blazejewicz.A2Ui.Core;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Blazejewicz.A2Ui.Composer.Tests;

public sealed class ComposerHostIntegrationTests
{
    private const string BasicV10CatalogId = A2UiProtocol.BasicCatalogIdV10;

    private static string BuildInteractiveFormRenderJson(string renderId) => $$"""
        {
          "type": "RENDER_A2UI",
          "renderId": "{{renderId}}",
          "payload": [
            {"version":"1.0","createSurface":{"surfaceId":"form1","catalogId":"{{BasicV10CatalogId}}"} },
            {"version":"1.0","updateDataModel":{"surfaceId":"form1","path":"/","value":{"name":"Ada"} } },
            {"version":"1.0","updateComponents":{"surfaceId":"form1","components":[
              {"id":"root","component":"Column","children":["tf1","btn1"]},
              {"id":"tf1","component":"TextField","label":"Name","value":{"@path":"/name"} },
              {"id":"btn1","component":"Button","child":"btn1Label","action":{"event":{"name":"save","context":{"name":{"@path":"/name"} } } } },
              {"id":"btn1Label","component":"Text","text":"Save"}
            ]} }
          ]
        }
        """;

    [Fact]
    public async Task BlazorComposerHost_RendersForm_UpdatesOnHostEdit_AndSendsSingleActionAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var ctx = new BunitContext();
            await using (ctx.ConfigureAwait(true))
            {
                ctx.Services.AddA2UiComposerBlazor(options => options.AllowedOrigins.Add("https://a2ui-project.github.io"));
                ctx.Services.AddSingleton<IComposerBridgeTransport>(transport);
                ctx.Renderer.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("WebAssembly", isInteractive: true));
                ctx.JSInterop.SetupModule("./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js");

                IRenderedComponent<Blazor.A2UiComposerHost> cut = ctx.Render<Blazor.A2UiComposerHost>();

                Assert.NotNull(transport.FindLastByType(ComposerMessageTypes.RendererReady));

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(BuildInteractiveFormRenderJson("b-1")).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal("Ada", cut.Find("input").GetAttribute("value")));
                Assert.Contains(transport.ResizeReports, r => r.ContentReady);

                // Host edit updates rendered input field.
                await cut.InvokeAsync(() => transport.SimulateInboundAsync("""
                    {"type":"DATA_MODEL_CHANGE","payload":{"updateDataModel":{"surfaceId":"form1","path":"/name","value":"Grace"}}}
                    """).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal("Grace", cut.Find("input").GetAttribute("value")));

                // User clicks button -> exactly one SEND_TO_SERVER payload carrying "Grace".
                int actionsBefore = transport.PostedMessages.Count(m => m.RootElement.GetProperty("type").GetString() == ComposerMessageTypes.SendToServer);
                cut.Find("button").Click();
                cut.WaitForAssertion(() =>
                {
                    int actionsAfter = transport.PostedMessages.Count(m => m.RootElement.GetProperty("type").GetString() == ComposerMessageTypes.SendToServer);
                    Assert.Equal(actionsBefore + 1, actionsAfter);
                });

                JsonElement sent = transport.FindLastByType(ComposerMessageTypes.SendToServer)!.Value.GetProperty("payload");
                Assert.Equal("save", sent.GetProperty("action").GetProperty("name").GetString());
                Assert.Equal("Grace", sent.GetProperty("action").GetProperty("context").GetProperty("name").GetString());
            }
        }
    }

    [AvaloniaFact]
    public async Task AvaloniaComposerHost_RendersForm_SwitchesTheme_UpdatesOnHostEdit_AndSendsSingleActionAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var services = new ServiceCollection();
            services.AddA2UiComposerAvalonia(options => options.AllowedOrigins.Add("https://a2ui-project.github.io"));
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
                    Assert.NotNull(transport.FindLastByType(ComposerMessageTypes.RendererReady));

                    await transport.SimulateInboundAsync(BuildInteractiveFormRenderJson("a-1")).ConfigureAwait(true);
                    window.UpdateLayout();

                    StackPanel surfacePanel = Assert.IsType<StackPanel>(host.Content);
                    var surfaceHost = Assert.IsType<A2Ui.Avalonia.Controls.A2UiSurface>(surfacePanel.Children[0]);
                    StackPanel column = Assert.IsType<StackPanel>(surfaceHost.Content);
                    TextBox textBox = Assert.IsType<TextBox>(column.Children[0]);
                    Button button = Assert.IsType<Button>(column.Children[1]);

                    Assert.Equal("Ada", textBox.Text);
                    Assert.Contains(transport.ResizeReports, r => r.ContentReady && r.Height > 0);

                    // SET_THEME switches Avalonia RequestedThemeVariant.
                    await transport.SimulateInboundAsync("""{"type":"SET_THEME","payload":{"theme":"dark"}}""").ConfigureAwait(true);
                    Assert.Equal(ThemeVariant.Dark, Application.Current?.RequestedThemeVariant);

                    // Host DATA_MODEL_CHANGE updates the TextBox.
                    await transport.SimulateInboundAsync("""
                        {"type":"DATA_MODEL_CHANGE","payload":{"updateDataModel":{"surfaceId":"form1","path":"/name","value":"Grace"}}}
                        """).ConfigureAwait(true);
                    Assert.Equal("Grace", textBox.Text);

                    // User clicks button -> exactly one SEND_TO_SERVER payload carrying "Grace".
                    int actionsBefore = transport.PostedMessages.Count(m => m.RootElement.GetProperty("type").GetString() == ComposerMessageTypes.SendToServer);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    int actionsAfter = transport.PostedMessages.Count(m => m.RootElement.GetProperty("type").GetString() == ComposerMessageTypes.SendToServer);
                    Assert.Equal(actionsBefore + 1, actionsAfter);

                    JsonElement sent = transport.FindLastByType(ComposerMessageTypes.SendToServer)!.Value.GetProperty("payload");
                    Assert.Equal("save", sent.GetProperty("action").GetProperty("name").GetString());
                    Assert.Equal("Grace", sent.GetProperty("action").GetProperty("context").GetProperty("name").GetString());
                }
                finally
                {
                    window.Close();
                }
            }
        }
    }
}
