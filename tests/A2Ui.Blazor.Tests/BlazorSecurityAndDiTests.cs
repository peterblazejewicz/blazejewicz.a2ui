using System.Text.Json;
using AngleSharp.Dom;
using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Blazor.Components;
using Blazejewicz.A2Ui.Blazor.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

/// <summary>
/// Verifies DI scoping isolation, optional logging tolerance, XSS/Markdown sanitization,
/// media/SVG security rejection, and template-scoped data model updates in <c>A2Ui.Blazor</c>.
/// </summary>
public sealed class BlazorSecurityAndDiTests
{
    private const string BasicCatalogV1 = A2UiProtocol.BasicCatalogIdV10;

    [Fact]
    public void AddA2UiBlazor_ConcurrentScopes_IsolateSurfaceManagerAndRpcHandler()
    {
        ServiceCollection services = new();
        services.AddA2UiBlazor();

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope1 = provider.CreateScope();
        using IServiceScope scope2 = provider.CreateScope();

        SurfaceManager manager1 = scope1.ServiceProvider.GetRequiredService<SurfaceManager>();
        SurfaceManager manager2 = scope2.ServiceProvider.GetRequiredService<SurfaceManager>();
        RpcHandler rpc1 = scope1.ServiceProvider.GetRequiredService<RpcHandler>();
        RpcHandler rpc2 = scope2.ServiceProvider.GetRequiredService<RpcHandler>();

        Assert.NotSame(manager1, manager2);
        Assert.NotSame(rpc1, rpc2);
        Assert.Same(manager1, scope1.ServiceProvider.GetRequiredService<SurfaceManager>());
        Assert.Same(rpc1, scope1.ServiceProvider.GetRequiredService<RpcHandler>());
    }

