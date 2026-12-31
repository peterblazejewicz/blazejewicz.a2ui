using System.Text.Json;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Validation;

namespace Blazejewicz.A2Ui.Core.Surfaces;

/// <summary>
/// Represents a live A2UI surface with its component tree and data model.
/// </summary>
/// <remarks>
/// <see cref="Surface"/> is not thread-safe. In UI hosts, all component and <see cref="DataModel"/> mutations
/// and reads must be serialized onto the owning host/UI thread (for example, Avalonia <c>Dispatcher.UIThread</c>
/// or Blazor <c>InvokeAsync</c>), while off-thread parsing and validation can use
/// <see cref="SurfaceManager.Parse(string)"/>.
/// </remarks>
/// <param name="surfaceId">Unique identifier for this surface.</param>
/// <param name="catalogId">Optional catalog identifier defining the default component set.</param>
public sealed class Surface(string surfaceId, string? catalogId = null)
{
    /// <summary>Unique identifier for this surface.</summary>
    public string SurfaceId { get; } = surfaceId;

    /// <summary>Catalog identifier defining the default allowed component set for this surface.</summary>
    public string? CatalogId { get; } = catalogId;

    private A2UiProtocolVersion? _version;

    /// <summary>Protocol specification version of this surface.</summary>
    public A2UiProtocolVersion Version
    {
        get => this._version ?? SurfaceVersionExtensions.InferVersion(this);
        internal set => this._version = value;
    }

    /// <summary>Default catalog ID for this surface (alias for <see cref="CatalogId"/>).</summary>
    public string? DefaultCatalogId => this.CatalogId;

    /// <summary>Optional list of all catalog IDs supported on this surface for multi-catalog resolution.</summary>
    public IReadOnlyList<string>? SupportedCatalogIds { get; internal set; }

    /// <summary>Optional component composition constraints defined by the catalog.</summary>
    public IReadOnlyDictionary<string, CatalogComponentConstraint>? ComponentConstraints
    {
        get;
        internal set
        {
            field = value;
            this._parentIdsByChildId = null;
        }
    }

    /// <summary>Raised when components or the data model mutate on this surface via <see cref="SurfaceManager"/>.</summary>
    public event EventHandler? Changed;

    /// <summary>Raises <see cref="Changed"/> after state mutations.</summary>
    internal void NotifyChanged() => this.Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>Optional surface-level metadata.</summary>
    public ExtensionMetadata? Metadata { get; internal set; }

    /// <summary>Per-surface data model store for two-way binding.</summary>
    public DataModel DataModel { get; } = new();

    /// <summary>Optional theme configuration from the createSurface message.</summary>
    public JsonElement? Theme { get; internal set; }

    /// <summary>Whether the client should send data model state back to the server.</summary>
    public bool SendDataModel { get; internal set; }

    private readonly Dictionary<string, A2UiComponent> _components = [];

    // The IDs of the components that reference each child ID. Null until the surface has passed a full validation
    // against the current constraints. References that a component has dropped are kept: they can only make
    // KeepsValidComposition return false, which leads to a full validation.
    private Dictionary<string, HashSet<string>>? _parentIdsByChildId;

    /// <summary>Read-only view of the component tree keyed by component ID.</summary>
    public IReadOnlyDictionary<string, A2UiComponent> Components => this._components;

    /// <summary>
    /// Adds or replaces components in the surface's component tree. If <see cref="ComponentConstraints"/> are set,
    /// the resulting tree must satisfy them.
    /// </summary>
    /// <param name="components">Components to upsert.</param>
    internal void UpdateComponents(IReadOnlyList<A2UiComponent> components)
    {
        foreach (var c in components)
        {
            this._components[c.Id] = c;
        }

        if (this.ComponentConstraints?.Count > 0)
        {
            this.IndexParents(components);
        }
    }

    private void IndexParents(IEnumerable<A2UiComponent> parents)
    {
        if (this._parentIdsByChildId is null)
        {
            this._parentIdsByChildId = [];
            parents = this._components.Values;
        }

        foreach (var parent in parents)
        {
            foreach (var edge in CompositionValidator.ExtractChildEdges(parent))
            {
                if (!this._parentIdsByChildId.TryGetValue(edge.ChildId, out var parentIds))
                {
                    this._parentIdsByChildId[edge.ChildId] = parentIds = [];
                }

                parentIds.Add(parent.Id);
            }
        }
    }

    /// <summary>
    /// Whether the surface is known to still satisfy <see cref="ComponentConstraints"/> after
    /// <paramref name="components"/> are applied. Checks only the edges that they affect, so the cost does not depend
    /// on the size of the surface. <see langword="false"/> means that only a full validation can tell.
    /// </summary>
    /// <param name="components">Components to upsert, with distinct IDs.</param>
    internal bool KeepsValidComposition(IReadOnlyList<A2UiComponent> components)
    {
        if (this._parentIdsByChildId is null)
        {
            return false;
        }

        var constraints = this.ComponentConstraints!;
        var updated = components.ToDictionary(static c => c.Id);
        foreach (var c in components)
        {
            if (c.Id == "root" && !CompositionValidator.IsAllowed("Surface", c.Component, constraints))
            {
                return false;
            }

            foreach (var edge in CompositionValidator.ExtractChildEdges(c))
            {
                var child = updated.GetValueOrDefault(edge.ChildId) ?? this._components.GetValueOrDefault(edge.ChildId);
                if (child is not null && !CompositionValidator.IsAllowed(c.Component, child.Component, constraints))
                {
                    return false;
                }
            }

            foreach (string parentId in this._parentIdsByChildId.GetValueOrDefault(c.Id) ?? [])
            {
                if (!CompositionValidator.IsAllowed(this._components[parentId].Component, c.Component, constraints))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Gets the root components of the surface: prefers the component with <c>id == "root"</c>,
    /// otherwise components not referenced as children by any other component, or components with a <see langword="null"/> <see cref="A2UiComponent.Parent"/>.
    /// </summary>
    public IEnumerable<A2UiComponent> GetRootComponents()
    {
        if (this._components.TryGetValue("root", out var rootComp))
        {
            return [rootComp];
        }

        var childIds = new HashSet<string>();
        foreach (var c in this._components.Values)
        {
            if (c.Child is not null)
            {
                childIds.Add(c.Child);
            }

            if (c.Children?.Ids is { } ids)
            {
                foreach (var id in ids)
                {
                    childIds.Add(id);
                }
            }

            if (c.Children?.Template is { } tmpl)
            {
                childIds.Add(tmpl.ComponentId);
            }

            foreach (AdditionalChildReference additional in c.EnumerateAdditionalChildIds())
            {
                childIds.Add(additional.ChildId);
            }
        }

        var roots = this._components.Values.Where(c => !childIds.Contains(c.Id)).ToList();
        if (roots.Count > 0)
        {
            return roots;
        }

        return this._components.Values.Where(c => c.Parent is null);
    }
}
