using System;
using System.Collections.Generic;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Core.Tests.Rendering;

public sealed class CatalogRegistryCoreTests
{
    private const string CustomCatalogId = "https://example.com/catalogs/custom/catalog.json";
    private const string OtherCatalogId = "https://example.com/catalogs/other/catalog.json";
    private const string UnknownCatalogId = "https://example.com/catalogs/unknown/catalog.json";

    [Fact]
    public void Defaults_MatchBasicCatalogV10()
    {
        CatalogRegistry<TestCatalogEntry> registry = new();

        Assert.Equal(A2UiProtocol.BasicCatalogIdV10, registry.CatalogId);
        Assert.Equal(A2UiProtocol.Version10, registry.ProtocolVersion);
        Assert.Empty(registry.RegisteredTypes);
    }

    [Fact]
    public void TryGetEntry_ReturnsRegisteredEntry_AndMissesUnknownType()
    {
        TestCatalogEntry textEntry = new("Text", "primary");
        CatalogRegistry<TestCatalogEntry> registry = new();
        registry.Register(textEntry);

        Assert.True(registry.TryGetEntry("Text", out TestCatalogEntry? found));
        Assert.Same(textEntry, found);
        Assert.False(registry.TryGetEntry("Missing", out TestCatalogEntry? missing));
        Assert.Null(missing);
        Assert.Equal("Text", Assert.Single(registry.RegisteredTypes));
    }

    [Fact]
    public void Register_DuplicateComponentType_ThrowsArgumentException()
    {
        CatalogRegistry<TestCatalogEntry> registry = new();
        registry.Register(new TestCatalogEntry("Text", "first"));

        Assert.Throws<ArgumentException>(() => registry.Register(new TestCatalogEntry("Text", "second")));
        Assert.True(registry.TryGetEntry("Text", out TestCatalogEntry? entry));
        Assert.Equal("first", entry.Tag);
    }

    [Fact]
    public void RegisterOrReplace_AddsNewAndOverridesExisting()
    {
        CatalogRegistry<TestCatalogEntry> registry = new();
        TestCatalogEntry first = new("Text", "first");
        TestCatalogEntry second = new("Text", "second");
        TestCatalogEntry button = new("Button", "btn");

        registry.RegisterOrReplace(first);
        Assert.True(registry.TryGetEntry("Text", out TestCatalogEntry? initial));
        Assert.Same(first, initial);

        registry.Freeze();
        IReadOnlyCollection<string> snapshot = registry.RegisteredTypes;

        registry.RegisterOrReplace(second);
        registry.RegisterOrReplace(button);

        Assert.True(registry.TryGetEntry("Text", out TestCatalogEntry? overridden));
        Assert.Same(second, overridden);
        Assert.True(registry.TryGetEntry("Button", out TestCatalogEntry? added));
        Assert.Same(button, added);
        Assert.Equal("Text", Assert.Single(snapshot));
        Assert.Equal(2, registry.RegisteredTypes.Count);
    }

    [Fact]
    public void TryResolveEntry_MultiCatalogPrecedence_PrefersComponentCatalogOverSurfaceDefault()
    {
        CatalogRegistry<TestCatalogEntry> root = new();
        TestCatalogEntry primaryText = new("Text", "primary");
        TestCatalogEntry customText = new("Text", "custom");
        TestCatalogEntry otherText = new("Text", "other");
        root.Register(primaryText);

        CatalogRegistry<TestCatalogEntry> customCatalog = new() { CatalogId = CustomCatalogId };
        customCatalog.Register(customText);

        CatalogRegistry<TestCatalogEntry> otherCatalog = new() { CatalogId = OtherCatalogId };
        otherCatalog.Register(otherText);

        root.RegisterCatalog(CustomCatalogId, customCatalog);
        root.RegisterCatalog(OtherCatalogId, otherCatalog);

        // Component catalog overrides surface default catalog.
        Assert.True(root.TryResolveEntry(OtherCatalogId, CustomCatalogId, "Text", out TestCatalogEntry? fromComponent));
        Assert.Same(otherText, fromComponent);

        // Surface default catalog used when component catalogId is null or empty.
        Assert.True(root.TryResolveEntry(null, CustomCatalogId, "Text", out TestCatalogEntry? fromSurfaceNull));
        Assert.Same(customText, fromSurfaceNull);
        Assert.True(root.TryResolveEntry("", CustomCatalogId, "Text", out TestCatalogEntry? fromSurfaceEmpty));
        Assert.Same(customText, fromSurfaceEmpty);

        // Unknown catalog ID must NOT fall back to primary when sub-catalogs are registered.
        Assert.False(root.TryResolveEntry(UnknownCatalogId, null, "Text", out TestCatalogEntry? unknown));
        Assert.Null(unknown);

        // Built-in catalog ID falls back to primary catalog entries.
        Assert.True(root.TryResolveEntry(A2UiProtocol.BasicCatalogIdV10, null, "Text", out TestCatalogEntry? builtIn));
        Assert.Same(primaryText, builtIn);
    }

