using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Fluent builder for constructing a <see cref="CatalogRegistry{TEntry}"/> with an immediately frozen entry snapshot.
/// </summary>
/// <typeparam name="TEntry">The renderer-specific catalog entry type.</typeparam>
/// <param name="logger">Optional logger passed to the constructed registry.</param>
public sealed class CatalogRegistryBuilder<TEntry>(ILogger? logger = null)
    where TEntry : class, ICatalogEntry
{
    private readonly Dictionary<string, TEntry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CatalogRegistry<TEntry>> _catalogs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _catalogVersions = new(StringComparer.Ordinal);
    private readonly ILogger? _logger = logger;

    /// <summary>Identifier for the resulting catalog (default: Basic Catalog v1.0).</summary>
    public string CatalogId { get; set; } = A2UiProtocol.BasicCatalogIdV10;

    /// <summary>Protocol specification version for the resulting catalog (default: <c>"1.0"</c>).</summary>
    public string ProtocolVersion { get; set; } = A2UiProtocol.Version10;

    /// <summary>Register a catalog entry. Throws if <see cref="ICatalogEntry.ComponentType"/> is already registered.</summary>
    /// <param name="entry">The catalog entry to register.</param>
    /// <returns>This builder instance for fluent chaining.</returns>
    public CatalogRegistryBuilder<TEntry> Register(TEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        this._entries.Add(entry.ComponentType, entry);
        return this;
    }

    /// <summary>Register a catalog entry, overwriting any existing entry with the same <see cref="ICatalogEntry.ComponentType"/>.</summary>
    /// <param name="entry">The catalog entry to register or replace.</param>
    /// <returns>This builder instance for fluent chaining.</returns>
    public CatalogRegistryBuilder<TEntry> RegisterOrReplace(TEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        this._entries[entry.ComponentType] = entry;
        return this;
    }

    /// <summary>Register a separate sub-catalog by catalog ID.</summary>
    /// <param name="catalogId">The catalog identifier for the sub-catalog.</param>
    /// <param name="catalog">The sub-catalog registry instance.</param>
    /// <param name="protocolVersion">Optional protocol version override; defaults to <paramref name="catalog"/>.<see cref="CatalogRegistry{TEntry}.ProtocolVersion"/>.</param>
    /// <returns>This builder instance for fluent chaining.</returns>
    public CatalogRegistryBuilder<TEntry> RegisterCatalog(
        string catalogId,
        CatalogRegistry<TEntry> catalog,
        string? protocolVersion = null
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(catalogId);
        ArgumentNullException.ThrowIfNull(catalog);
        this._catalogs[catalogId] = catalog;
        this._catalogVersions[catalogId] = protocolVersion ?? catalog.ProtocolVersion;
        return this;
    }

    /// <summary>Builds a <see cref="CatalogRegistry{TEntry}"/> with an immediately frozen entry snapshot.</summary>
    /// <returns>The constructed and frozen catalog registry.</returns>
    public CatalogRegistry<TEntry> Build()
    {
        CatalogRegistry<TEntry> registry = new(this._logger)
        {
            CatalogId = this.CatalogId,
            ProtocolVersion = this.ProtocolVersion,
        };

        foreach (TEntry entry in this._entries.Values)
        {
            registry.Register(entry);
        }

        foreach ((string catalogId, CatalogRegistry<TEntry> subCatalog) in this._catalogs)
        {
            registry.RegisterCatalog(catalogId, subCatalog, this._catalogVersions[catalogId]);
        }

        registry.Freeze();
        return registry;
    }
}
