using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

/// <summary>
/// Verifies additive sub-catalog merging and error checks on <see cref="A2UiAvaloniaOptions.RegisterCatalog"/>
/// and <see cref="CatalogRegistryBuilder.Register(string, ICatalogEntry, string?)"/>.
/// </summary>
public sealed class AvaloniaOptionsMultiCatalogTests
{
    private const string CustomCatalogId = "https://example.com/avalonia-multi/v1/catalog.json";

    private sealed class SimpleTextEntry(string componentType, string text) : ICatalogEntry
    {
        public string ComponentType => componentType;

        public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context) =>
            new TextBlock { Text = text };

        public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context) =>
            false;
    }

    [AvaloniaFact]
    public void Builder_RegisterWithCatalogId_CreatesAndMergesSubCatalogEntries()
    {
        CatalogRegistry registry = new CatalogRegistryBuilder()
            .Register(CustomCatalogId, new SimpleTextEntry("WidgetA", "A"), A2UiProtocol.Version10)
            .Register(CustomCatalogId, new SimpleTextEntry("WidgetB", "B"))
            .Build();

        var manager = new SurfaceManager();
        manager.Process($$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "s1",
                "catalogId": "{{{A2UiProtocol.BasicCatalogIdV10}}}"
              }
            }
            """);

        Surface surface = manager.GetSurface("s1")!;
        Assert.True(registry.TryResolveEntry(surface, new GenericComponent { Id = "a", ComponentType = "WidgetA", CatalogId = CustomCatalogId }, out _));
        Assert.True(registry.TryResolveEntry(surface, new GenericComponent { Id = "b", ComponentType = "WidgetB", CatalogId = CustomCatalogId }, out _));
    }

    [AvaloniaFact]
    public void RegisterCatalog_RepeatedCallsSameId_MergeAdditively()
    {
        var options = new A2UiAvaloniaOptions()
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register("WidgetA", static (_, _, _) => new TextBlock { Text = "A" }))
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register("WidgetB", static (_, _, _) => new TextBlock { Text = "B" }));

        CatalogRegistry registry = CatalogRegistry.CreateDefault(options: options);
        var manager = new SurfaceManager();
        manager.Process($$$"""
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "s1",
                "catalogId": "{{{A2UiProtocol.BasicCatalogIdV10}}}",
                "components": [
                  { "id": "root", "component": "Column", "children": ["a", "b"] },
                  { "id": "a", "component": "WidgetA", "@catalogId": "{{{CustomCatalogId}}}" },
                  { "id": "b", "component": "WidgetB", "@catalogId": "{{{CustomCatalogId}}}" }
                ]
              }
            }
            """);

        using var renderer = new A2UiRenderer(registry);
        Control root = renderer.Render(manager.GetSurface("s1")!);
        StackPanel panel = Assert.IsType<StackPanel>(root);
        Assert.Equal("A", Assert.IsType<TextBlock>(panel.Children[0]).Text);
        Assert.Equal("B", Assert.IsType<TextBlock>(panel.Children[1]).Text);
    }

    [Fact]
    public void RegisterCatalog_VersionMismatch_ThrowsInvalidOperationException()
    {
        var options = new A2UiAvaloniaOptions()
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register("WidgetA", static (_, _, _) => new TextBlock()), A2UiProtocol.Version10)
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register("WidgetB", static (_, _, _) => new TextBlock()), A2UiProtocol.Version09);

        Assert.Throws<InvalidOperationException>(() => CatalogRegistry.CreateDefault(options: options));
    }

    [Fact]
    public void RegisterCatalog_DuplicateComponentType_ThrowsArgumentException()
    {
        var options = new A2UiAvaloniaOptions()
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register("Dup", static (_, _, _) => new TextBlock()))
            .RegisterCatalog(CustomCatalogId, static sub => sub.Register("Dup", static (_, _, _) => new TextBlock()));

        Assert.Throws<ArgumentException>(() => CatalogRegistry.CreateDefault(options: options));
    }
}