    [Fact]
    public void ResolveEntry_SupportedCatalogIds_RejectsUnsupportedCatalog()
    {
        CatalogRegistry<TestCatalogEntry> root = new();
        CatalogRegistry<TestCatalogEntry> customCatalog = new() { CatalogId = CustomCatalogId };
        customCatalog.Register(new TestCatalogEntry("Widget", "custom"));
        root.RegisterCatalog(CustomCatalogId, customCatalog);

        Surface surface = new("surface-1", A2UiProtocol.BasicCatalogIdV10)
        {
            Version = A2UiProtocolVersion.V10,
            SupportedCatalogIds = [A2UiProtocol.BasicCatalogIdV10],
        };
        GenericComponent component = CreateComponent("c1", "Widget", CustomCatalogId);

        Assert.False(root.TryResolveEntry(surface, component, out TestCatalogEntry? resolved));
        Assert.Null(resolved);

        (TestCatalogEntry? coreEntry, string? error) = root.ResolveEntryCore(surface, component);
        Assert.Null(coreEntry);
        Assert.Equal($"Catalog '{CustomCatalogId}' is not supported by surface 'surface-1'.", error);

        A2UiCatalogException ex = Assert.Throws<A2UiCatalogException>(() => root.ResolveEntry(surface, component));
        Assert.Equal($"Catalog '{CustomCatalogId}' is not supported by surface 'surface-1'.", ex.Message);
    }

    [Fact]
    public void ResolveEntry_V10_MissingCatalogId_FailsClosed()
    {
        CatalogRegistry<TestCatalogEntry> root = new();
        root.Register(new TestCatalogEntry("Text", "primary"));

        Surface surface = new("surface-v10") { Version = A2UiProtocolVersion.V10 };
        GenericComponent component = CreateComponent("txt-1", "Text", null);

        Assert.False(root.TryResolveEntry(surface, component, out TestCatalogEntry? resolved));
        Assert.Null(resolved);

        A2UiCatalogException ex = Assert.Throws<A2UiCatalogException>(() => root.ResolveEntry(surface, component));
        Assert.Equal(
            "Component 'txt-1' does not specify a catalogId and surface 'surface-v10' has no default catalogId.",
            ex.Message
        );
    }

    [Fact]
    public void ResolveEntry_V10_VersionMismatchWithV09Catalog_ThrowsCatalogException()
    {
        CatalogRegistry<TestCatalogEntry> root = new();
        CatalogRegistry<TestCatalogEntry> legacyCatalog = new()
        {
            CatalogId = CustomCatalogId,
            ProtocolVersion = A2UiProtocol.Version091,
        };
        legacyCatalog.Register(new TestCatalogEntry("Widget", "legacy"));
        root.RegisterCatalog(CustomCatalogId, legacyCatalog);

        Surface surface = new("surface-v10", CustomCatalogId) { Version = A2UiProtocolVersion.V10 };
        GenericComponent component = CreateComponent("w-1", "Widget", CustomCatalogId);

        Assert.False(root.TryResolveEntry(surface, component, out TestCatalogEntry? resolved));
        Assert.Null(resolved);

        A2UiCatalogException ex = Assert.Throws<A2UiCatalogException>(() => root.ResolveEntry(surface, component));
        Assert.Equal(
            $"Protocol version mismatch: cannot mix catalog '{CustomCatalogId}' ({A2UiProtocol.Version091}) with surface version {A2UiProtocol.Version10}.",
            ex.Message
        );
    }

