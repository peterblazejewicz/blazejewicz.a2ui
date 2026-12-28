using System.Globalization;
using System.Text.Json;
using Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia;

internal sealed class RenderContext(
    RenderSession session,
    SurfaceEvaluationSession evaluationSession,
    Dictionary<string, Control> cache,
    string? scopePrefix = null,
    HashSet<string>? activeAncestors = null
) : IRenderContext, IA2UiEvaluationContext
{
    private readonly SurfaceEvaluationSession _evaluationSession = evaluationSession;

    internal HashSet<string> ActiveAncestors { get; } = activeAncestors ?? [];
    internal Control? UpdatingContainer { get; set; }
    internal string? ScopePrefix { get; } = scopePrefix;
    public Surface Surface => session.Surface;
    public A2UiProtocolVersion ProtocolVersion => session.Surface.Version;
    public IA2UiEvaluationContext? EvaluationContext => this;
    public ILogger? Logger => this._evaluationSession.Logger;
    public CancellationToken SurfaceCancellation => this._evaluationSession.SurfaceCancellation;
    public int? CollectionIndex => this._evaluationSession.CollectionIndex;
    public RpcHandler? RpcHandler => this._evaluationSession.RpcHandler;

    public void DispatchAction(A2UiComponent component, ComponentAction action)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(action);
        ActionDispatcher.Dispatch(component, action, this);
    }

    public IRenderContext WithIndex(int index) =>
        new RenderContext(session, this._evaluationSession.WithIndex(index), cache, this.ScopePrefix, this.ActiveAncestors);

    IA2UiEvaluationContext IA2UiEvaluationContext.WithIndex(int index) =>
        new RenderContext(session, this._evaluationSession.WithIndex(index), cache, this.ScopePrefix, this.ActiveAncestors);

    public Control? RenderChild(string? childId)
    {
        if (childId is null || !session.Surface.Components.TryGetValue(childId, out var c))
        {
            return null;
        }

        if (this.ActiveAncestors.Contains(c.Id))
        {
            if (session.Logger is not null)
            {
                RendererLog.CyclicReferenceDetected(session.Logger, c.Id, session.Surface.SurfaceId);
            }

            return null;
        }

        if (
            session.Surface.Version == A2UiProtocolVersion.V10
            && !string.IsNullOrEmpty(c.CatalogId)
            && !session.Catalog.IsKnownCatalog(c.CatalogId)
        )
        {
            throw new A2UiCatalogException(
                $"Component '{c.Id}' specifies unregistered catalog '{c.CatalogId}'."
            );
        }

        if (!session.Catalog.TryResolveEntry(session.Surface, c, out var entry))
        {
            if (session.Logger is not null)
            {
                RendererLog.UnknownComponentTypeRendered(session.Logger, c.Id, c.Component);
            }

            return null;
        }

        this.ActiveAncestors.Add(c.Id);
        try
        {
            if (cache.TryGetValue(c.Id, out var existing))
            {
                Control? previousContainer = this.UpdatingContainer;
                this.UpdatingContainer = existing;
                bool updated;
                try
                {
                    updated = entry.Update(existing, c, session.Surface.DataModel, this);
                }
                finally
                {
                    this.UpdatingContainer = previousContainer;
                }

                if (updated)
                {
                    A2UiRenderer.ApplyAccessibility(existing, c, this);
                    if (this.UpdatingContainer is null || !IsDirectSlotOf(existing, this.UpdatingContainer))
                    {
                        DetachFromParent(existing, session.Logger);
                    }

                    return existing;
                }
            }

            Control? previousForCreate = this.UpdatingContainer;
            this.UpdatingContainer = null;
            Control control;
            try
            {
                control = entry.Create(c, session.Surface.DataModel, this);
            }
            finally
            {
                this.UpdatingContainer = previousForCreate;
            }

            A2UiRenderer.ApplyAccessibility(control, c, this);
            cache[c.Id] = control;
            return control;
        }
        finally
        {
            this.ActiveAncestors.Remove(c.Id);
        }
    }

    // Slot-wrapper controls (List's ScrollViewer content host, Card's Border/StackPanel host,
    // Tabs' TabControl/TabItem host) own visual children inside an intermediate wrapper rather than
    // directly under updatingContainer; recognizing them prevents DetachFromParent during in-place refresh.
    private static bool IsDirectSlotOf(Control child, Control updatingContainer)
    {
        if (ReferenceEquals(child.Parent, updatingContainer))
        {
            return true;
        }

        if (updatingContainer is ScrollViewer sv && ReferenceEquals(child.Parent, sv.Content))
        {
            return true;
        }

        if (updatingContainer is Border { Child: StackPanel cardPanel } && ReferenceEquals(child.Parent, cardPanel))
        {
            return true;
        }

        if (updatingContainer is TabControl && child.Parent is TabItem ti && ReferenceEquals(ti.Parent, updatingContainer))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Detach a control from its current visual parent so it can be
    /// safely added to a new container. Handles Panel, ContentControl,
    /// and Decorator (Border) parent types.
    /// </summary>
    internal static void DetachFromParent(Control control, ILogger? logger = null)
    {
        switch (control.Parent)
        {
            case null:
                break;
            case Panel panel:
                panel.Children.Remove(control);
                break;
            case ContentControl cc when ReferenceEquals(cc.Content, control):
                cc.Content = null;
                break;
            case Decorator decorator when ReferenceEquals(decorator.Child, control):
                decorator.Child = null;
                break;
            default:
                if (logger is not null)
                {
                    RendererLog.CannotDetachFromUnknownParent(logger, control.Parent.GetType().Name);
                }

                break;
        }
    }

    /// <summary>
    /// Renders child controls for <paramref name="parentId"/> from <see cref="A2UiComponent.Children"/>
    /// (ID list or template), falling back to reverse <see cref="A2UiComponent.Parent"/> lookup.
    /// </summary>
    public IEnumerable<Control> RenderChildren(string parentId)
    {
        if (session.Surface.Components.TryGetValue(parentId, out var comp) && comp.Children is not null)
        {
            if (comp.Children.Ids is { } ids)
            {
                return ids.Select(id => this.RenderChild(id)).OfType<Control>();
            }

            if (comp.Children.Template is { } tmpl)
            {
                return this.ExpandTemplate(tmpl);
            }
        }

        // Fall back to parent-based lookup
        return session
            .Surface.Components.Values.Where(c => c.Parent == parentId)
            .Select(c => this.RenderChild(c.Id))
            .OfType<Control>();
    }

    /// <summary>
    /// Expand a template child list by iterating over the data model array
    /// at the template path and rendering the template component tree once
    /// per array item, with relative path resolution scoped to each item.
    /// </summary>
    private List<Control> ExpandTemplate(ChildTemplate tmpl)
    {
        string arrayPath = tmpl.Path.TrimStart('/');
        int count = session.Surface.DataModel.GetArrayLength(tmpl.Path);
        if (count <= 0)
        {
            return [];
        }

        if (!session.Surface.Components.TryGetValue(tmpl.ComponentId, out var templateComp))
        {
            return [];
        }

        if (
            session.Surface.Version == A2UiProtocolVersion.V10
            && !string.IsNullOrEmpty(templateComp.CatalogId)
            && !session.Catalog.IsKnownCatalog(templateComp.CatalogId)
        )
        {
            throw new A2UiCatalogException(
                $"Component '{templateComp.Id}' specifies unregistered catalog '{templateComp.CatalogId}'."
            );
        }

        if (!session.Catalog.TryResolveEntry(session.Surface, templateComp, out var entry))
        {
            return [];
        }

        var controls = new List<Control>(count);
        for (int i = 0; i < count; i++)
        {
            string itemBasePath = $"/{arrayPath}/{i}";
            string itemScopePrefix = string.IsNullOrEmpty(this.ScopePrefix)
                ? i.ToString(CultureInfo.InvariantCulture)
                : $"{this.ScopePrefix}.{i.ToString(CultureInfo.InvariantCulture)}";

            // Each template instance gets its own cache so children rendered
            // from the same component IDs (e.g. rc_title) don't collide.
            var instanceCache = new Dictionary<string, Control>();
            var scopedContext = new RenderContext(
                session,
                this._evaluationSession.WithScope(itemBasePath, i),
                instanceCache,
                itemScopePrefix,
                this.ActiveAncestors
            );

            var control = entry.Create(templateComp, session.Surface.DataModel, scopedContext);
            A2UiRenderer.ApplyAccessibility(control, templateComp, scopedContext);
            controls.Add(control);
        }

        if (session.Logger is not null)
        {
            RendererLog.TemplateInstantiated(session.Logger, tmpl.ComponentId, templateComp.Component, controls.Count);
        }

        return controls;
    }

    public void FireUserAction(string eventName, object? payload = null, string? componentId = null) =>
        session.FireLegacyAction(session.Surface.SurfaceId, eventName, payload, componentId, null);

    public void FireUserAction(string eventName, object? payload, string? componentId, string? userMessage) =>
        session.FireLegacyAction(session.Surface.SurfaceId, eventName, payload, componentId, userMessage);

    public void FireUserAction(UserActionEventArgs action) =>
        this._evaluationSession.FireUserAction(action);

    public string? Resolve(DynamicValue? value) =>
        this._evaluationSession.Resolve(value);

    public string? ResolveCheck(DynamicValue? value) =>
        this._evaluationSession.ResolveCheck(value);

    public JsonElement? ResolveJsonElement(DynamicValue? value) =>
        this._evaluationSession.ResolveJsonElement(value);

    public JsonElement? ResolveJsonElement(DynamicValue? value, FunctionCallerRole callerRole) =>
        this._evaluationSession.ResolveJsonElement(value, callerRole);

    public void InvokeActionFunction(FunctionCallValue functionCall) =>
        this._evaluationSession.InvokeActionFunction(functionCall);

    public void ReportRendererError(RendererError error) =>
        this._evaluationSession.ReportRendererError(error);

    public double? GetComponentWeight(string componentId) =>
        session.Surface.Components.TryGetValue(componentId, out var comp) ? comp.Weight : null;

    bool IRenderContext.AreComponentChecksPassing(string componentId) =>
        this.AreComponentChecksPassing(componentId);

    internal bool AreComponentChecksPassing(string componentId)
    {
        if (session.Surface.Components.TryGetValue(componentId, out var comp))
        {
            return CheckHelper.AllChecksPassing(comp, this);
        }

        return true;
    }

    IReadOnlyList<(Control Control, double Weight)> IRenderContext.RenderChildrenWithWeights(string parentId) =>
        this.RenderChildrenWithWeights(parentId);

    internal IReadOnlyList<(Control Control, double Weight)> RenderChildrenWithWeights(string parentId)
    {
        if (session.Surface.Components.TryGetValue(parentId, out var comp) && comp.Children is not null)
        {
            if (comp.Children.Ids is { } ids)
            {
                var list = new List<(Control Control, double Weight)>(ids.Length);
                foreach (var id in ids)
                {
                    var ctrl = this.RenderChild(id);
                    if (ctrl is not null)
                    {
                        double weight = this.GetComponentWeight(id) ?? 0;
                        list.Add((ctrl, weight));
                    }
                }

                return list;
            }

            if (comp.Children.Template is { } tmpl)
            {
                return this.ExpandTemplate(tmpl).ConvertAll(c => (c, 0.0));
            }
        }

        var legacyList = new List<(Control Control, double Weight)>();
        foreach (var c in session.Surface.Components.Values.Where(c => c.Parent == parentId))
        {
            var ctrl = this.RenderChild(c.Id);
            if (ctrl is not null)
            {
                double weight = c.Weight ?? 0;
                legacyList.Add((ctrl, weight));
            }
        }

        return legacyList;
    }

    public void UpdateDataModel(string path, string? value) =>
        this._evaluationSession.UpdateDataModel(path, value);

    public void UpdateDataModel(string path, string? value, string? componentId) =>
        this._evaluationSession.UpdateDataModel(path, value, componentId);

    public void UpdateDataModel(string path, JsonElement? value) =>
        this._evaluationSession.UpdateDataModel(path, value);

    public void UpdateDataModel(string path, JsonElement? value, string? componentId) =>
        this._evaluationSession.UpdateDataModel(path, value, componentId);
}
