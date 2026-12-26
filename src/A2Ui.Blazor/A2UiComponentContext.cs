using System.Text.Json;
using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Per-node rendering context passed to every Blazor A2UI catalog component and template fragment.
/// </summary>
public sealed class A2UiComponentContext
{
    /// <summary>Gets the active A2UI surface.</summary>
    public required Surface Surface { get; init; }

    /// <summary>Gets the component model currently being rendered.</summary>
    public required A2UiComponent Component { get; init; }

    /// <summary>Gets the deterministic scoped identifier stamped as <c>data-a2ui-id</c>.</summary>
    public required string ScopedComponentId { get; init; }

    /// <summary>Gets the zero-based collection index when rendered inside a template list, or <see langword="null"/>.</summary>
    public int? CollectionIndex { get; init; }

    /// <summary>Gets the optional absolute RFC 6901 base pointer for relative bindings within a template item.</summary>
    public string? ScopePath { get; init; }

    /// <summary>Gets the optional template index prefix (for example <c>"0"</c> or <c>"0.2"</c> for nested lists).</summary>
    public string? ScopePrefix { get; init; }

    /// <summary>Gets the scoped <see cref="SurfaceEvaluationSession"/> backing expression evaluation and action dispatch.</summary>
    public required SurfaceEvaluationSession EvaluationSession { get; init; }

    /// <summary>Gets the frozen Blazor component catalog registry.</summary>
    public required CatalogRegistry<A2UiBlazorCatalogEntry> Catalog { get; init; }

    /// <summary>Gets the optional surface state tracker for path-scoped invalidation and local write-back notification.</summary>
    public SurfaceStateTracker? StateTracker { get; init; }

    /// <summary>Gets the media URL security policy enforced by media and icon components.</summary>
    public MediaUrlPolicy MediaUrlPolicy { get; init; } = MediaUrlPolicy.Default;

    /// <summary>Gets whether the host is currently running interactively (false during Static SSR prerendering).</summary>
    public bool IsInteractive { get; init; }