    [Fact]
    public void ResolveEntry_V10_MissingComponentAndUnknownCatalog_ThrowExpectedMessages()
    {
        CatalogRegistry<TestCatalogEntry> root = new();
        root.Register(new TestCatalogEntry("Text", "primary"));

        CatalogRegistry<TestCatalogEntry> customCatalog = new() { CatalogId = CustomCatalogId };
        customCatalog.Register(new TestCatalogEntry("Widget", "custom"));
        root.RegisterCatalog(CustomCatalogId, customCatalog);

        Surface surface = new("surface-v10", CustomCatalogId) { Version = A2UiProtocolVersion.V10 };

        A2UiCatalogException missingInSub = Assert.Throws<A2UiCatalogException>(() =>
            root.ResolveEntry(surface, CreateComponent("c1", "Text", CustomCatalogId))
        );
        Assert.Equal($"Component type 'Text' was not found in catalog '{CustomCatalogId}'.", missingInSub.Message);

        A2UiCatalogException missingInBuiltIn = Assert.Throws<A2UiCatalogException>(() =>
            root.ResolveEntry(surface, CreateComponent("c2", "Missing", A2UiProtocol.BasicCatalogIdV10))
        );
        Assert.Equal(
            $"Component type 'Missing' was not found in catalog '{A2UiProtocol.BasicCatalogIdV10}'.",
            missingInBuiltIn.Message
        );

        A2UiCatalogException unknownCatalog = Assert.Throws<A2UiCatalogException>(() =>
            root.ResolveEntry(surface, CreateComponent("c3", "Text", UnknownCatalogId))
        );
        Assert.Equal($"Catalog '{UnknownCatalogId}' is not supported by surface 'surface-v10'.", unknownCatalog.Message);
    }

    [Fact]
    public void ResolveEntry_V09_FallsBackToPrimaryEntriesWhenNoSubCatalogsRegistered()
    {
        TestCatalogEntry primaryText = new("Text", "primary");
        CatalogRegistry<TestCatalogEntry> root = new();
        root.Register(primaryText);

        Surface surfaceWithUnknownCatalog = new("legacy-1", UnknownCatalogId) { Version = A2UiProtocolVersion.V09 };
        GenericComponent textComponent = CreateComponent("t1", "Text", null);

        TestCatalogEntry resolved = root.ResolveEntry(surfaceWithUnknownCatalog, textComponent);
        Assert.Same(primaryText, resolved);

        Surface surfaceWithoutCatalog = new("legacy-2") { Version = A2UiProtocolVersion.V091 };
        GenericComponent missingComponent = CreateComponent("m1", "Missing", null);

        A2UiCatalogException ex = Assert.Throws<A2UiCatalogException>(() =>
            root.ResolveEntry(surfaceWithoutCatalog, missingComponent)
        );
        Assert.Equal("Component type 'Missing' was not found in catalog '(default)'.", ex.Message);
    }

    [Fact]
    public void IsKnownCatalog_RecognizesEmptyBuiltInPrimaryAndRegisteredCatalogs()
    {
        CatalogRegistry<TestCatalogEntry> root = new() { CatalogId = OtherCatalogId };
        root.RegisterCatalog(CustomCatalogId, new CatalogRegistry<TestCatalogEntry>());

        Assert.True(root.IsKnownCatalog(null));
        Assert.True(root.IsKnownCatalog(""));
        Assert.True(root.IsKnownCatalog("basic"));
        Assert.True(root.IsKnownCatalog("minimal"));
        Assert.True(root.IsKnownCatalog(A2UiProtocol.BasicCatalogIdV10));
        Assert.True(root.IsKnownCatalog(A2UiProtocol.BasicCatalogIdV091));
        Assert.True(root.IsKnownCatalog(A2UiProtocol.BasicCatalogIdV09));
        Assert.True(root.IsKnownCatalog("https://example.com/specification/v1_0/custom/catalog.json"));
        Assert.True(root.IsKnownCatalog("https://example.com/specification/v0_9/custom/catalog.json"));
        Assert.True(root.IsKnownCatalog("https://example.com/specification/v0_9_1/custom/catalog.json"));
        Assert.True(root.IsKnownCatalog(OtherCatalogId));
        Assert.True(root.IsKnownCatalog(CustomCatalogId));
        Assert.False(root.IsKnownCatalog(UnknownCatalogId));
    }

