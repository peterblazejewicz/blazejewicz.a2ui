using System;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests;

/// <summary>
/// Unit tests for multi-catalog additive merging and single-entry registration on
/// <see cref="CatalogRegistryBuilder{TEntry}"/>.
/// </summary>
public sealed class CatalogRegistryBuilderMultiCatalogTests
{
    private const string CustomCatalogId = "https://example.com/multi/v1/catalog.json";

    private sealed class FakeEntry(string componentType) : ICatalogEntry
    {
        public string ComponentType => componentType;
    }

    [Fact]
    public void Register_WithCatalogId_CreatesAndMergesSubCatalogEntries()
    {
        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .Register(CustomCatalogId, new FakeEntry("Alpha"), A2UiProtocol.Version10)
            .Register(CustomCatalogId, new FakeEntry("Beta"));

        CatalogRegistry<FakeEntry> registry = builder.Build();
        var surface = new Surface("s1", A2UiProtocol.BasicCatalogIdV10) { Version = A2UiProtocolVersion.V10 };

        Assert.True(registry.TryResolveEntry(surface, new GenericComponent { Id = "a", ComponentType = "Alpha", CatalogId = CustomCatalogId }, out FakeEntry? alpha));
        Assert.Equal("Alpha", alpha.ComponentType);
        Assert.True(registry.TryResolveEntry(surface, new GenericComponent { Id = "b", ComponentType = "Beta", CatalogId = CustomCatalogId }, out FakeEntry? beta));
        Assert.Equal("Beta", beta.ComponentType);
    }