    [Fact]
    public void AddA2UiBlazor_CustomIUrlLauncherRegisteredBefore_TakesPrecedenceOverDefault()
    {
        RecordingUrlLauncher customLauncher = new();
        ServiceCollection services = new();
        services.AddScoped<IJSRuntime, StubJsRuntime>();
        services.AddScoped<IUrlLauncher>(_ => customLauncher);
        services.AddA2UiBlazor();

        using ServiceProvider provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }
        );
        using IServiceScope scope = provider.CreateScope();

        IUrlLauncher resolved = scope.ServiceProvider.GetRequiredService<IUrlLauncher>();
        Assert.Same(customLauncher, resolved);
        Assert.IsNotType<BlazorUrlLauncher>(resolved);
    }

    [Fact]
    public async Task A2UiSurface_OpenUrlButton_DispatchesToCustomIUrlLauncherInWebViewHostAsync()
    {
        const string TargetUrl = "https://github.com/a2ui-project/a2ui";
        RecordingUrlLauncher customLauncher = new();

        BunitContext bunitContext = new();
        await using var _ = bunitContext.ConfigureAwait(true);
        bunitContext.JSInterop.Mode = JSRuntimeMode.Loose;
        bunitContext.Services.AddScoped<IUrlLauncher>(_ => customLauncher);
        bunitContext.Services.AddA2UiBlazor();

        SurfaceManager manager = bunitContext.Services.GetRequiredService<SurfaceManager>();
        manager.Process(
            $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "hybrid-open-url-surface",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  {
                    "id": "root",
                    "component": "Button",
                    "child": "label",
                    "action": {
                      "functionCall": {
                        "@call": "openUrl",
                        "args": {
                          "url": "{{TargetUrl}}"
                        }
                      }
                    }
                  },
                  { "id": "label", "component": "Text", "text": "Open A2UI" }
                ]
              }
            }
            """
        );

        bunitContext.Renderer.SetRendererInfo(new RendererInfo("WebView", isInteractive: true));
        IRenderedComponent<A2UiSurface> cut = bunitContext.Render<A2UiSurface>(p => p
            .Add(x => x.SurfaceId, "hybrid-open-url-surface")
        );

        cut.Find("button.a2ui-button").Click();

        (Uri Url, bool HasUserActivation) call = Assert.Single(customLauncher.Calls);
        Assert.Equal(TargetUrl, call.Url.AbsoluteUri);
        Assert.True(call.HasUserActivation);
    }

    [Fact]
    public async Task A2UiSurface_WithoutAddLogging_RendersCleanlyAsync()
    {
        BunitContext bunitContext = new();
        await using var _ = bunitContext.ConfigureAwait(true);
        bunitContext.JSInterop.Mode = JSRuntimeMode.Loose;
        bunitContext.Services.AddA2UiBlazor();

        SurfaceManager manager = bunitContext.Services.GetRequiredService<SurfaceManager>();
        manager.Process(
            $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "no-logging-surface",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "Hello without logging" }
                ]
              }
            }
            """
        );

        bunitContext.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        IRenderedComponent<A2UiSurface> cut = bunitContext.Render<A2UiSurface>(p => p
            .Add(x => x.SurfaceId, "no-logging-surface")
        );

        Assert.Contains("Hello without logging", cut.Markup, StringComparison.Ordinal);
        Assert.NotNull(cut.Find("[data-a2ui-id='root']"));
    }

    [Fact]
    public async Task MarkdownAndText_RawHtmlPayload_RendersEscapedTextOnlyAsync()
    {
        BunitContext bunitContext = new();
        await using var _ = bunitContext.ConfigureAwait(true);
        bunitContext.JSInterop.Mode = JSRuntimeMode.Loose;
        bunitContext.Services.AddA2UiBlazor();

        SurfaceManager manager = bunitContext.Services.GetRequiredService<SurfaceManager>();
        const string Payload = "Safe <script>alert(1)</script> and <img src=x onerror=alert(2)>";
        manager.Process(
            $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "xss-surface",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  { "id": "root", "component": "Text", "text": {{JsonSerializer.Serialize(Payload)}} }
                ]
              }
            }
            """
        );

        bunitContext.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        IRenderedComponent<A2UiSurface> cut = bunitContext.Render<A2UiSurface>(p => p
            .Add(x => x.SurfaceId, "xss-surface")
        );

        Assert.Empty(cut.FindAll("script"));
        Assert.Empty(cut.FindAll("img"));
        Assert.Contains("<script>alert(1)</script>", cut.Find(".a2ui-text").TextContent, StringComparison.Ordinal);
        Assert.Contains("<img src=x onerror=alert(2)>", cut.Find(".a2ui-text").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MediaAndIcon_RejectMaliciousSvgPathAndSvgDataUrlAsync()
    {
        BunitContext bunitContext = new();
        await using var _ = bunitContext.ConfigureAwait(true);
        bunitContext.JSInterop.Mode = JSRuntimeMode.Loose;
        bunitContext.Services.AddA2UiBlazor();

        SurfaceManager manager = bunitContext.Services.GetRequiredService<SurfaceManager>();
        manager.Process(
            $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "security-media-surface",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  { "id": "root", "component": "Column", "children": ["badIcon", "badImg"] },
                  { "id": "badIcon", "component": "Icon", "name": { "svgPath": "<script>alert(1)</script>" } },
                  { "id": "badImg", "component": "Image", "url": "data:image/svg+xml,<svg onload=alert(1)></svg>", "description": "Blocked SVG" }
                ]
              }
            }
            """
        );

        bunitContext.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        IRenderedComponent<A2UiSurface> cut = bunitContext.Render<A2UiSurface>(p => p
            .Add(x => x.SurfaceId, "security-media-surface")
        );

        IElement badIconNode = cut.Find("[data-a2ui-id='badIcon']");
        Assert.Empty(badIconNode.QuerySelectorAll("svg"));
        Assert.Empty(badIconNode.QuerySelectorAll("script"));
        Assert.DoesNotContain("<script>", badIconNode.InnerHtml, StringComparison.OrdinalIgnoreCase);

        IElement badImgNode = cut.Find("[data-a2ui-id='badImg']");
        Assert.Empty(badImgNode.QuerySelectorAll("img"));
        Assert.DoesNotContain("data:image/svg+xml", badImgNode.InnerHtml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ComponentContext_UpdateDataModel_HandlesEmptyAndDotTemplateScopedPaths()
    {
        SurfaceManager manager = new();
        manager.Process(
            $$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "scope-surface",
                "catalogId": "{{BasicCatalogV1}}",
                "components": [
                  { "id": "root", "component": "Text", "text": "item" }
                ],
                "dataModel": {
                  "items": ["alpha", "beta"]
                }
              }
            }
            """
        );

        Surface surface = manager.GetSurface("scope-surface")!;
        A2UiComponent root = surface.Components["root"];
        CatalogRegistry<A2UiBlazorCatalogEntry> catalog = A2UiBlazorCatalog.CreateDefault();
        SurfaceEvaluationSession session = new(surface, null);

        A2UiComponentContext scopedContext = new()
        {
            Surface = surface,
            Component = root,
            ScopedComponentId = "root[0]",
            CollectionIndex = 0,
            ScopePath = "/items/0",
            ScopePrefix = "0",
            EvaluationSession = session.WithScope("/items/0", 0),
            Catalog = catalog,
        };

        scopedContext.UpdateDataModel(string.Empty, "updated-empty");
        Assert.Equal("updated-empty", ReadStringAt(surface, "/items/0"));

        scopedContext.UpdateDataModel(".", "updated-dot");
        Assert.Equal("updated-dot", ReadStringAt(surface, "/items/0"));

        scopedContext.UpdateDataModel(".", JsonSerializer.SerializeToElement("updated-json-dot"));
        Assert.Equal("updated-json-dot", ReadStringAt(surface, "/items/0"));

        Assert.Equal("beta", ReadStringAt(surface, "/items/1"));

        A2UiComponentContext rootScopeContext = new()
        {
            Surface = surface,
            Component = root,
            ScopedComponentId = "root",
            ScopePath = "/",
            EvaluationSession = session,
            Catalog = catalog,
        };

        rootScopeContext.UpdateDataModel(string.Empty, JsonSerializer.SerializeToElement(new { items = new[] { "gamma" } }));
        Assert.Equal("gamma", ReadStringAt(surface, "/items/0"));
    }

    private static string? ReadStringAt(Surface surface, string pointer)
    {
        using JsonDocument doc = JsonDocument.Parse(surface.DataModel.ToJson());
        JsonElement current = doc.RootElement;
        foreach (string segment in pointer.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.ValueKind == JsonValueKind.Array && int.TryParse(segment, out int idx))
            {
                current = current[idx];
            }
            else if (current.ValueKind == JsonValueKind.Object && current.TryGetProperty(segment, out JsonElement next))
            {
                current = next;
            }
            else
            {
                return null;
            }
        }

        return current.ValueKind == JsonValueKind.String ? current.GetString() : current.GetRawText();
    }

    private sealed class RecordingUrlLauncher : IUrlLauncher
    {
        public List<(Uri Url, bool HasUserActivation)> Calls { get; } = [];

        public ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default)
        {
            this.Calls.Add((url, hasUserActivation));
            return ValueTask.CompletedTask;
        }
    }

    private sealed class StubJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            throw new NotSupportedException($"Unexpected JS interop call: {identifier}");

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            throw new NotSupportedException($"Unexpected JS interop call: {identifier}");
    }
}
