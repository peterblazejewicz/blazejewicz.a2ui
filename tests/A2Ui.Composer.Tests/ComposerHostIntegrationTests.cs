using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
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
                    StackPanel fieldWrapper = Assert.IsType<StackPanel>(column.Children[0]);
                    TextBox textBox = Assert.IsType<TextBox>(fieldWrapper.Children[1]);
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

    private static string BuildMultiSurfaceHighlightJson(string renderId) => $$"""
        {
          "type": "RENDER_A2UI",
          "renderId": "{{renderId}}",
          "payload": [
            {"version":"1.0","createSurface":{"surfaceId":"s1","catalogId":"{{BasicV10CatalogId}}"} },
            {"version":"1.0","updateComponents":{"surfaceId":"s1","components":[
              {"id":"root","component":"Column","children":["title","other"]},
              {"id":"title","component":"Text","text":"Surface 1 Title"},
              {"id":"other","component":"Text","text":"Surface 1 Other"}
            ]} },
            {"version":"1.0","createSurface":{"surfaceId":"s2","catalogId":"{{BasicV10CatalogId}}"} },
            {"version":"1.0","updateComponents":{"surfaceId":"s2","components":[
              {"id":"root","component":"Column","children":["title","other"]},
              {"id":"title","component":"Text","text":"Surface 2 Title"},
              {"id":"other","component":"Text","text":"Surface 2 Other"}
            ]} }
          ]
        }
        """;

    [Fact]
    public async Task BlazorComposerHost_HighlightLifecycle_EscapesLabels_DisambiguatesSurfaces_AndClearsOnMutationsAsync()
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
                BunitJSModuleInterop composerModule = ctx.JSInterop.SetupModule("./_content/Blazejewicz.A2Ui.Composer.Blazor/js/a2ui-composer-blazor.js");
                composerModule.SetupVoid("setHighlight", _ => true);

                IRenderedComponent<Blazor.A2UiComposerHost> cut = ctx.Render<Blazor.A2UiComposerHost>();

                JsonElement ready = transport.FindLastByType(ComposerMessageTypes.RendererReady)!.Value;
                Assert.True(ready.GetProperty("supportsHighlight").GetBoolean());

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(BuildMultiSurfaceHighlightJson("h-1")).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".a2ui-surface").Count));

                // Target valid component without label.
                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"title"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() =>
                {
                    AngleSharp.Dom.IElement root = cut.Find(".a2ui-composer-host");
                    Assert.Equal("s2", root.GetAttribute("data-a2ui-highlight-surface"));
                    Assert.Equal("title", root.GetAttribute("data-a2ui-highlight-component"));
                    Assert.Null(root.GetAttribute("data-a2ui-highlight-label"));
                });

                // Move highlight with HTML-metacharacter + long label; must stay plain attribute text with zero injected <b> element.
                string longHtmlLabel = "<b>Label</b> " + new string('x', 300);
                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    JsonSerializer.Serialize(new
                    {
                        type = ComposerMessageTypes.HighlightComponent,
                        payload = new { surfaceId = "s2", componentId = "other", label = longHtmlLabel },
                    })
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() =>
                {
                    AngleSharp.Dom.IElement root = cut.Find(".a2ui-composer-host");
                    Assert.Equal("s2", root.GetAttribute("data-a2ui-highlight-surface"));
                    Assert.Equal("other", root.GetAttribute("data-a2ui-highlight-component"));
                    Assert.Equal(longHtmlLabel, root.GetAttribute("data-a2ui-highlight-label"));
                    Assert.Empty(cut.FindAll("b"));
                });

                // Explicit clear payloads: null, empty object, missing surfaceId, missing componentId.
                foreach (string clearJson in new[]
                {
                    """{"type":"HIGHLIGHT_COMPONENT","payload":null}""",
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{}}""",
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2"}}""",
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"componentId":"other"}}""",
                })
                {
                    await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"other","label":"Active"}}"""
                    ).AsTask()).ConfigureAwait(true);
                    cut.WaitForAssertion(() => Assert.Equal("other", cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-component")));

                    await cut.InvokeAsync(() => transport.SimulateInboundAsync(clearJson).AsTask()).ConfigureAwait(true);
                    cut.WaitForAssertion(() =>
                    {
                        AngleSharp.Dom.IElement root = cut.Find(".a2ui-composer-host");
                        Assert.Null(root.GetAttribute("data-a2ui-highlight-surface"));
                        Assert.Null(root.GetAttribute("data-a2ui-highlight-component"));
                        Assert.Null(root.GetAttribute("data-a2ui-highlight-label"));
                    });
                }

                // Unknown surfaceId or componentId clears stale highlight silently.
                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal("s1", cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-surface")));

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"missing","componentId":"title"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Null(cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-surface")));

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal("title", cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-component")));

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"missing"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Null(cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-component")));

                // Invalid bracketed unknown componentId clears stale highlight instead of matching base ID.
                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal("title", cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-component")));

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title[missing]"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Null(cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-component")));

                // Deleting highlighted surface clears highlight.
                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"title"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal("s2", cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-surface")));

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"RENDER_A2UI","isStreaming":true,"payload":[{"version":"1.0","deleteSurface":{"surfaceId":"s2"}}]}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Null(cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-surface")));

                // Non-streaming RENDER_A2UI replacing the highlighted surface (same ID) clears highlight.
                await cut.InvokeAsync(() => transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                ).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Equal("s1", cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-surface")));

                await cut.InvokeAsync(() => transport.SimulateInboundAsync(BuildMultiSurfaceHighlightJson("h-2")).AsTask()).ConfigureAwait(true);
                cut.WaitForAssertion(() => Assert.Null(cut.Find(".a2ui-composer-host").GetAttribute("data-a2ui-highlight-surface")));

                // Verify setHighlight JS interop arguments for both set and clear calls.
                JSRuntimeInvocation[] highlightCalls = [.. composerModule.Invocations.Where(i => i.Identifier == "setHighlight")];
                Assert.Contains(
                    highlightCalls,
                    c => Equals(c.Arguments[1], "s2")
                        && Equals(c.Arguments[2], "other")
                        && Equals(c.Arguments[3], longHtmlLabel)
                );
                Assert.Contains(
                    highlightCalls,
                    c => c.Arguments[1] is null && c.Arguments[2] is null && c.Arguments[3] is null
                );

                // DisposeAsync unsubscribes HighlightRequested so later messages do not invoke setHighlight.
                int callsBeforeDispose = highlightCalls.Length;
                await cut.Instance.DisposeAsync().ConfigureAwait(true);
                await transport.SimulateInboundAsync(
                    """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                ).ConfigureAwait(true);
                Assert.Equal(callsBeforeDispose, composerModule.Invocations.Count(i => i.Identifier == "setHighlight"));
            }
        }
    }

    [AvaloniaFact]
    public async Task AvaloniaComposerHost_HighlightLifecycle_UsesAdornerLayer_PreservesContent_AndClearsCleanlyAsync()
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

                    JsonElement ready = transport.FindLastByType(ComposerMessageTypes.RendererReady)!.Value;
                    Assert.True(ready.GetProperty("supportsHighlight").GetBoolean());

                    await transport.SimulateInboundAsync(BuildMultiSurfaceHighlightJson("ah-1")).ConfigureAwait(true);
                    window.UpdateLayout();

                    StackPanel surfacePanel = Assert.IsType<StackPanel>(host.Content);
                    var surface1 = Assert.IsType<A2Ui.Avalonia.Controls.A2UiSurface>(surfacePanel.Children[0]);
                    var surface2 = Assert.IsType<A2Ui.Avalonia.Controls.A2UiSurface>(surfacePanel.Children[1]);

                    Control FindByAutomationId(Control root, string id) =>
                        root.GetVisualDescendants()
                            .OfType<Control>()
                            .First(c => string.Equals(AutomationProperties.GetAutomationId(c), id, StringComparison.Ordinal));

                    Control s1Title = FindByAutomationId(surface1, "title");
                    Control s2Title = FindByAutomationId(surface2, "title");
                    Control s2Other = FindByAutomationId(surface2, "other");

                    // Target valid component without label.
                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"title"}}"""
                    ).ConfigureAwait(true);
                    Assert.NotNull(host.ActiveHighlight);
                    Assert.Equal("s2", host.ActiveHighlight.SurfaceId);
                    Assert.Equal("title", host.ActiveHighlight.ComponentId);
                    Assert.Null(host.ActiveHighlight.Label);
                    Assert.Null(AdornerLayer.GetAdorner(s1Title));
                    Control? adorner = AdornerLayer.GetAdorner(s2Title);
                    Assert.NotNull(adorner);
                    Assert.False(adorner.IsHitTestVisible);
                    Assert.False(AdornerLayer.GetIsClipEnabled(adorner));
                    Border highlightBorder = adorner.GetVisualDescendants().OfType<Border>().First();
                    Assert.Equal(new Thickness(2), highlightBorder.BorderThickness);
                    Assert.False(highlightBorder.IsHitTestVisible);
                    Assert.IsType<StackPanel>(host.Content);

                    // Move highlight with HTML-metacharacter + long label (rendered as plain-text ellipsis TextBlock).
                    string longHtmlLabel = "<b>Label</b> " + new string('x', 300);
                    await transport.SimulateInboundAsync(
                        JsonSerializer.Serialize(new
                        {
                            type = ComposerMessageTypes.HighlightComponent,
                            payload = new { surfaceId = "s2", componentId = "other", label = longHtmlLabel },
                        })
                    ).ConfigureAwait(true);
                    Assert.Null(AdornerLayer.GetAdorner(s2Title));
                    Control? movedAdorner = AdornerLayer.GetAdorner(s2Other);
                    Assert.NotNull(movedAdorner);
                    Assert.False(movedAdorner.IsHitTestVisible);
                    TextBlock badge = movedAdorner.GetVisualDescendants().OfType<TextBlock>().Single();
                    Assert.Equal(longHtmlLabel, badge.Text);
                    Assert.Equal(TextTrimming.CharacterEllipsis, badge.TextTrimming);
                    Assert.Equal(240, badge.MaxWidth);
                    Assert.False(badge.IsHitTestVisible);

                    // SET_THEME to Dark re-resolves focus brush from A2UiSurface (Fluent 2 Dark #62ABF5).
                    await transport.SimulateInboundAsync("""{"type":"SET_THEME","payload":{"theme":"dark"}}""").ConfigureAwait(true);
                    Control? darkAdorner = AdornerLayer.GetAdorner(s2Other);
                    Assert.NotNull(darkAdorner);
                    Border darkBorder = darkAdorner.GetVisualDescendants().OfType<Border>().First();
                    var darkBrush = Assert.IsAssignableFrom<ISolidColorBrush>(darkBorder.BorderBrush);
                    Assert.Equal(Color.Parse("#62ABF5"), darkBrush.Color);
                    await transport.SimulateInboundAsync("""{"type":"SET_THEME","payload":{"theme":"light"}}""").ConfigureAwait(true);

                    // Explicit clear payloads.
                    foreach (string clearJson in new[]
                    {
                        """{"type":"HIGHLIGHT_COMPONENT","payload":null}""",
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{}}""",
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2"}}""",
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"componentId":"other"}}""",
                    })
                    {
                        await transport.SimulateInboundAsync(
                            """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"other"}}"""
                        ).ConfigureAwait(true);
                        Assert.NotNull(AdornerLayer.GetAdorner(s2Other));

                        await transport.SimulateInboundAsync(clearJson).ConfigureAwait(true);
                        Assert.Null(host.ActiveHighlight);
                        Assert.Null(AdornerLayer.GetAdorner(s2Other));
                    }

                    // Unknown surfaceId / componentId clear stale highlight silently.
                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                    ).ConfigureAwait(true);
                    Assert.NotNull(AdornerLayer.GetAdorner(s1Title));

                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"missing","componentId":"title"}}"""
                    ).ConfigureAwait(true);
                    Assert.Null(host.ActiveHighlight);
                    Assert.Null(AdornerLayer.GetAdorner(s1Title));

                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                    ).ConfigureAwait(true);
                    Assert.NotNull(AdornerLayer.GetAdorner(s1Title));

                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"missing"}}"""
                    ).ConfigureAwait(true);
                    Assert.Null(host.ActiveHighlight);
                    Assert.Null(AdornerLayer.GetAdorner(s1Title));

                    // Delete highlighted surface clears highlight.
                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s2","componentId":"title"}}"""
                    ).ConfigureAwait(true);
                    Assert.NotNull(host.ActiveHighlight);
                    await transport.SimulateInboundAsync(
                        """{"type":"RENDER_A2UI","isStreaming":true,"payload":[{"version":"1.0","deleteSurface":{"surfaceId":"s2"}}]}"""
                    ).ConfigureAwait(true);
                    Assert.Null(host.ActiveHighlight);

                    // Non-streaming RENDER_A2UI replacing highlighted surface (same ID) clears highlight.
                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                    ).ConfigureAwait(true);
                    Assert.NotNull(host.ActiveHighlight);
                    await transport.SimulateInboundAsync(BuildMultiSurfaceHighlightJson("ah-2")).ConfigureAwait(true);
                    Assert.Null(host.ActiveHighlight);

                    // Dispose clears active highlight adorner.
                    window.UpdateLayout();
                    var newSurface1 = Assert.IsType<A2Ui.Avalonia.Controls.A2UiSurface>(surfacePanel.Children[0]);
                    Control newS1Title = FindByAutomationId(newSurface1, "title");
                    await transport.SimulateInboundAsync(
                        """{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"title"}}"""
                    ).ConfigureAwait(true);
                    Assert.NotNull(AdornerLayer.GetAdorner(newS1Title));
                    host.Dispose();
                    Assert.Null(host.ActiveHighlight);
                    Assert.Null(AdornerLayer.GetAdorner(newS1Title));
                }
                finally
                {
                    window.Close();
                }
            }
        }
    }

    [AvaloniaFact]
    public async Task AvaloniaComposerHost_MeasureAndReportResize_HugsContentShrinksAndDoesNotRatchetAsync()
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
                var window = new Window { Width = 760, Height = 700, Content = host };
                window.Show();
                try
                {
                    window.UpdateLayout();
                    await host.StartAsync(Xunit.TestContext.Current.CancellationToken).ConfigureAwait(true);

                    string compactJson = $$"""
                        {
                          "type": "RENDER_A2UI",
                          "renderId": "r-compact-1",
                          "payload": [
                            {"version":"1.0","createSurface":{"surfaceId":"resize1","catalogId":"{{BasicV10CatalogId}}"} },
                            {"version":"1.0","updateComponents":{"surfaceId":"resize1","components":[
                              {"id":"root","component":"Button","child":"btnLbl","action":{"event":{"name":"ping"} } },
                              {"id":"btnLbl","component":"Text","text":"Click"}
                            ]} }
                          ]
                        }
                        """;

                    var tallComponents = new List<object>
                    {
                        new { id = "root", component = "Column", children = Enumerable.Range(0, 25).Select(i => $"line{i}").ToArray() },
                    };
                    for (int i = 0; i < 25; i++)
                    {
                        tallComponents.Add(new { id = $"line{i}", component = "Text", text = $"Line {i}" });
                    }

                    string tallJson = JsonSerializer.Serialize(new
                    {
                        type = ComposerMessageTypes.RenderA2Ui,
                        renderId = "r-tall",
                        payload = new object[]
                        {
                            new { version = "1.0", createSurface = new { surfaceId = "resize1", catalogId = BasicV10CatalogId } },
                            new { version = "1.0", updateComponents = new { surfaceId = "resize1", components = tallComponents } },
                        },
                    });

                    // Compact surface inside a 700px window must hug content instead of inflating to the viewport height.
                    await transport.SimulateInboundAsync(compactJson).ConfigureAwait(true);
                    (bool ContentReady, int? Height, int? Width) compactReport1 = transport.ResizeReports[^1];
                    Assert.True(compactReport1.ContentReady);
                    Assert.NotNull(compactReport1.Height);
                    Assert.InRange(compactReport1.Height.Value, 1, 219);
                    Assert.Equal(VerticalAlignment.Top, Assert.IsType<StackPanel>(host.Content).VerticalAlignment);

                    // Replacing with a tall surface reports height above the 700px window height; arrange afterward so the next step shrinks from a tall Bounds.Height.
                    await transport.SimulateInboundAsync(tallJson).ConfigureAwait(true);
                    (bool ContentReady, int? Height, int? Width) tallReport = transport.ResizeReports[^1];
                    window.UpdateLayout();
                    Assert.True(tallReport.ContentReady);
                    Assert.NotNull(tallReport.Height);
                    Assert.True(tallReport.Height.Value > compactReport1.Height.Value);
                    Assert.True(tallReport.Height.Value > 700);

                    // Replacing tall with compact must shrink back without retaining stale Bounds.Height.
                    string compactJson2 = compactJson.Replace("r-compact-1", "r-compact-2", StringComparison.Ordinal);
                    await transport.SimulateInboundAsync(compactJson2).ConfigureAwait(true);
                    (bool ContentReady, int? Height, int? Width) compactReport2 = transport.ResizeReports[^1];
                    Assert.True(compactReport2.ContentReady);
                    Assert.NotNull(compactReport2.Height);
                    Assert.True(compactReport2.Height.Value < tallReport.Height.Value);
                    Assert.Equal(compactReport1.Height.Value, compactReport2.Height.Value);

                    // Deleting all surfaces reports minimum positive height so JS does not fall back to DOM viewport height.
                    await transport.SimulateInboundAsync(
                        """{"type":"RENDER_A2UI","isStreaming":true,"payload":[{"version":"1.0","deleteSurface":{"surfaceId":"resize1"}}]}"""
                    ).ConfigureAwait(true);
                    (bool ContentReady, int? Height, int? Width) emptyReport = transport.ResizeReports[^1];
                    Assert.True(emptyReport.ContentReady);
                    Assert.Equal(1, emptyReport.Height);
                }
                finally
                {
                    window.Close();
                }
            }
        }
    }

    [AvaloniaFact]
    public async Task AvaloniaComposerHost_AsyncContentGrowth_EmitsFollowUpResizeReportAsync()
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
                var window = new Window { Width = 760, Height = 260, Content = host };
                window.Show();
                try
                {
                    window.UpdateLayout();
                    await host.StartAsync(Xunit.TestContext.Current.CancellationToken).ConfigureAwait(true);
                    await transport.SimulateInboundAsync(
                        $$"""
                        {
                          "type": "RENDER_A2UI",
                          "renderId": "r-grow",
                          "payload": [
                            {"version":"1.0","createSurface":{"surfaceId":"grow1","catalogId":"{{BasicV10CatalogId}}"} },
                            {"version":"1.0","updateComponents":{"surfaceId":"grow1","components":[
                              {"id":"root","component":"Column","children":["hdr"]},
                              {"id":"hdr","component":"Text","text":"Initial"}
                            ]} }
                          ]
                        }
                        """
                    ).ConfigureAwait(true);
                    window.UpdateLayout();
                    global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    int initialHeight = transport.ResizeReports[^1].Height!.Value;
                    int reportsBefore = transport.ResizeReports.Count;

                    // Simulate async content (such as a decoded image) growing surface height past the short window viewport.
                    var surfacePanel = Assert.IsType<StackPanel>(host.Content);
                    surfacePanel.Children.Add(new Border { Height = 360 });
                    window.UpdateLayout();
                    global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

                    Assert.True(transport.ResizeReports.Count > reportsBefore, "Expected follow-up SURFACE_RESIZE after content growth.");
                    Assert.True(transport.ResizeReports[^1].Height!.Value >= initialHeight + 300);
                }
                finally
                {
                    window.Close();
                }
            }
        }
    }
}
