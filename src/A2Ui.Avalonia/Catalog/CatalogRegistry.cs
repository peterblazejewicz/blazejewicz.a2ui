using Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia.Catalog;

/// <summary>
/// Registry of A2UI type → control factory mappings.
/// Supports single and multi-catalog resolution across v0.9, v0.9.1, and v1.0.
/// </summary>
/// <param name="logger">Optional logger for registration and lookup diagnostics.</param>
public sealed class CatalogRegistry(ILogger<CatalogRegistry>? logger = null)
    : Core.Rendering.CatalogRegistry<ICatalogEntry>(logger)
{
    /// <summary>Register a catalog entry. Throws if already registered.</summary>
    /// <param name="entry">The catalog entry to register.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public new CatalogRegistry Register(ICatalogEntry entry)
    {
        base.Register(entry);
        return this;
    }

    /// <summary>Register a catalog entry, overwriting any existing entry with the same component type.</summary>
    /// <param name="entry">The catalog entry to register or replace.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public new CatalogRegistry RegisterOrReplace(ICatalogEntry entry)
    {
        base.RegisterOrReplace(entry);
        return this;
    }

    /// <summary>Register a simple factory function without implementing <see cref="ICatalogEntry"/>.</summary>
    /// <param name="componentType">The A2UI component type string.</param>
    /// <param name="factory">Factory delegate creating an Avalonia control for the component.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public CatalogRegistry Register(
        string componentType,
        Func<A2UiComponent, DataModel, IRenderContext, Control> factory
    )
    {
        return this.Register(new DelegateCatalogEntry(componentType, factory));
    }

    /// <summary>Register a separate sub-catalog by catalog ID.</summary>
    /// <param name="catalogId">The catalog identifier for the sub-catalog.</param>
    /// <param name="catalog">The sub-catalog registry instance.</param>
    /// <param name="protocolVersion">Optional protocol version override; defaults to <paramref name="catalog"/>'s protocol version.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public CatalogRegistry RegisterCatalog(
        string catalogId,
        CatalogRegistry catalog,
        string? protocolVersion = null
    )
    {
        base.RegisterCatalog(catalogId, catalog, protocolVersion);
        return this;
    }

    /// <summary>Register a catalog entry under a specific catalog ID.</summary>
    /// <param name="catalogId">The catalog identifier for the sub-catalog.</param>
    /// <param name="entry">The catalog entry to register.</param>
    /// <returns>This registry instance for fluent chaining.</returns>
    public new CatalogRegistry Register(string catalogId, ICatalogEntry entry)
    {
        base.Register(catalogId, entry);
        return this;
    }

    /// <summary>
    /// Builds the default catalog with all 18 Basic Catalog component types.
    /// </summary>
    /// <param name="loggerFactory">Optional logger factory for catalog and entry diagnostics.</param>
    /// <param name="options">Optional Avalonia renderer options.</param>
    /// <param name="httpClient">Optional HTTP client used by media catalog entries.</param>
    /// <returns>A frozen default <see cref="CatalogRegistry"/> instance.</returns>
    public static CatalogRegistry CreateDefault(
        ILoggerFactory? loggerFactory = null,
        A2UiAvaloniaOptions? options = null,
        HttpClient? httpClient = null
    )
    {
        return new CatalogRegistryBuilder(loggerFactory?.CreateLogger<CatalogRegistry>())
            // Display
            .Register(new TextCatalogEntry())
            .Register(new ImageCatalogEntry(loggerFactory?.CreateLogger<ImageCatalogEntry>(), httpClient, options))
            .Register(new IconCatalogEntry())
            .Register(new VideoCatalogEntry(options))
            .Register(new AudioPlayerCatalogEntry(options))
            .Register(new DividerCatalogEntry())
            // Layout
            .Register(new RowCatalogEntry())
            .Register(new ColumnCatalogEntry())
            .Register(new ListCatalogEntry())
            .Register(new CardCatalogEntry())
            .Register(new TabsCatalogEntry())
            .Register(new ModalCatalogEntry())
            // Interactive
            .Register(new ButtonCatalogEntry())
            .Register(new TextFieldCatalogEntry())
            .Register(new CheckBoxCatalogEntry())
            .Register(new ChoicePickerCatalogEntry())
            .Register(new DateTimeInputCatalogEntry())
            .Register(new SliderCatalogEntry())
            .Build();
    }
}

/// <summary>
/// Fluent builder for constructing a <see cref="CatalogRegistry"/> with an immediately frozen entry snapshot.
/// </summary>
public sealed class CatalogRegistryBuilder(ILogger<CatalogRegistry>? logger = null)
{
    private readonly Dictionary<string, ICatalogEntry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CatalogRegistry> _catalogs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _catalogVersions = new(StringComparer.Ordinal);
    private readonly ILogger<CatalogRegistry>? _logger = logger;

    /// <summary>Identifier for the resulting catalog (default: Basic Catalog v1.0).</summary>
    public string CatalogId { get; set; } = A2UiProtocol.BasicCatalogIdV10;

    /// <summary>Protocol specification version for the resulting catalog (default: "1.0").</summary>
    public string ProtocolVersion { get; set; } = A2UiProtocol.Version10;

    /// <summary>Register a catalog entry. Throws if already registered.</summary>
    public CatalogRegistryBuilder Register(ICatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        this._entries.Add(entry.ComponentType, entry);
        return this;
    }

    /// <summary>Register a simple factory function without implementing <see cref="ICatalogEntry"/>.</summary>
    public CatalogRegistryBuilder Register(
        string componentType,
        Func<A2UiComponent, DataModel, IRenderContext, Control?> factory
    )
    {
        ArgumentNullException.ThrowIfNull(factory);
        return this.Register(
            new DelegateCatalogEntry(
                componentType,
                (component, dataModel, context) =>
                    factory(component, dataModel, context)
                    ?? throw new InvalidOperationException(
                        $"Factory for component type '{componentType}' returned null."
                    )
            )
        );
    }

    /// <summary>Register a separate sub-catalog by catalog ID.</summary>
    public CatalogRegistryBuilder RegisterCatalog(
        string catalogId,
        CatalogRegistry catalog,
        string? protocolVersion = null
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);
        this._catalogs[catalogId] = catalog;
        this._catalogVersions[catalogId] = protocolVersion ?? catalog.ProtocolVersion;
        return this;
    }

    /// <summary>Builds a <see cref="CatalogRegistry"/> with an immediately frozen entry snapshot.</summary>
    public CatalogRegistry Build()
    {
        var registry = new CatalogRegistry(this._logger)
        {
            CatalogId = this.CatalogId,
            ProtocolVersion = this.ProtocolVersion,
        };

        foreach (var entry in this._entries.Values)
        {
            registry.Register(entry);
        }

        foreach (var (catalogId, subCatalog) in this._catalogs)
        {
            registry.RegisterCatalog(catalogId, subCatalog, this._catalogVersions[catalogId]);
        }

        registry.Freeze();
        return registry;
    }
}

internal sealed class DelegateCatalogEntry(
    string componentType,
    Func<A2UiComponent, DataModel, IRenderContext, Control> factory
) : ICatalogEntry
{
    public string ComponentType => componentType;

    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context) =>
        factory(component, dataModel, context);

    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context) => false;
}
