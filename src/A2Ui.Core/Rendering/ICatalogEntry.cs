namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Renderer-neutral contract for a single A2UI component type registered in a <see cref="CatalogRegistry{TEntry}"/>.
/// </summary>
public interface ICatalogEntry
{
    /// <summary>
    /// A2UI component type string, for example <c>"Text"</c>, <c>"Button"</c>, or <c>"Column"</c>.
    /// Must exactly match the value in <see cref="Components.A2UiComponent.Component"/>.
    /// </summary>
    string ComponentType { get; }
}

/// <summary>
/// Generic renderer-specific catalog entry contract parameterized by the UI node type.
/// </summary>
/// <typeparam name="TNode">The UI node type produced by the renderer (for example, a control or render fragment).</typeparam>
public interface ICatalogEntry<TNode> : ICatalogEntry
{
}
