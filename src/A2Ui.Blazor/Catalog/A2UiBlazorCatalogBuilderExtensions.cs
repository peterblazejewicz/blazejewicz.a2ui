using System.Diagnostics.CodeAnalysis;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.Blazor.Catalog;

/// <summary>
/// Convenience extensions bringing <see cref="A2UiBlazorOptions"/> registration ergonomics to
/// sub-catalog <see cref="CatalogRegistryBuilder{TEntry}"/> callbacks.
/// </summary>
public static class A2UiBlazorCatalogBuilderExtensions
{
    /// <summary>
    /// Registers a Blazor component type for <paramref name="componentType"/> without runtime reflection.
    /// Throws if <paramref name="componentType"/> is already registered in this builder.
    /// </summary>
    public static CatalogRegistryBuilder<A2UiBlazorCatalogEntry> Register<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent
    >(this CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder, string componentType)
        where TComponent : IComponent, IA2UiComponent
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        return builder.Register(A2UiBlazorCatalogEntry.ForComponent<TComponent>(componentType));
    }

    /// <summary>
    /// Registers or replaces a Blazor component type for <paramref name="componentType"/> without runtime reflection.
    /// </summary>
    public static CatalogRegistryBuilder<A2UiBlazorCatalogEntry> RegisterOrReplace<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent
    >(this CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder, string componentType)
        where TComponent : IComponent, IA2UiComponent
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        return builder.RegisterOrReplace(A2UiBlazorCatalogEntry.ForComponent<TComponent>(componentType));
    }

    /// <summary>
    /// Registers a <see cref="RenderFragment{TValue}"/> factory for <paramref name="componentType"/>.
    /// Throws if <paramref name="componentType"/> is already registered in this builder.
    /// </summary>
    public static CatalogRegistryBuilder<A2UiBlazorCatalogEntry> Register(
        this CatalogRegistryBuilder<A2UiBlazorCatalogEntry> builder,
        string componentType,
        RenderFragment<A2UiComponentContext> render
    )
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        ArgumentNullException.ThrowIfNull(render);
        return builder.Register(new A2UiBlazorCatalogEntry(componentType, render));
    }
}