    /// <summary>Gets the set of ancestor component IDs currently on the render stack for cycle detection.</summary>
    public IReadOnlySet<string> ActiveAncestors { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Gets the logger associated with the current evaluation session, if configured.</summary>
    public Microsoft.Extensions.Logging.ILogger? Logger => this.EvaluationSession.Logger;

    /// <summary>Resolves a <see cref="DynamicValue"/> to its string representation under the current scope.</summary>
    /// <param name="value">The dynamic value to resolve.</param>
    /// <returns>The resolved string, or <see langword="null"/>.</returns>
    public string? Resolve(DynamicValue? value) => this.EvaluationSession.Resolve(value);

    /// <summary>Resolves a validation check condition under <see cref="FunctionCallerRole.RendererCheck"/>.</summary>
    /// <param name="value">The check condition dynamic value.</param>
    /// <returns>The resolved check result string, or <see langword="null"/>.</returns>
    public string? ResolveCheck(DynamicValue? value) => this.EvaluationSession.ResolveCheck(value);

    /// <summary>Resolves a <see cref="DynamicValue"/> to a native <see cref="JsonElement"/>.</summary>
    /// <param name="value">The dynamic value to resolve.</param>
    /// <param name="callerRole">The caller role controlling user-activation enforcement.</param>
    /// <returns>The resolved JSON element, or <see langword="null"/>.</returns>
    public JsonElement? ResolveJsonElement(
        DynamicValue? value,
        FunctionCallerRole callerRole = FunctionCallerRole.RendererPropertyBinding
    ) => this.EvaluationSession.ResolveJsonElement(value, callerRole);

    /// <summary>Writes a string value back to the surface data model and notifies the state tracker.</summary>
    /// <param name="path">The target RFC 6901 JSON Pointer path (resolved against <see cref="ScopePath"/> when relative).</param>
    /// <param name="value">The new string value, or <see langword="null"/> to remove the key.</param>
    public void UpdateDataModel(string path, string? value)
    {
        string normalized = this.ResolveWritePath(path);
        this.EvaluationSession.UpdateDataModel(normalized, value);
        this.StateTracker?.NotifyChanged(normalized);
    }

    /// <summary>Writes a typed JSON value back to the surface data model and notifies the state tracker.</summary>
    /// <param name="path">The target RFC 6901 JSON Pointer path (resolved against <see cref="ScopePath"/> when relative).</param>
    /// <param name="value">The typed JSON element, or <see langword="null"/> to remove the key.</param>
    public void UpdateDataModel(string path, JsonElement? value)
    {
        string normalized = this.ResolveWritePath(path);
        this.EvaluationSession.UpdateDataModel(normalized, value);
        this.StateTracker?.NotifyChanged(normalized);
    }

    /// <summary>Validates and dispatches a <see cref="ComponentAction"/> through the shared <see cref="ActionDispatcher"/>.</summary>
    /// <param name="action">The action descriptor to dispatch.</param>
    public void DispatchAction(ComponentAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        ActionDispatcher.Dispatch(this.Component, action, this.EvaluationSession);
    }

    /// <summary>Looks up a child component by ID in the current surface.</summary>
    /// <param name="componentId">The component identifier to locate.</param>
    /// <param name="component">When found, the matching <see cref="A2UiComponent"/>.</param>
    /// <returns><see langword="true"/> if the component exists on the surface; otherwise, <see langword="false"/>.</returns>
    public bool TryGetComponent(string? componentId, out A2UiComponent? component)
    {
        if (string.IsNullOrEmpty(componentId))
        {
            component = null;
            return false;
        }

        return this.Surface.Components.TryGetValue(componentId, out component);
    }

    /// <summary>
    /// Creates a child <see cref="A2UiComponentContext"/> for rendering <paramref name="child"/>,
    /// optionally scoping relative bindings and template index metadata.
    /// </summary>
    /// <param name="child">The child component model.</param>
    /// <param name="itemBasePath">Optional absolute base path for a template item.</param>
    /// <param name="collectionIndex">Optional zero-based collection index for a template item.</param>
    /// <param name="scopePrefix">Optional scope prefix override for nested template scoping.</param>
    /// <returns>A child <see cref="A2UiComponentContext"/> instance.</returns>
    public A2UiComponentContext WithChild(
        A2UiComponent child,
        string? itemBasePath = null,
        int? collectionIndex = null,
        string? scopePrefix = null
    )
    {
        ArgumentNullException.ThrowIfNull(child);

        string? nextScopePath = itemBasePath ?? this.ScopePath;
        int? nextIndex = collectionIndex ?? this.CollectionIndex;
        string? nextPrefix = scopePrefix ?? this.ScopePrefix;
        SurfaceEvaluationSession nextSession = itemBasePath is not null
            ? this.EvaluationSession.WithScope(itemBasePath, nextIndex)
            : collectionIndex is not null
                ? this.EvaluationSession.WithIndex(collectionIndex.Value)
                : this.EvaluationSession;

        string scopedId = string.IsNullOrEmpty(nextPrefix)
            ? child.Id
            : $"{child.Id}[{nextPrefix}]";

        HashSet<string> nextAncestors = new(this.ActiveAncestors, StringComparer.Ordinal) { this.Component.Id };

        return new A2UiComponentContext
        {
            Surface = this.Surface,
            Component = child,
            ScopedComponentId = scopedId,
            CollectionIndex = nextIndex,
            ScopePath = nextScopePath,
            ScopePrefix = nextPrefix,
            EvaluationSession = nextSession,
            Catalog = this.Catalog,
            StateTracker = this.StateTracker,
            MediaUrlPolicy = this.MediaUrlPolicy,
            IsInteractive = this.IsInteractive,
            ActiveAncestors = nextAncestors,
        };
    }

    private string ResolveWritePath(string path)
    {
        if (string.IsNullOrEmpty(path) || path.StartsWith('/') || string.IsNullOrEmpty(this.ScopePath))
        {
            return path;
        }

        string basePointer = this.ScopePath.TrimEnd('/');
        return $"{basePointer}/{path}";
    }
}
