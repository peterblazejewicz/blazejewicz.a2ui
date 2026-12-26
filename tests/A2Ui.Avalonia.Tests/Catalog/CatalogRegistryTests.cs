using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class CatalogRegistryTests
{
    [Fact]
    public void CreateDefault_Registers18Types()
    {
        var registry = CatalogRegistry.CreateDefault();

        Assert.Equal(18, registry.RegisteredTypes.Count);
    }

    [Theory]
    [InlineData("Text")]
    [InlineData("Image")]
    [InlineData("Icon")]
    [InlineData("Video")]
    [InlineData("AudioPlayer")]
    [InlineData("Divider")]
    [InlineData("Row")]
    [InlineData("Column")]
    [InlineData("List")]
    [InlineData("Card")]
    [InlineData("Tabs")]
    [InlineData("Modal")]
    [InlineData("Button")]
    [InlineData("TextField")]
    [InlineData("CheckBox")]
    [InlineData("ChoicePicker")]
    [InlineData("DateTimeInput")]
    [InlineData("Slider")]
    public void CreateDefault_ContainsSpecType(string componentType)
    {
        var registry = CatalogRegistry.CreateDefault();

        Assert.True(registry.TryGetEntry(componentType, out var entry));
        Assert.Equal(componentType, entry!.ComponentType);
    }

    [Fact]
    public void TryGetEntry_UnknownType_ReturnsFalse()
    {
        var registry = CatalogRegistry.CreateDefault();

        Assert.False(registry.TryGetEntry("NonExistent", out _));
    }

    [Fact]
    public void Register_DuplicateType_Throws()
    {
        var registry = new CatalogRegistry();
        registry.Register(new TextCatalogEntry());

        Assert.Throws<ArgumentException>(() => registry.Register(new TextCatalogEntry()));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("https://unknown.example.com/catalog.json", null)]
    [InlineData(null, "https://unknown.example.com/catalog.json")]
    public void V10_MissingOrUnmatchedCatalogId_FailsClosedWithNoSubCatalogs(
        string? surfaceCatalogId,
        string? componentCatalogId
    )
    {
        var registry = CatalogRegistry.CreateDefault();
        var manager = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        manager.Process(new A2UiOperation.CreateSurface { SurfaceId = "s1", CatalogId = surfaceCatalogId, Version = A2UiProtocolVersion.V10 });
        var surface = manager.GetSurface("s1")!;
        var component = new TextComponent { Id = "t1", CatalogId = componentCatalogId };

        Assert.False(registry.TryResolveEntry(surface, component, out var entry));
        Assert.Null(entry);
        Assert.Throws<A2UiCatalogException>(() => registry.ResolveEntry(surface, component));
    }

    [Fact]
    public void V10_CanonicalBasicCatalogId_ResolvesBuiltInEntry()
    {
        var registry = CatalogRegistry.CreateDefault();
        Assert.True(registry.IsKnownCatalog(A2UiProtocol.BasicCatalogIdV10));

        var manager = new SurfaceManager(options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient });
        manager.Process(new A2UiOperation.CreateSurface { SurfaceId = "s1", CatalogId = A2UiProtocol.BasicCatalogIdV10, Version = A2UiProtocolVersion.V10 });
        var surface = manager.GetSurface("s1")!;
        var component = new TextComponent { Id = "t1" };

        Assert.True(registry.TryResolveEntry(surface, component, out var entry));
        Assert.Equal("Text", entry!.ComponentType);
        Assert.Same(entry, registry.ResolveEntry(surface, component));
    }
}