    [Fact]
    public void RegisterCatalog_RepeatedCallsSameId_MergeEntriesAdditively()
    {
        CatalogRegistry<FakeEntry> partOne = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version10 }
            .Register(new FakeEntry("First"))
            .Build();
        CatalogRegistry<FakeEntry> partTwo = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version10 }
            .Register(new FakeEntry("Second"))
            .Build();

        CatalogRegistry<FakeEntry> combined = new CatalogRegistryBuilder<FakeEntry>()
            .RegisterCatalog(CustomCatalogId, partOne, A2UiProtocol.Version10)
            .RegisterCatalog(CustomCatalogId, partTwo, A2UiProtocol.Version10)
            .Build();

        var surface = new Surface("s1", A2UiProtocol.BasicCatalogIdV10) { Version = A2UiProtocolVersion.V10 };
        Assert.True(combined.TryResolveEntry(surface, new GenericComponent { Id = "c1", ComponentType = "First", CatalogId = CustomCatalogId }, out _));
        Assert.True(combined.TryResolveEntry(surface, new GenericComponent { Id = "c2", ComponentType = "Second", CatalogId = CustomCatalogId }, out _));
    }

    [Fact]
    public void RegisterCatalog_VersionMismatch_ThrowsInvalidOperationException()
    {
        CatalogRegistry<FakeEntry> partOne = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version10 }
            .Register(new FakeEntry("First"))
            .Build();
        CatalogRegistry<FakeEntry> partTwo = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version09 }
            .Register(new FakeEntry("Second"))
            .Build();

        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .RegisterCatalog(CustomCatalogId, partOne, A2UiProtocol.Version10);

        Assert.Throws<InvalidOperationException>(() =>
            builder.RegisterCatalog(CustomCatalogId, partTwo, A2UiProtocol.Version09)
        );
    }

    [Fact]
    public void RegisterCatalog_DuplicateComponentType_ThrowsArgumentException()
    {
        CatalogRegistry<FakeEntry> partOne = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version10 }
            .Register(new FakeEntry("Shared"))
            .Build();
        CatalogRegistry<FakeEntry> partTwo = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version10 }
            .Register(new FakeEntry("Shared"))
            .Build();

        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .RegisterCatalog(CustomCatalogId, partOne, A2UiProtocol.Version10);

        Assert.Throws<ArgumentException>(() =>
            builder.RegisterCatalog(CustomCatalogId, partTwo, A2UiProtocol.Version10)
        );
    }

    [Fact]
    public void Register_WithCatalogId_VersionMismatch_ThrowsInvalidOperationException()
    {
        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .Register(CustomCatalogId, new FakeEntry("Alpha"), A2UiProtocol.Version10);

        Assert.Throws<InvalidOperationException>(() =>
            builder.Register(CustomCatalogId, new FakeEntry("Beta"), A2UiProtocol.Version09)
        );
    }

    [Fact]
    public void Register_WithCatalogId_DuplicateComponentType_ThrowsArgumentException()
    {
        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .Register(CustomCatalogId, new FakeEntry("Shared"), A2UiProtocol.Version10);

        Assert.Throws<ArgumentException>(() =>
            builder.Register(CustomCatalogId, new FakeEntry("Shared"), A2UiProtocol.Version10)
        );
    }

    [Fact]
    public void Register_WithCatalogId_NullVersionDefaultsToVersion10()
    {
        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .Register(CustomCatalogId, new FakeEntry("Alpha"));

        CatalogRegistry<FakeEntry> registry = builder.Build();
        var v10Surface = new Surface("s1", A2UiProtocol.BasicCatalogIdV10) { Version = A2UiProtocolVersion.V10 };

        Assert.True(registry.TryResolveEntry(v10Surface, new GenericComponent { Id = "a", ComponentType = "Alpha", CatalogId = CustomCatalogId }, out _));
        Assert.Throws<InvalidOperationException>(() =>
            builder.Register(CustomCatalogId, new FakeEntry("Beta"), A2UiProtocol.Version09)
        );
    }

    [Fact]
    public void Register_WithCatalogId_NullVersionOnSecondCallInheritsExistingVersion()
    {
        CatalogRegistry<FakeEntry> registry = new CatalogRegistryBuilder<FakeEntry>()
            .Register(CustomCatalogId, new FakeEntry("Alpha"), A2UiProtocol.Version09)
            .Register(CustomCatalogId, new FakeEntry("Beta"))
            .Build();

        var v09Surface = new Surface("s1", A2UiProtocol.BasicCatalogIdV09) { Version = A2UiProtocolVersion.V09 };
        Assert.True(registry.TryResolveEntry(v09Surface, new GenericComponent { Id = "a", ComponentType = "Alpha", CatalogId = CustomCatalogId }, out _));
        Assert.True(registry.TryResolveEntry(v09Surface, new GenericComponent { Id = "b", ComponentType = "Beta", CatalogId = CustomCatalogId }, out _));
    }

    [Fact]
    public void RegisterCatalog_NullVersionOverride_InheritsCatalogProtocolVersion()
    {
        CatalogRegistry<FakeEntry> partOne = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version10 }
            .Register(new FakeEntry("First"))
            .Build();
        CatalogRegistry<FakeEntry> partTwo = new CatalogRegistryBuilder<FakeEntry>()
        { CatalogId = CustomCatalogId, ProtocolVersion = A2UiProtocol.Version09 }
            .Register(new FakeEntry("Second"))
            .Build();

        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .RegisterCatalog(CustomCatalogId, partOne);

        Assert.Throws<InvalidOperationException>(() =>
            builder.RegisterCatalog(CustomCatalogId, partTwo)
        );
    }

    [Fact]
    public void Build_ReusingBuilderAfterBuild_DoesNotMutatePreviouslyBuiltSubCatalog()
    {
        var builder = new CatalogRegistryBuilder<FakeEntry>()
            .Register(CustomCatalogId, new FakeEntry("Alpha"), A2UiProtocol.Version10);

        CatalogRegistry<FakeEntry> firstSnapshot = builder.Build();
        builder.Register(CustomCatalogId, new FakeEntry("Beta"), A2UiProtocol.Version10);
        CatalogRegistry<FakeEntry> secondSnapshot = builder.Build();

        var surface = new Surface("s1", A2UiProtocol.BasicCatalogIdV10) { Version = A2UiProtocolVersion.V10 };
        Assert.True(firstSnapshot.TryResolveEntry(surface, new GenericComponent { Id = "a", ComponentType = "Alpha", CatalogId = CustomCatalogId }, out _));
        Assert.False(firstSnapshot.TryResolveEntry(surface, new GenericComponent { Id = "b", ComponentType = "Beta", CatalogId = CustomCatalogId }, out _));
        Assert.True(secondSnapshot.TryResolveEntry(surface, new GenericComponent { Id = "b", ComponentType = "Beta", CatalogId = CustomCatalogId }, out _));
    }
}
