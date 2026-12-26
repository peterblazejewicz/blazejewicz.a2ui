using System.Diagnostics.CodeAnalysis;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.Blazor.Catalog;

/// <summary>
/// Catalog entry mapping an A2UI component type name to a strongly typed
/// <see cref="RenderFragment{TValue}"/> factory.
/// </summary>
public sealed class A2UiBlazorCatalogEntry : ICatalogEntry
{
    /// <summary>Initializes a new entry backed by a <see cref="RenderFragment{TValue}"/> delegate.</summary>
    /// <param name="componentType">The A2UI component type name.</param>
    /// <param name="render">The render fragment receiving the node's <see cref="A2UiComponentContext"/>.</param>
    public A2UiBlazorCatalogEntry(string componentType, RenderFragment<A2UiComponentContext> render)
    {
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        ArgumentNullException.ThrowIfNull(render);
        this.ComponentType = componentType;
        this.Render = render;
    }

    /// <inheritdoc />
    public string ComponentType { get; }

    /// <summary>Gets the render fragment producing the component markup for a given <see cref="A2UiComponentContext"/>.</summary>
    public RenderFragment<A2UiComponentContext> Render { get; }

    /// <summary>
    /// Creates an AOT-safe catalog entry for the Razor component type <typeparamref name="TComponent"/>
    /// without runtime reflection or <c>DynamicComponent</c>.
    /// </summary>
    /// <typeparam name="TComponent">The Razor component type implementing <see cref="IComponent"/> and <see cref="IA2UiComponent"/>.</typeparam>
    /// <param name="componentType">The A2UI component type name.</param>
    /// <returns>A new <see cref="A2UiBlazorCatalogEntry"/> instance.</returns>
    public static A2UiBlazorCatalogEntry ForComponent<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent
    >(string componentType)
        where TComponent : IComponent, IA2UiComponent =>
        new(
            componentType,
            static context => builder =>
            {
                builder.OpenComponent<TComponent>(0);
                builder.AddComponentParameter(1, nameof(IA2UiComponent.Context), context);
                builder.CloseComponent();
            }
        );
}
