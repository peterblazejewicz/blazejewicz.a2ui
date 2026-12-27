using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Renderer-neutral registry of A2UI component type to catalog entry mappings.
/// Supports single and multi-catalog resolution across v0.9, v0.9.1, and v1.0.
/// </summary>
/// <typeparam name="TEntry">The renderer-specific catalog entry type.</typeparam>
/// <param name="logger">Optional logger for registration and lookup diagnostics.</param>
public class CatalogRegistry<TEntry>(ILogger? logger = null)
    where TEntry : class, ICatalogEntry
{
    private readonly Dictionary<string, TEntry> _entries = new(StringComparer.Ordinal);
    private FrozenDictionary<string, TEntry>? _frozenEntries;
    private readonly Dictionary<string, CatalogRegistry<TEntry>> _catalogs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _catalogVersions = new(StringComparer.Ordinal);
    /// <summary>Logger used for catalog registration and lookup diagnostics.</summary>
    protected ILogger Logger { get; } = logger ?? NullLogger.Instance;

    private FrozenDictionary<string, TEntry> EntriesSnapshot =>
        this._frozenEntries ??= this._entries.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Identifier for this catalog (default: Basic Catalog v1.0).</summary>
    public string CatalogId { get; set; } = A2UiProtocol.BasicCatalogIdV10;

    /// <summary>Protocol specification version for this catalog (default: <c>"1.0"</c>).</summary>
    public string ProtocolVersion { get; set; } = A2UiProtocol.Version10;

    /// <summary>Gets the set of registered component type strings in the primary catalog.</summary>
    public IReadOnlyCollection<string> RegisteredTypes => this.EntriesSnapshot.Keys;

    /// <summary>
    /// Gets the collection of explicitly registered catalog identifiers (primary <see cref="CatalogId"/> plus any sub-catalogs).
    /// </summary>
    public IReadOnlyCollection<string> RegisteredCatalogIds
    {
        get
        {
            if (this._catalogs.Count == 0)
            {
                return [this.CatalogId];
            }

            var ids = new HashSet<string>(StringComparer.Ordinal) { this.CatalogId };
            foreach (string key in this._catalogs.Keys)
            {
                ids.Add(key);
            }

            return [.. ids];
        }
    }

    /// <summary>Materializes an immutable frozen snapshot of the current primary catalog entries.</summary>
    public void Freeze() =>
        this._frozenEntries ??= this._entries.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Register a catalog entry. Throws if <see cref="ICatalogEntry.ComponentType"/> is already registered.</summary>
    /// <param name="entry">The catalog entry to register.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public CatalogRegistry<TEntry> Register(TEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        this._entries.Add(entry.ComponentType, entry);
        this._frozenEntries = null;
        CatalogRegistryLog.CatalogEntryRegistered(this.Logger, entry.ComponentType, entry.GetType().Name);
        return this;
    }

    /// <summary>Register a catalog entry, overwriting any existing entry with the same <see cref="ICatalogEntry.ComponentType"/>.</summary>
    /// <param name="entry">The catalog entry to register or replace.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public CatalogRegistry<TEntry> RegisterOrReplace(TEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        this._entries[entry.ComponentType] = entry;
        this._frozenEntries = null;
        CatalogRegistryLog.CatalogEntryRegistered(this.Logger, entry.ComponentType, entry.GetType().Name);
        return this;
    }

    /// <summary>Register a separate sub-catalog by catalog ID.</summary>
    /// <param name="catalogId">The catalog identifier for the sub-catalog.</param>
    /// <param name="catalog">The sub-catalog registry instance.</param>
    /// <param name="protocolVersion">Optional protocol version override; defaults to <paramref name="catalog"/>.<see cref="ProtocolVersion"/>.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public CatalogRegistry<TEntry> RegisterCatalog(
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

    /// <summary>Register a catalog entry under a specific catalog ID, creating the sub-catalog if needed.</summary>
    /// <param name="catalogId">The catalog identifier for the sub-catalog.</param>
    /// <param name="entry">The catalog entry to register.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public CatalogRegistry<TEntry> Register(string catalogId, TEntry entry)
    {
        ArgumentException.ThrowIfNullOrEmpty(catalogId);
        ArgumentNullException.ThrowIfNull(entry);
        if (!this._catalogs.TryGetValue(catalogId, out CatalogRegistry<TEntry>? subCatalog))
        {
            subCatalog = new CatalogRegistry<TEntry>(this.Logger) { CatalogId = catalogId };
            this._catalogs[catalogId] = subCatalog;
            this._catalogVersions[catalogId] = A2UiProtocol.Version10;
        }

        subCatalog.Register(entry);
        return this;
    }

    /// <summary>Looks up a catalog entry by component type string in the primary catalog.</summary>
    /// <param name="componentType">The A2UI component type name.</param>
    /// <param name="entry">When this method returns <see langword="true"/>, the matching catalog entry; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if a matching entry was found; otherwise, <see langword="false"/>.</returns>
    public bool TryGetEntry(string componentType, [NotNullWhen(true)] out TEntry? entry)
    {
        FrozenDictionary<string, TEntry> entries = this.EntriesSnapshot;
        if (entries.TryGetValue(componentType, out entry))
        {
            return true;
        }

        CatalogRegistryLog.CatalogLookupMiss(this.Logger, componentType, string.Join(",", entries.Keys));
        entry = null;
        return false;
    }

    /// <summary>
    /// Checks whether a catalog ID is known (either built-in or explicitly registered).
    /// </summary>
    /// <param name="catalogId">The catalog identifier to check.</param>
    /// <returns><see langword="true"/> if the catalog ID is empty, built-in, matches <see cref="CatalogId"/>, or is registered as a sub-catalog.</returns>
    public bool IsKnownCatalog(string? catalogId)
    {
        if (string.IsNullOrEmpty(catalogId))
        {
            return true;
        }

        return this._catalogs.ContainsKey(catalogId)
            || SurfaceEvaluationSession.IsBuiltInCatalog(catalogId)
            || catalogId == this.CatalogId;
    }

    /// <summary>
    /// Resolves a catalog entry per v1.0 multi-catalog resolution rules:
    /// explicit component catalogId first, then surface default catalogId, falling back to primary entries.
    /// </summary>
    /// <param name="componentCatalogId">Optional catalog ID declared on the component.</param>
    /// <param name="surfaceDefaultCatalogId">Optional default catalog ID declared on the surface.</param>
    /// <param name="componentType">The A2UI component type name.</param>
    /// <param name="entry">When this method returns <see langword="true"/>, the resolved catalog entry; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if a matching entry was resolved; otherwise, <see langword="false"/>.</returns>
    public bool TryResolveEntry(
        string? componentCatalogId,
        string? surfaceDefaultCatalogId,
        string componentType,
        [NotNullWhen(true)] out TEntry? entry
    )
    {
        string? catId = !string.IsNullOrEmpty(componentCatalogId) ? componentCatalogId : surfaceDefaultCatalogId;

        if (!string.IsNullOrEmpty(catId))
        {
            if (
                this._catalogs.TryGetValue(catId, out CatalogRegistry<TEntry>? subCatalog)
                && subCatalog.TryGetEntry(componentType, out entry)
            )
            {
                return true;
            }

            if (SurfaceEvaluationSession.IsBuiltInCatalog(catId) || catId == this.CatalogId)
            {
                return this.TryGetEntry(componentType, out entry);
            }

            // If no sub-catalogs have been explicitly registered, allow fallback to primary entries
            if (this._catalogs.Count == 0)
            {
                return this.TryGetEntry(componentType, out entry);
            }

            // Unknown catalog ID must NOT fall back to primary entries when sub-catalogs are registered
            entry = null;
            return false;
        }

        return this.TryGetEntry(componentType, out entry);
    }

    /// <summary>
    /// Resolves a catalog entry for a component on a surface and returns either the resolved entry
    /// or the validation error message explaining why resolution failed.
    /// </summary>
    /// <param name="surface">The surface hosting the component.</param>
    /// <param name="component">The component to resolve.</param>
    /// <returns>A tuple containing the resolved entry or an error message.</returns>
    public (TEntry? Entry, string? ErrorMessage) ResolveEntryCore(Surface surface, A2UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(component);

        string? catId = !string.IsNullOrEmpty(component.CatalogId) ? component.CatalogId : surface.CatalogId;

        if (
            surface.SupportedCatalogIds is not null
            && !string.IsNullOrEmpty(catId)
            && !surface.SupportedCatalogIds.Contains(catId)
        )
        {
            return (null, $"Catalog '{catId}' is not supported by surface '{surface.SurfaceId}'.");
        }

        bool isV10 = surface.Version == A2UiProtocolVersion.V10;
        if (isV10)
        {
            if (string.IsNullOrEmpty(catId))
            {
                return (
                    null,
                    $"Component '{component.Id}' does not specify a catalogId and surface '{surface.SurfaceId}' has no default catalogId."
                );
            }

            if (this._catalogVersions.TryGetValue(catId, out string? ver) && ver != A2UiProtocol.Version10)
            {
                return (
                    null,
                    $"Protocol version mismatch: cannot mix catalog '{catId}' ({ver}) with surface version {A2UiProtocol.Version10}."
                );
            }

            if (this._catalogs.TryGetValue(catId, out CatalogRegistry<TEntry>? subCatalog))
            {
                if (subCatalog.TryGetEntry(component.Component, out TEntry? entry))
                {
                    return (entry, null);
                }

                return (null, $"Component type '{component.Component}' was not found in catalog '{catId}'.");
            }

            if (SurfaceEvaluationSession.IsBuiltInCatalog(catId) || catId == this.CatalogId)
            {
                if (this.TryGetEntry(component.Component, out TEntry? entry))
                {
                    return (entry, null);
                }

                return (null, $"Component type '{component.Component}' was not found in catalog '{catId}'.");
            }

            return (null, $"Catalog '{catId}' is not supported by surface '{surface.SurfaceId}'.");
        }

        if (
            this.TryResolveEntry(
                component.CatalogId,
                surface.DefaultCatalogId,
                component.Component,
                out TEntry? legacyEntry
            )
        )
        {
            return (legacyEntry, null);
        }

        return (null, $"Component type '{component.Component}' was not found in catalog '{catId ?? "(default)"}'.");
    }

    /// <summary>
    /// Resolves a catalog entry for a component on a surface, strictly validating
    /// catalog support and protocol version matching per v1.0 rules.
    /// </summary>
    /// <param name="surface">The surface hosting the component.</param>
    /// <param name="component">The component to resolve.</param>
    /// <param name="entry">When this method returns <see langword="true"/>, the resolved catalog entry; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if resolution succeeded; otherwise, <see langword="false"/>.</returns>
    public bool TryResolveEntry(
        Surface surface,
        A2UiComponent component,
        [NotNullWhen(true)] out TEntry? entry
    )
    {
        (entry, _) = this.ResolveEntryCore(surface, component);
        return entry is not null;
    }

    /// <summary>
    /// Resolves a catalog entry for a component on a surface, strictly validating
    /// catalog support and protocol version matching per v1.0 rules.
    /// </summary>
    /// <param name="surface">The surface hosting the component.</param>
    /// <param name="component">The component to resolve.</param>
    /// <returns>The resolved catalog entry.</returns>
    /// <exception cref="A2UiCatalogException">Thrown when catalog resolution or version constraints fail.</exception>
    public TEntry ResolveEntry(Surface surface, A2UiComponent component)
    {
        (TEntry? entry, string? errorMessage) = this.ResolveEntryCore(surface, component);
        if (entry is not null)
        {
            return entry;
        }

        throw new A2UiCatalogException(errorMessage ?? $"Component type '{component.Component}' could not be resolved.");
    }
}

internal static partial class CatalogRegistryLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Debug,
        Message = "Catalog entry registered: {ComponentType} → {EntryTypeName}"
    )]
    public static partial void CatalogEntryRegistered(ILogger logger, string componentType, string entryTypeName);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Catalog lookup miss for component type '{ComponentType}'. Known types: [{KnownTypes}]"
    )]
    public static partial void CatalogLookupMiss(ILogger logger, string componentType, string knownTypes);
}
