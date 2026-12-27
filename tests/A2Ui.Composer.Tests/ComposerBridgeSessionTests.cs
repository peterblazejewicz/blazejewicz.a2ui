using System.Text.Json;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Blazejewicz.A2Ui.Composer.Tests;

public sealed class ComposerBridgeSessionTests
{
    private const string BasicV10CatalogId = A2UiProtocol.BasicCatalogIdV10;
    private const string BasicV09CatalogId = "https://a2ui.org/specification/v0_9/basic_catalog.json";

    [Theory]
    [InlineData("https://a2ui-project.github.io", true, "https://a2ui-project.github.io")]
    [InlineData("https://A2UI-PROJECT.GITHUB.IO:443/", true, "https://a2ui-project.github.io")]
    [InlineData("http://localhost:4200", true, "http://localhost:4200")]
    [InlineData("null", false, null)]
    [InlineData("*", false, null)]
    [InlineData("https://*.example.com", false, null)]
    [InlineData("https://user:pass@example.com", false, null)]
    [InlineData("https://example.com/subpath", false, null)]
    [InlineData("javascript:alert(1)", false, null)]
    [InlineData("https://example.com\n", false, null)]
    public void TryNormalizeOrigin_ValidatesStrictly(string raw, bool expectedOk, string? expectedNormalized)
    {
        bool ok = A2UiComposerOptions.TryNormalizeOrigin(raw, out string? normalized);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedNormalized, normalized);
    }

    [Fact]
    public void BridgeScript_SatisfiesSecurityAndOffscreenResizeConstraints()
    {
        string jsPath = Path.Combine(FindRepoRoot(), "src", "A2Ui.Composer", "Js", "a2ui-composer-bridge.js");
        string js = File.ReadAllText(jsPath);
        Assert.NotEmpty(js);
        Assert.DoesNotContain("requestAnimationFrame", js, StringComparison.Ordinal);
        Assert.DoesNotContain("ResizeObserver", js, StringComparison.Ordinal);
        Assert.DoesNotContain("postMessage(message, \"*\")", js, StringComparison.Ordinal);
        Assert.DoesNotContain("postMessage(message, '*')", js, StringComparison.Ordinal);
        Assert.DoesNotContain("eval(", js, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartAsync_AttachesListenerBeforePostingRendererReadyAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var options = new A2UiComposerOptions { SupportsHighlight = true };
            options.AllowedOrigins.Add("https://a2ui-project.github.io/");
            options.AllowedOrigins.Add("null");
            options.AllowedOrigins.Add("*");

            ComposerBridgeSession session = CreateSession(transport, options);
            await using (session.ConfigureAwait(true))
            {
                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                Assert.Equal(["initialize", "post:RENDERER_READY"], transport.CallOrder);
                Assert.Equal(["https://a2ui-project.github.io"], transport.AllowedOrigins);

                JsonElement ready = transport.FindLastByType(ComposerMessageTypes.RendererReady)!.Value;
                Assert.True(ready.GetProperty("supportsRenderId").GetBoolean());
                Assert.True(ready.GetProperty("supportsHighlight").GetBoolean());
            }
        }
    }

    [Fact]
    public async Task GetCatalog_EmptySingleAndDualVersion_MatchesComposerSchemaAsync()
    {
        Assert.Equal("{}", ComposerBridgeSession.BuildCatalogPayload([]).GetRawText());

        using var v10Doc = JsonDocument.Parse("""{"catalogId":"urn:v10","protocolVersion":"1.0","components":{}}""");
        using var v09Doc = JsonDocument.Parse("""{"catalogId":"urn:v09","protocolVersion":"0.9","components":{}}""");

        JsonElement single = ComposerBridgeSession.BuildCatalogPayload([v10Doc.RootElement]);
        Assert.Equal("urn:v10", single.GetProperty("catalogId").GetString());
        Assert.False(single.TryGetProperty("catalogs", out _));

        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var options = new A2UiComposerOptions();
            options.Catalogs.Add(v10Doc.RootElement.Clone());
            options.Catalogs.Add(v09Doc.RootElement.Clone());
            ComposerBridgeSession session = CreateSession(transport, options);
            await using (session.ConfigureAwait(true))
            {
                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                await transport.SimulateInboundAsync("""{"type":"GET_CATALOG"}""").ConfigureAwait(true);

                JsonElement reply = transport.FindLastByType(ComposerMessageTypes.A2UiCatalog)!.Value;
                JsonElement payload = reply.GetProperty("payload");
                Assert.Equal("urn:v10", payload.GetProperty("catalogId").GetString());
                Assert.Equal("urn:v10", payload.GetProperty("catalog").GetProperty("catalogId").GetString());
                Assert.Equal(2, payload.GetProperty("catalogs").GetArrayLength());
            }
        }
    }

    [Fact]
    public async Task GetDemos_AndGetComponentUsages_ReturnHostSuppliedPayloadsAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var options = new A2UiComposerOptions();
            using var demoEnv = JsonDocument.Parse("""{"version":"1.0","createSurface":{"surfaceId":"d1"}}""");
            options.Demos.Add(new ComposerDemo("demo-1", "Demo One", "Sample", [demoEnv.RootElement.Clone()]));
            using var usageEnv = JsonDocument.Parse("""{"id":"t1","component":"Text","text":"Hi"}""");
            options.ComponentUsages["Text"] = new ComposerComponentUsage([usageEnv.RootElement.Clone()]);

            ComposerBridgeSession session = CreateSession(transport, options);
            await using (session.ConfigureAwait(true))
            {
                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                await transport.SimulateInboundAsync("""{"type":"GET_DEMOS"}""").ConfigureAwait(true);
                await transport.SimulateInboundAsync("""{"type":"GET_COMPONENT_USAGES"}""").ConfigureAwait(true);

                JsonElement demos = transport.FindLastByType(ComposerMessageTypes.Demos)!.Value.GetProperty("payload");
                Assert.Equal(1, demos.GetArrayLength());
                Assert.Equal("demo-1", demos[0].GetProperty("id").GetString());

                JsonElement usages = transport.FindLastByType(ComposerMessageTypes.ComponentUsages)!.Value.GetProperty("payload");
                Assert.Equal("Text", usages.GetProperty("Text").GetProperty("usage")[0].GetProperty("component").GetString());
            }
        }
    }

    [Fact]
    public async Task RenderA2Ui_EchoesRenderId_EmitsResize_AndHandlesErrorAndStreamingAsync()
    {
        var manager = new SurfaceManager();
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var session = new ComposerBridgeSession(
                manager,
                transport,
                Options.Create(new A2UiComposerOptions())
            );
            await using (session.ConfigureAwait(true))
            {
                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                string render1 = $$"""
                    {
                      "type": "RENDER_A2UI",
                      "renderId": "r-1",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"s1","catalogId":"{{BasicV10CatalogId}}"} },
                        {"version":"1.0","updateComponents":{"surfaceId":"s1","components":[{"id":"root","component":"Text","text":"Hello"}]} }
                      ]
                    }
                    """;
                await transport.SimulateInboundAsync(render1).ConfigureAwait(true);

                JsonElement success1 = transport.FindLastByType(ComposerMessageTypes.RenderSuccess)!.Value;
                Assert.Equal("r-1", success1.GetProperty("renderId").GetString());
                Assert.Single(transport.ResizeReports);
                Assert.True(transport.ResizeReports[0].ContentReady);
                Assert.Single(session.GetActiveSurfaces());

                // Non-streaming batch with createSurface replaces previous surfaces.
                string render2 = $$"""
                    {
                      "type": "RENDER_A2UI",
                      "renderId": "r-2",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"s2","catalogId":"{{BasicV10CatalogId}}"} }
                      ]
                    }
                    """;
                await transport.SimulateInboundAsync(render2).ConfigureAwait(true);
                Assert.Null(manager.GetSurface("s1"));
                Assert.NotNull(manager.GetSurface("s2"));

                // Invalid batch emits RENDER_ERROR with top-level error + payload.error + SURFACE_RESIZE.
                await transport.SimulateInboundAsync("""{"type":"RENDER_A2UI","renderId":"r-err","payload":[{"version":"1.0","unknownOp":{}}]}""").ConfigureAwait(true);
                JsonElement errorReply = transport.FindLastByType(ComposerMessageTypes.RenderError)!.Value;
                Assert.Equal("r-err", errorReply.GetProperty("renderId").GetString());
                Assert.NotNull(errorReply.GetProperty("error").GetString());
                Assert.True(errorReply.GetProperty("payload").GetProperty("error").TryGetProperty("message", out _));
                Assert.Equal(3, transport.ResizeReports.Count);
                Assert.True(transport.ResizeReports[2].ContentReady);
            }
        }
    }

    [Fact]
    public async Task DataModelChange_InboundRoutesThroughSurfaceManagerWithoutEcho_OutboundOmitsPathAsync()
    {
        var manager = new SurfaceManager();
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var session = new ComposerBridgeSession(
                manager,
                transport,
                Options.Create(new A2UiComposerOptions())
            );
            await using (session.ConfigureAwait(true))
            {
                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                await transport.SimulateInboundAsync($$"""
                    {
                      "type": "RENDER_A2UI",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"dm1","catalogId":"{{BasicV10CatalogId}}"} },
                        {"version":"1.0","updateDataModel":{"surfaceId":"dm1","path":"/","value":{"name":"Ada"} } }
                      ]
                    }
                    """).ConfigureAwait(true);

                Surface surface = manager.GetSurface("dm1")!;
                int surfaceChangedCount = 0;
                surface.Changed += (_, _) => surfaceChangedCount++;

                int postedBefore = transport.PostedMessages.Count;
                await transport.SimulateInboundAsync("""
                    {
                      "type": "DATA_MODEL_CHANGE",
                      "payload": {
                        "updateDataModel": {"surfaceId": "dm1", "path": "/name", "value": "Grace"}
                      }
                    }
                    """).ConfigureAwait(true);

                Assert.Equal(1, surfaceChangedCount);
                Assert.Equal("Grace", surface.DataModel.Resolve(Core.Bindings.DynamicValue.FromPath("/name")));
                Assert.Equal(postedBefore, transport.PostedMessages.Count);

                // Outbound edit sends full root surface model without path.
                using var newValDoc = JsonDocument.Parse("\"Linus\"");
                surface.DataModel.Apply("/name", newValDoc.RootElement.Clone());
                await session.NotifyDataModelChangedAsync(
                    new DataModelChangedEventArgs
                    {
                        SurfaceId = "dm1",
                        Path = "/name",
                        Value = newValDoc.RootElement.Clone(),
                        ComponentId = "tf1",
                    },
                    TestContext.Current.CancellationToken
                ).ConfigureAwait(true);

                JsonElement outbound = transport.FindLastByType(ComposerMessageTypes.DataModelChange)!.Value;
                JsonElement udm = outbound.GetProperty("payload").GetProperty("updateDataModel");
                Assert.Equal("dm1", udm.GetProperty("surfaceId").GetString());
                Assert.False(udm.TryGetProperty("path", out _));
                Assert.Equal("Linus", udm.GetProperty("value").GetProperty("name").GetString());
            }
        }
    }

    [Fact]
    public async Task NotifyUserAction_UsesA2UiActionSerializer_ForV10AndV09Async()
    {
        var manager = new SurfaceManager();
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var session = new ComposerBridgeSession(
                manager,
                transport,
                Options.Create(new A2UiComposerOptions())
            );
            await using (session.ConfigureAwait(true))
            {
                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                await transport.SimulateInboundAsync($$"""
                    {
                      "type": "RENDER_A2UI",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"v10s","catalogId":"{{BasicV10CatalogId}}"} },
                        {"version":"v0.9","createSurface":{"surfaceId":"v09s","catalogId":"{{BasicV09CatalogId}}"} }
                      ]
                    }
                    """).ConfigureAwait(true);

                using var ctxDoc = JsonDocument.Parse("\"Ada\"");
                var context = new Dictionary<string, JsonElement> { ["name"] = ctxDoc.RootElement.Clone() };

                await session.NotifyUserActionAsync(
                    new UserActionEventArgs
                    {
                        SurfaceId = "v10s",
                        ComponentId = "btn1",
                        ActionName = "submit",
                        Context = context,
                    },
                    TestContext.Current.CancellationToken
                ).ConfigureAwait(true);
                JsonElement v10Sent = transport.FindLastByType(ComposerMessageTypes.SendToServer)!.Value.GetProperty("payload");
                Assert.Equal("1.0", v10Sent.GetProperty("version").GetString());
                Assert.Equal("submit", v10Sent.GetProperty("action").GetProperty("name").GetString());
                Assert.Equal("Ada", v10Sent.GetProperty("action").GetProperty("context").GetProperty("name").GetString());

                await session.NotifyUserActionAsync(
                    new UserActionEventArgs
                    {
                        SurfaceId = "v09s",
                        ComponentId = "btn2",
                        ActionName = "legacy_submit",
                        Context = context,
                    },
                    TestContext.Current.CancellationToken
                ).ConfigureAwait(true);
                JsonElement v09Sent = transport.FindLastByType(ComposerMessageTypes.SendToServer)!.Value.GetProperty("payload");
                Assert.Equal("v0.9", v09Sent.GetProperty("version").GetString());
                Assert.Equal("legacy_submit", v09Sent.GetProperty("action").GetProperty("name").GetString());
            }
        }
    }

    [Fact]
    public async Task SetTheme_HighlightComponent_AndSizeLimit_WorkAsSpecifiedAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var options = new A2UiComposerOptions { MaxInboundMessageBytes = 128 };
            ComposerBridgeSession session = CreateSession(transport, options);
            await using (session.ConfigureAwait(true))
            {
                ComposerThemeChangedEventArgs? themeEvent = null;
                ComposerHighlightEventArgs? highlightEvent = null;
                session.ThemeChanged += (_, e) => themeEvent = e;
                session.HighlightRequested += (_, e) => highlightEvent = e;

                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                await transport.SimulateInboundAsync("""{"type":"SET_THEME","payload":{"theme":"dark"}}""").ConfigureAwait(true);
                Assert.Equal("dark", session.CurrentTheme);
                Assert.Equal(["dark"], transport.ThemeUpdates);
                Assert.NotNull(themeEvent);
                Assert.True(themeEvent.IsDark);

                await transport.SimulateInboundAsync("""{"type":"HIGHLIGHT_COMPONENT","payload":{"surfaceId":"s1","componentId":"btn","label":"Submit"}}""").ConfigureAwait(true);
                Assert.NotNull(highlightEvent);
                Assert.Equal("s1", highlightEvent.SurfaceId);
                Assert.Equal("btn", highlightEvent.ComponentId);
                Assert.Equal("Submit", highlightEvent.Label);

                // Oversized message is ignored.
                int countBefore = transport.PostedMessages.Count;
                string oversized = $"{{\"type\":\"GET_CATALOG\",\"pad\":\"{new string('a', 200)}\"}}";
                await transport.SimulateInboundAsync(oversized).ConfigureAwait(true);
                Assert.Equal(countBefore, transport.PostedMessages.Count);
            }
        }
    }

    [Fact]
    public async Task HandleInboundDataModelChange_GuardsNonStringSurfaceId_AndHonorsVersionDeleteOnNullAsync()
    {
        var manager = new SurfaceManager();
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            var session = new ComposerBridgeSession(manager, transport, Options.Create(new A2UiComposerOptions()));
            await using (session.ConfigureAwait(true))
            {
                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

                await transport.SimulateInboundAsync($$"""
                    {
                      "type": "RENDER_A2UI",
                      "payload": [
                        {"version":"1.0","createSurface":{"surfaceId":"v10dm","catalogId":"{{BasicV10CatalogId}}"} },
                        {"version":"1.0","updateDataModel":{"surfaceId":"v10dm","path":"/","value":{"name":"Ada"} } }
                      ]
                    }
                    """).ConfigureAwait(true);

                // Non-string surfaceId must be ignored without throwing.
                await transport.SimulateInboundAsync("""{"type":"DATA_MODEL_CHANGE","payload":{"updateDataModel":{"surfaceId":123,"path":"/name","value":"X"}}}""").ConfigureAwait(true);
                Assert.Equal("Ada", manager.GetSurface("v10dm")!.DataModel.Resolve(Core.Bindings.DynamicValue.FromPath("/name")));

                // v1.0 non-root null deletes the property.
                await transport.SimulateInboundAsync("""{"type":"DATA_MODEL_CHANGE","payload":{"updateDataModel":{"surfaceId":"v10dm","path":"/name","value":null}}}""").ConfigureAwait(true);
                Assert.DoesNotContain("name", manager.GetSurface("v10dm")!.DataModel.TopLevelKeys);

                // v0.9 non-root null preserves the key (DeleteOnNull = false).
                await transport.SimulateInboundAsync($$"""
                    {
                      "type": "RENDER_A2UI",
                      "payload": [
                        {"version":"v0.9","createSurface":{"surfaceId":"v09dm","catalogId":"{{BasicV09CatalogId}}"} },
                        {"version":"v0.9","updateDataModel":{"surfaceId":"v09dm","path":"/","value":{"name":"Ada"} } }
                      ]
                    }
                    """).ConfigureAwait(true);
                await transport.SimulateInboundAsync("""{"type":"DATA_MODEL_CHANGE","payload":{"updateDataModel":{"surfaceId":"v09dm","path":"/name","value":null}}}""").ConfigureAwait(true);
                Assert.Contains("name", manager.GetSurface("v09dm")!.DataModel.TopLevelKeys);
            }
        }
    }

    [Fact]
    public async Task RenderA2Ui_NonArrayPayload_RaisesRenderCompletedFailureAsync()
    {
        var transport = new FakeComposerTransport();
        await using (transport.ConfigureAwait(true))
        {
            ComposerBridgeSession session = CreateSession(transport, new A2UiComposerOptions());
            await using (session.ConfigureAwait(true))
            {
                ComposerRenderCompletedEventArgs? completed = null;
                session.RenderCompleted += (_, e) => completed = e;

                await session.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
                await transport.SimulateInboundAsync("""{"type":"RENDER_A2UI","renderId":"bad-1","payload":"oops"}""").ConfigureAwait(true);

                Assert.NotNull(completed);
                Assert.Equal("bad-1", completed.RenderId);
                Assert.False(completed.Succeeded);
                Assert.NotNull(completed.ErrorMessage);
            }
        }
    }

    [Fact]
    public void AddA2UiComposer_DefaultsSupportsHighlightToFalse_AndAllowsOptIn()
    {
        var defaultServices = new ServiceCollection();
        defaultServices.AddA2UiComposer();
        using ServiceProvider defaultSp = defaultServices.BuildServiceProvider();
        Assert.False(defaultSp.GetRequiredService<IOptions<A2UiComposerOptions>>().Value.SupportsHighlight);

        var optInServices = new ServiceCollection();
        optInServices.AddA2UiComposer(options => options.SupportsHighlight = true);
        using ServiceProvider optInSp = optInServices.BuildServiceProvider();
        Assert.True(optInSp.GetRequiredService<IOptions<A2UiComposerOptions>>().Value.SupportsHighlight);
    }

    [Fact]
    public void AddA2UiComposerBlazor_DefaultsSupportsHighlightToTrue_AndAllowsOptOut()
    {
        var defaultServices = new ServiceCollection();
        defaultServices.AddA2UiComposerBlazor();
        using ServiceProvider defaultSp = defaultServices.BuildServiceProvider();
        Assert.True(defaultSp.GetRequiredService<IOptions<A2UiComposerOptions>>().Value.SupportsHighlight);

        var optOutServices = new ServiceCollection();
        optOutServices.AddA2UiComposerBlazor(options => options.SupportsHighlight = false);
        using ServiceProvider optOutSp = optOutServices.BuildServiceProvider();
        Assert.False(optOutSp.GetRequiredService<IOptions<A2UiComposerOptions>>().Value.SupportsHighlight);
    }

    [Fact]
    public void AddA2UiComposerAvalonia_DefaultsSupportsHighlightToTrue_AndAllowsOptOut()
    {
        var defaultServices = new ServiceCollection();
        defaultServices.AddA2UiComposerAvalonia();
        using ServiceProvider defaultSp = defaultServices.BuildServiceProvider();
        Assert.True(defaultSp.GetRequiredService<IOptions<A2UiComposerOptions>>().Value.SupportsHighlight);

        var optOutServices = new ServiceCollection();
        optOutServices.AddA2UiComposerAvalonia(options => options.SupportsHighlight = false);
        using ServiceProvider optOutSp = optOutServices.BuildServiceProvider();
        Assert.False(optOutSp.GetRequiredService<IOptions<A2UiComposerOptions>>().Value.SupportsHighlight);
    }

    private static ComposerBridgeSession CreateSession(FakeComposerTransport transport, A2UiComposerOptions options) =>
        new(new SurfaceManager(), transport, Options.Create(options));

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
}
