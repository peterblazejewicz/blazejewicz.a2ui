using System.Collections.Frozen;
using System.Text.Json;

namespace Blazejewicz.A2Ui.TestHelpers;

/// <summary>
/// Loads Basic Catalog v1 component names from the read-only upstream schema (<c>catalogs/basic/v1/catalog.json</c>).
/// </summary>
public static class BasicCatalogSchemaLoader
{
    private static readonly Lazy<LoadedSchema> s_schema = new(LoadSchema);

    /// <summary>Gets the absolute path to <c>catalogs/basic/v1/catalog.json</c>.</summary>
    public static string CatalogJsonPath => s_schema.Value.CatalogJsonPath;

    /// <summary>Gets the cached, ordinal-sorted Basic Catalog v1 component names.</summary>
    public static IReadOnlyList<string> ComponentNames => s_schema.Value.ComponentNames;

    /// <summary>Gets the cached ordinal set of Basic Catalog v1 component names.</summary>
    public static IReadOnlySet<string> ComponentNameSet => s_schema.Value.ComponentNameSet;

    private static LoadedSchema LoadSchema()
    {
        string repoRoot = FindRepoRoot();
        string catalogPath = Path.Combine(repoRoot, "catalogs", "basic", "v1", "catalog.json");
        if (!File.Exists(catalogPath))
        {
            throw new InvalidOperationException($"Could not locate Basic Catalog schema at '{catalogPath}'.");
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(catalogPath));
        if (!doc.RootElement.TryGetProperty("components", out JsonElement components)
            || components.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException($"Schema '{catalogPath}' is missing a 'components' JSON object.");
        }

        List<string> names = [];
        foreach (JsonProperty prop in components.EnumerateObject())
        {
            names.Add(prop.Name);
        }

        if (names.Count == 0)
        {
            throw new InvalidOperationException($"Schema '{catalogPath}' declares no components.");
        }

        names.Sort(StringComparer.Ordinal);
        FrozenSet<string> nameSet = names.ToFrozenSet(StringComparer.Ordinal);
        return new LoadedSchema(catalogPath, names.AsReadOnly(), nameSet);
    }

    internal static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing A2Ui.slnx.");
    }

    private sealed record LoadedSchema(
        string CatalogJsonPath,
        IReadOnlyList<string> ComponentNames,
        IReadOnlySet<string> ComponentNameSet
    );
}
