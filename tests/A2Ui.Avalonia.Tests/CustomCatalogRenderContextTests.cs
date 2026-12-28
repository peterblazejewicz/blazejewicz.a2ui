using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

/// <summary>
/// Verifies public <see cref="IRenderContext"/> members used by external custom catalogs
/// without internal assembly access.
/// </summary>
public sealed class CustomCatalogRenderContextTests
{
    private const string CustomCatalogId = "https://example.com/custom/v1/catalog.json";

    [AvaloniaFact]
    public void RenderContext_ExposesProtocolVersionEvaluationContextAndDispatchesWithCatalogId()
    {
        A2UiProtocolVersion? observedVersion = null;
        bool hadEvaluationContext = false;
        UserActionEventArgs? dispatched = null;

        var options = new A2UiAvaloniaOptions();
        options.RegisterCatalog(
            CustomCatalogId,
            sub => sub.Register("Trigger", (component, _, context) =>
            {
                observedVersion = context.ProtocolVersion;
                hadEvaluationContext = context.EvaluationContext is not null;
                context.DispatchAction(
                    component,
                    new ComponentAction { Event = new ActionEvent { Name = "custom_tap" } }
                );
                return new TextBlock { Text = "Triggered" };
            }),
            A2UiProtocol.Version10
        );

        CatalogRegistry registry = CatalogRegistry.CreateDefault(options: options);
        using var renderer = new A2UiRenderer(registry);
        renderer.UserAction += (_, args) => dispatched = args;

        var manager = new SurfaceManager();
        manager.Process($$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "s1",
                "catalogId": "{{{A2UiProtocol.BasicCatalogIdV10}}}",
                "components": [
                  { "id": "root", "component": "Trigger", "@catalogId": "{{{CustomCatalogId}}}" }
                ]
              }
            }
            """);
        Surface surface = manager.GetSurface("s1")!;

        _ = renderer.Render(surface);

        Assert.Equal(A2UiProtocolVersion.V10, observedVersion);
        Assert.True(hadEvaluationContext);
        Assert.NotNull(dispatched);
        Assert.Equal("custom_tap", dispatched.ActionName);
        Assert.Equal("root", dispatched.ComponentId);
        Assert.Equal(CustomCatalogId, dispatched.CatalogId);
    }

    [AvaloniaFact]
    public void RenderContext_FireUserAction_PreservesComponentCatalogId()
    {
        UserActionEventArgs? dispatched = null;

        var options = new A2UiAvaloniaOptions();
        options.RegisterCatalog(
            CustomCatalogId,
            sub => sub.Register("Trigger", (component, _, context) =>
            {
                context.FireUserAction("direct_tap", null, component.Id);
                return new TextBlock { Text = "Triggered" };
            }),
            A2UiProtocol.Version10
        );

        CatalogRegistry registry = CatalogRegistry.CreateDefault(options: options);
        using var renderer = new A2UiRenderer(registry);
        renderer.UserAction += (_, args) => dispatched = args;

        var manager = new SurfaceManager();
        manager.Process($$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "s1",
                "catalogId": "{{{A2UiProtocol.BasicCatalogIdV10}}}",
                "components": [
                  { "id": "root", "component": "Trigger", "@catalogId": "{{{CustomCatalogId}}}" }
                ]
              }
            }
            """);
        Surface surface = manager.GetSurface("s1")!;

        _ = renderer.Render(surface);

        Assert.NotNull(dispatched);
        Assert.Equal("direct_tap", dispatched.ActionName);
        Assert.Equal("root", dispatched.ComponentId);
        Assert.Equal(CustomCatalogId, dispatched.CatalogId);
    }
}
