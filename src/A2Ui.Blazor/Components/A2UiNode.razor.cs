using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.Blazor.Components;

/// <summary>
/// Recursive Blazor node wrapper emitting deterministic test markers, projecting accessibility metadata,
/// guarding component cycles, and tracking data-model reads for selective <see cref="ShouldRender"/>.
/// </summary>
public sealed partial class A2UiNode : ComponentBase, IDisposable
{
    private readonly HashSet<string> _readPaths = new(StringComparer.Ordinal);
    private A2UiBlazorCatalogEntry? _entry;
    private AccessibilityProjectionResult _accessibility;
    private bool _cycleDetected;
    private long _lastRenderedGeneration = -1;
    private string? _registeredNodeKey;

    /// <summary>Gets or sets the rendering context for this node.</summary>
    [Parameter]
    [EditorRequired]
    public A2UiComponentContext Context { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this.Context.ActiveAncestors.Contains(this.Context.Component.Id))
        {
            this._cycleDetected = true;
            this._entry = null;
            if (this.Context.Logger is not null)
            {
                BlazorRendererLog.CyclicReferenceDetected(
                    this.Context.Logger,
                    this.Context.Component.Id,
                    this.Context.Surface.SurfaceId
                );
            }

            return;
        }

        this._cycleDetected = false;

        if (
            this.Context.Surface.Version == A2UiProtocolVersion.V10
            && !string.IsNullOrEmpty(this.Context.Component.CatalogId)
            && !this.Context.Catalog.IsKnownCatalog(this.Context.Component.CatalogId)
        )
        {
            throw new A2UiCatalogException(
                $"Component '{this.Context.Component.Id}' specifies unregistered catalog '{this.Context.Component.CatalogId}'."
            );
        }

        if (!this.Context.Catalog.TryResolveEntry(this.Context.Surface, this.Context.Component, out A2UiBlazorCatalogEntry? resolved))
        {
            this._entry = null;
            if (this.Context.Logger is not null)
            {
                BlazorRendererLog.UnknownComponentTypeRendered(
                    this.Context.Logger,
                    this.Context.Component.Id,
                    this.Context.Component.Component
                );
            }

            return;
        }

        this._entry = resolved;

        this._readPaths.Clear();
        using (this.Context.EvaluationSession.BeginReadTracking(path => this._readPaths.Add(path)))
        {
            this._accessibility = AccessibilityProjection.Project(this.Context.Component, this.Context.EvaluationSession);
        }

        if (this.Context.Logger is not null)
        {
            BlazorRendererLog.RenderComponent(
                this.Context.Logger,
                this.Context.ScopedComponentId,
                this.Context.Component.Component
            );
        }

        if (this.Context.StateTracker is { } tracker)
        {
            string key = this.Context.ScopedComponentId;
            if (this._registeredNodeKey is not null && !string.Equals(this._registeredNodeKey, key, StringComparison.Ordinal))
            {
                tracker.UnregisterNode(this._registeredNodeKey);
            }

            this._registeredNodeKey = key;
            tracker.RegisterNodeReads(key, this._readPaths);
            this._lastRenderedGeneration = tracker.Generation;
        }
    }

    /// <inheritdoc />
    protected override bool ShouldRender()
    {
        if (this.Context.StateTracker is null || this._lastRenderedGeneration < 0)
        {
            return true;
        }

        return this.Context.StateTracker.IsNodeDirty(this.Context.ScopedComponentId, this._lastRenderedGeneration);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (this._registeredNodeKey is not null)
        {
            this.Context.StateTracker?.UnregisterNode(this._registeredNodeKey);
            this._registeredNodeKey = null;
        }
    }
}
