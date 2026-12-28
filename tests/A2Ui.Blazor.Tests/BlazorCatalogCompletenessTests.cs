using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.TestHelpers;
using Xunit;

namespace Blazejewicz.A2Ui.Blazor.Tests;

/// <summary>
/// Verifies that the default Blazor catalog matches the Basic Catalog v1 schema component set.
/// </summary>
public sealed class BlazorCatalogCompletenessTests
{
    [Fact]
    public void CreateDefault_RegisteredTypes_MatchBasicCatalogSchema()
    {
        CatalogRegistry<A2UiBlazorCatalogEntry> catalog = A2UiBlazorCatalog.CreateDefault();
        IReadOnlyList<string> expected = BasicCatalogSchemaLoader.ComponentNames;
        string[] actual = [.. catalog.RegisteredTypes.Order(StringComparer.Ordinal)];

        Assert.Equal(expected.Count, catalog.RegisteredTypes.Count);
        Assert.Equal(expected, actual, StringComparer.Ordinal);
        Assert.All(
            expected,
            componentType => Assert.True(
                catalog.TryGetEntry(componentType, out _),
                $"Expected default Blazor catalog to resolve component type '{componentType}'."
            )
        );
    }
}
