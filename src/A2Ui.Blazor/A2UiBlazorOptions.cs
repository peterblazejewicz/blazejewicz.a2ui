using System.Diagnostics.CodeAnalysis;
using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Configuration and catalog extensibility options for <c>Blazejewicz.A2Ui.Blazor</c>.
/// </summary>
public sealed class A2UiBlazorOptions
{
    private readonly List<Action<CatalogRegistryBuilder<A2UiBlazorCatalogEntry>>> _catalogActions = [];

    /// <summary>
    /// Gets or sets the <see cref="MediaUrlPolicy"/> enforced by media and icon components.
    /// Defaults to <see cref="MediaUrlPolicy.Default"/>.
    /// </summary>
    public MediaUrlPolicy MediaUrlPolicy { get; set; } = MediaUrlPolicy.Default;

    /// <summary>
    /// Gets or sets an optional custom <see cref="IIconPathProvider"/> checked before built-in Basic Catalog SVG paths.
    /// </summary>
    public IIconPathProvider? IconPathProvider { get; set; }

    /// <summary>Registers a Blazor component type for the specified A2UI component type name.</summary>
    /// <typeparam name="TComponent">The Razor component type implementing <see cref="IA2UiComponent"/>.</typeparam>
    /// <param name="componentType">The A2UI component type name (for example <c>"MyWidget"</c>).</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiBlazorOptions Register<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        string componentType
    )
        where TComponent : IComponent, IA2UiComponent
    {
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        this._catalogActions.Add(b => b.Register(A2UiBlazorCatalogEntry.ForComponent<TComponent>(componentType)));
        return this;
    }

    /// <summary>Registers a lightweight <see cref="RenderFragment{TValue}"/> template for the specified A2UI component type name.</summary>
    /// <param name="componentType">The A2UI component type name.</param>
    /// <param name="template">The render fragment invoked with the node's <see cref="A2UiComponentContext"/>.</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiBlazorOptions Register(string componentType, RenderFragment<A2UiComponentContext> template)
    {
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        ArgumentNullException.ThrowIfNull(template);
        this._catalogActions.Add(b => b.Register(new A2UiBlazorCatalogEntry(componentType, template)));
        return this;
    }

    /// <summary>Registers or replaces a Blazor component type for an existing or new A2UI component type name.</summary>
    /// <typeparam name="TComponent">The Razor component type implementing <see cref="IA2UiComponent"/>.</typeparam>
    /// <param name="componentType">The A2UI component type name to register or override.</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiBlazorOptions RegisterOrReplace<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        string componentType
    )
        where TComponent : IComponent, IA2UiComponent
    {
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        this._catalogActions.Add(b => b.RegisterOrReplace(A2UiBlazorCatalogEntry.ForComponent<TComponent>(componentType)));
        return this;
    }

    /// <summary>Registers or replaces a <see cref="RenderFragment{TValue}"/> template for an existing or new A2UI component type name.</summary>
    /// <param name="componentType">The A2UI component type name to register or override.</param>
    /// <param name="template">The render fragment invoked with the node's <see cref="A2UiComponentContext"/>.</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiBlazorOptions RegisterOrReplace(string componentType, RenderFragment<A2UiComponentContext> template)
    {
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        ArgumentNullException.ThrowIfNull(template);
        this._catalogActions.Add(b => b.RegisterOrReplace(new A2UiBlazorCatalogEntry(componentType, template)));
        return this;
    }

    /// <summary>
    /// Registers or additively merges a separate sub-catalog under <paramref name="catalogId"/>.
    /// Repeated calls for the same <paramref name="catalogId"/> merge entries and throw on
    /// protocol-version mismatch or duplicate component type.
    /// </summary>
    /// <param name="catalogId">The catalog identifier URI or key.</param>
    /// <param name="configure">Callback populating the sub-catalog builder.</param>
    /// <param name="protocolVersion">Protocol version associated with the sub-catalog (default: <c>"1.0"</c>).</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiBlazorOptions RegisterCatalog(
        string catalogId,
        Action<CatalogRegistryBuilder<A2UiBlazorCatalogEntry>> configure,
        string protocolVersion = A2UiProtocol.Version10
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(catalogId);
        ArgumentNullException.ThrowIfNull(configure);
        this._catalogActions.Add(b =>
        {
            CatalogRegistryBuilder<A2UiBlazorCatalogEntry> subBuilder = new()
            {
                CatalogId = catalogId,
                ProtocolVersion = protocolVersion,
            };
            configure(subBuilder);
            b.RegisterCatalog(catalogId, subBuilder.Build(), protocolVersion);
        });
        return this;
    }

    /// <summary>Applies all configured registrations and overrides to <paramref name="builder"/>.</summary>
    /// <param name="builder">The target catalog builder.</param>
    public void ApplyTo(CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        foreach (Action<CatalogRegistryBuilder<A2UiBlazorCatalogEntry>> action in this._catalogActions)
        {
            action(builder);
        }
    }
}
