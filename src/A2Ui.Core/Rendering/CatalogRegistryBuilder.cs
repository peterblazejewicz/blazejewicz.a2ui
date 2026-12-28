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

    /// <summary>Register a catalog entry under a specific sub-catalog ID, creating or merging into that sub-catalog.</summary>
    /// <param name="catalogId">The catalog identifier for the sub-catalog.</param>
    /// <param name="entry">The catalog entry to register.</param>
    /// <param name="protocolVersion">Optional protocol version; defaults to <see cref="A2UiProtocol.Version10"/> for new sub-catalogs.</param>
    /// <returns>This builder instance for fluent chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown when <paramref name="protocolVersion"/> conflicts with an existing sub-catalog registration.</exception>
    /// <exception cref="ArgumentException">Thrown when <see cref="ICatalogEntry.ComponentType"/> is already registered in that sub-catalog.</exception>
    public CatalogRegistryBuilder<TEntry> Register(
        string catalogId,
        TEntry entry,
        string? protocolVersion = null
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(catalogId);
        ArgumentNullException.ThrowIfNull(entry);
        string effectiveVersion = protocolVersion ?? A2UiProtocol.Version10;
        CatalogRegistry<TEntry> existing = this.GetOrCreateSubCatalog(
            catalogId,
            effectiveVersion,
            enforceVersionMatch: protocolVersion is not null
        );
        existing.Register(entry);
        return this;
    }

    /// <summary>
    /// Register or additively merge a separate sub-catalog by catalog ID.
    /// Repeated calls with the same <paramref name="catalogId"/> merge entries into the existing sub-catalog,
    /// throwing on protocol-version mismatch or duplicate component type.
    /// </summary>
    /// <param name="catalogId">The catalog identifier for the sub-catalog.</param>
    /// <param name="catalog">The sub-catalog registry instance.</param>
    /// <param name="protocolVersion">Optional protocol version override; defaults to <paramref name="catalog"/>.<see cref="CatalogRegistry{TEntry}.ProtocolVersion"/>.</param>
    /// <returns>This builder instance for fluent chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the incoming protocol version conflicts with an existing sub-catalog registration.</exception>
    /// <exception cref="ArgumentException">Thrown when a component type is already registered in the target sub-catalog.</exception>
    public CatalogRegistryBuilder<TEntry> RegisterCatalog(
        string catalogId,
        CatalogRegistry<TEntry> catalog,
        string? protocolVersion = null
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(catalogId);
        ArgumentNullException.ThrowIfNull(catalog);
        string effectiveVersion = protocolVersion ?? catalog.ProtocolVersion;
        CatalogRegistry<TEntry> existing = this.GetOrCreateSubCatalog(
            catalogId,
            effectiveVersion,
            enforceVersionMatch: true
        );

        foreach (string componentType in catalog.RegisteredTypes)
        {
            if (existing.TryGetEntry(componentType, out _))
            {
                throw new ArgumentException(
                    $"Component type '{componentType}' is already registered in catalog '{catalogId}'.",
                    nameof(catalog)
                );
            }
        }

        foreach (string componentType in catalog.RegisteredTypes)
        {
            if (catalog.TryGetEntry(componentType, out TEntry? entry))
            {
                existing.Register(entry);
            }
        }

        return this;
    }

    /// <summary>Populates and freezes an existing <see cref="CatalogRegistry{TEntry}"/> instance with the configured entries and sub-catalogs.</summary>
    /// <param name="target">The registry instance to populate and freeze.</param>
    public void Populate(CatalogRegistry<TEntry> target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.CatalogId = this.CatalogId;
        target.ProtocolVersion = this.ProtocolVersion;

        foreach (TEntry entry in this._entries.Values)
        {
            target.Register(entry);
        }

        foreach ((string catalogId, CatalogRegistry<TEntry> subCatalog) in this._catalogs)
        {
            string version = this._catalogVersions[catalogId];
            CatalogRegistry<TEntry> snapshot = new(this._logger)
            {
                CatalogId = catalogId,
                ProtocolVersion = version,
            };
            foreach (string componentType in subCatalog.RegisteredTypes)
            {
                if (subCatalog.TryGetEntry(componentType, out TEntry? entry))
                {
                    snapshot.Register(entry);
                }
            }

            snapshot.Freeze();
            target.RegisterCatalog(catalogId, snapshot, version);
        }

        target.Freeze();
    }

    private CatalogRegistry<TEntry> GetOrCreateSubCatalog(
        string catalogId,
        string effectiveVersion,
        bool enforceVersionMatch
    )
    {
        if (!this._catalogs.TryGetValue(catalogId, out CatalogRegistry<TEntry>? existing))
        {
            existing = new CatalogRegistry<TEntry>(this._logger)
            {
                CatalogId = catalogId,
                ProtocolVersion = effectiveVersion,
            };
            this._catalogs[catalogId] = existing;
            this._catalogVersions[catalogId] = effectiveVersion;
        }
        else if (
            enforceVersionMatch
            && !string.Equals(this._catalogVersions[catalogId], effectiveVersion, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                $"Protocol version mismatch while merging catalog '{catalogId}': existing '{this._catalogVersions[catalogId]}' vs incoming '{effectiveVersion}'."
            );
        }

        return existing;
    }

    /// <summary>Builds a <see cref="CatalogRegistry{TEntry}"/> with an immediately frozen entry snapshot.</summary>
    /// <returns>The constructed and frozen catalog registry.</returns>
    public CatalogRegistry<TEntry> Build()
    {
        CatalogRegistry<TEntry> registry = new(this._logger);
        this.Populate(registry);
        return registry;
    }
}