    [Fact]
    public void Freeze_ProducesImmutableSnapshot_AndBuilderBuildsFrozenRegistry()
    {
        CatalogRegistry<TestCatalogEntry> subCatalog = new()
        {
            CatalogId = CustomCatalogId,
            ProtocolVersion = A2UiProtocol.Version09,
        };
        subCatalog.Register(new TestCatalogEntry("CustomBox", "sub"));

        CatalogRegistryBuilder<TestCatalogEntry> builder = new()
        {
            CatalogId = A2UiProtocol.BasicCatalogIdV10,
            ProtocolVersion = A2UiProtocol.Version10,
        };
        builder
            .Register(new TestCatalogEntry("Text", "first"))
            .RegisterOrReplace(new TestCatalogEntry("Text", "replaced"))
            .RegisterCatalog(CustomCatalogId, subCatalog);

        Assert.Throws<ArgumentException>(() => builder.Register(new TestCatalogEntry("Text", "duplicate")));

        CatalogRegistry<TestCatalogEntry> registry = builder.Build();
        IReadOnlyCollection<string> frozenKeys = registry.RegisteredTypes;

        Assert.True(Assert.IsAssignableFrom<ICollection<string>>(frozenKeys).IsReadOnly);
        Assert.Equal("Text", Assert.Single(frozenKeys));
        Assert.True(registry.TryGetEntry("Text", out TestCatalogEntry? textEntry));
        Assert.Equal("replaced", textEntry.Tag);

        // Mutating the builder after Build() does not alter the built registry.
        builder.Register(new TestCatalogEntry("Card", "builder-only"));
        Assert.False(registry.TryGetEntry("Card", out _));

        // Explicit Freeze() and subsequent mutation preserve previously captured snapshot immutability.
        registry.Freeze();
        registry.Register(new TestCatalogEntry("Button", "after-freeze"));

        Assert.Equal("Text", Assert.Single(frozenKeys));
        Assert.Equal(2, registry.RegisteredTypes.Count);
        Assert.True(registry.TryGetEntry("Button", out _));

        // Sub-catalog protocol version was preserved from subCatalog.ProtocolVersion.
        Surface v10Surface = new("s-v10", CustomCatalogId) { Version = A2UiProtocolVersion.V10 };
        A2UiCatalogException mismatch = Assert.Throws<A2UiCatalogException>(() =>
            registry.ResolveEntry(v10Surface, CreateComponent("cb-1", "CustomBox", CustomCatalogId))
        );
        Assert.Contains(A2UiProtocol.Version09, mismatch.Message);
    }

    [Fact]
    public void Builder_Populate_ValidatesTargetAndPopulatesFrozenRegistry()
    {
        CatalogRegistryBuilder<TestCatalogEntry> builder = new()
        {
            CatalogId = CustomCatalogId,
            ProtocolVersion = A2UiProtocol.Version091,
        };
        TestCatalogEntry entry = new("Widget", "populated");
        builder.Register(entry);

        Assert.Throws<ArgumentNullException>(() => builder.Populate(null!));

        CatalogRegistry<TestCatalogEntry> target = new();
        builder.Populate(target);

        Assert.Equal(CustomCatalogId, target.CatalogId);
        Assert.Equal(A2UiProtocol.Version091, target.ProtocolVersion);
        Assert.True(target.TryGetEntry("Widget", out TestCatalogEntry? resolved));
        Assert.Same(entry, resolved);
        Assert.True(Assert.IsAssignableFrom<ICollection<string>>(target.RegisteredTypes).IsReadOnly);
    }

    [Fact]
    public void Register_WithCatalogId_CreatesSubCatalogAndResolvesEntry()
    {
        CatalogRegistry<TestCatalogEntry> root = new();
        TestCatalogEntry first = new("WidgetA", "a");
        TestCatalogEntry second = new("WidgetB", "b");

        root.Register(CustomCatalogId, first)
            .Register(CustomCatalogId, second);

        Assert.True(root.IsKnownCatalog(CustomCatalogId));
        Assert.True(root.TryResolveEntry(CustomCatalogId, null, "WidgetA", out TestCatalogEntry? resolvedA));
        Assert.Same(first, resolvedA);
        Assert.True(root.TryResolveEntry(CustomCatalogId, null, "WidgetB", out TestCatalogEntry? resolvedB));
        Assert.Same(second, resolvedB);

        Surface v10Surface = new("s-sub", CustomCatalogId) { Version = A2UiProtocolVersion.V10 };
        Assert.Same(first, root.ResolveEntry(v10Surface, CreateComponent("wa", "WidgetA", null)));
    }

    private static GenericComponent CreateComponent(string id, string componentType, string? catalogId)
    {
        return new GenericComponent
        {
            Id = id,
            ComponentType = componentType,
            CatalogId = catalogId,
        };
    }

    private sealed class TestCatalogEntry(string componentType, string tag) : ICatalogEntry
    {
        public string ComponentType { get; } = componentType;

        public string Tag { get; } = tag;
    }
}
