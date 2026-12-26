using System.Collections.Frozen;
using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Renders an A2UI surface to Avalonia controls.
/// Must be called on the UI thread (Avalonia Dispatcher).
/// </summary>
public sealed class A2UiRenderer(
    CatalogRegistry catalog,
    IFunctionRegistry? functionRegistry = null,
    ILoggerFactory? loggerFactory = null,
    RpcHandler? rpcHandler = null,
    A2UiAvaloniaOptions? options = null,
    IUrlLauncher? urlLauncher = null
) : IDisposable
{
    private readonly CatalogRegistry _catalog = catalog;
    private readonly IFunctionRegistry? _functionRegistry = functionRegistry;
    private readonly ILogger<A2UiRenderer> _logger = (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<A2UiRenderer>();
    private readonly Dictionary<string, WeakReference<Surface>> _surfaceInstances = [];
    private readonly Dictionary<string, Dictionary<string, Control>> _surfaceCaches = [];
    private readonly Dictionary<string, SurfaceRpcCache> _rpcCaches = [];
    private readonly Dictionary<string, CancellationTokenSource> _surfaceCts = [];
    private readonly A2UiAvaloniaOptions? _options = options;
    private readonly IUrlLauncher? _urlLauncher = urlLauncher;
    private bool _disposed;

    /// <summary>Optional RPC handler for agent-backed catalog functions.</summary>
    public RpcHandler? RpcHandler { get; internal set; } = rpcHandler;

    /// <summary>
    /// Render or update the complete surface.
    /// Returns the root control for insertion into the visual tree.
    /// </summary>
    public Control Render(Surface surface)
    {
        Dispatcher.UIThread.VerifyAccess();

        using Activity? activity = Diagnostics.RendererSource.StartActivity("Renderer.Render", ActivityKind.Internal);
        activity?.SetTag("a2ui.surface_id", surface.SurfaceId);
        activity?.SetTag("a2ui.catalog_id", surface.CatalogId);

        try
        {
            if (
                surface.Version == A2UiProtocolVersion.V10
                && !string.IsNullOrEmpty(surface.CatalogId)
                && !this._catalog.IsKnownCatalog(surface.CatalogId)
            )
            {
                throw new A2UiCatalogException(
                    $"Surface '{surface.SurfaceId}' specifies unregistered catalog '{surface.CatalogId}'."
                );
            }

            if (
                this._surfaceInstances.TryGetValue(surface.SurfaceId, out var prevRef)
                && (!prevRef.TryGetTarget(out var prevSurface) || !ReferenceEquals(prevSurface, surface))
            )
            {
                this.ClearSurface(surface.SurfaceId);
            }

            this._surfaceInstances[surface.SurfaceId] = new WeakReference<Surface>(surface);

            if (!this._surfaceCaches.TryGetValue(surface.SurfaceId, out var cache))
            {
                cache = [];
                this._surfaceCaches[surface.SurfaceId] = cache;
            }

            if (!this._rpcCaches.TryGetValue(surface.SurfaceId, out var rpcCache))
            {
                rpcCache = new SurfaceRpcCache();
                this._rpcCaches[surface.SurfaceId] = rpcCache;
            }

            if (!this._surfaceCts.TryGetValue(surface.SurfaceId, out var cts))
            {
                cts = new CancellationTokenSource();
                this._surfaceCts[surface.SurfaceId] = cts;
            }

            var session = new RenderSession(
                surface,
                this._catalog,
                this._functionRegistry,
                (surfaceId, eventName, payload, componentId, userMessage) =>
                {
                    this.UserActionFired?.Invoke(this, new(surfaceId, eventName, payload, componentId, userMessage));
                    if (this.UserAction is { } userActionHandler)
                    {
                        userActionHandler.Invoke(
                            this,
                            BuildCoreUserActionEventArgs(
                                surfaceId,
                                eventName,
                                payload,
                                componentId,
                                userMessage,
                                surface.CatalogId
                            )
                        );
                    }
                },
                surfaceId => this.DataModelChanged?.Invoke(this, new(surfaceId)),
                Logger: this._logger,
                SurfaceCancellation: cts.Token,
                RpcHandler: this.RpcHandler,
                Options: this._options,
                UrlLauncher: this._urlLauncher,
                RpcCache: rpcCache,
                OnRpcSettled: s =>
                {
                    if (
                        !this._disposed
                        && this._surfaceInstances.TryGetValue(s.SurfaceId, out var currentRef)
                        && currentRef.TryGetTarget(out var currentSurface)
                        && ReferenceEquals(currentSurface, s)
                    )
                    {
                        _ = this.Render(s);
                        this.DataModelChanged?.Invoke(this, new(s.SurfaceId));
                    }
                },
                OnRendererError: error =>
                    this.ErrorReported?.Invoke(
                        this,
                        new RendererToAgentMessage
                        {
                            Version = surface.Version.ToWireString(),
                            Error = error,
                        }
                    )
            );
            var context = new RenderContext(session, cache);

            var roots = surface.GetRootComponents().ToList();

            if (roots.Count == 1)
            {
                return this.RenderComponent(roots[0], surface, context);
            }

            var container = new StackPanel { Spacing = 8 };
            foreach (var root in roots)
            {
                var renderedRoot = this.RenderComponent(root, surface, context);
                RenderContext.DetachFromParent(renderedRoot, this._logger);
                container.Children.Add(renderedRoot);
            }

            return container;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            throw;
        }
    }

    /// <summary>Raised when a user interacts with a rendered component (e.g., button click).</summary>
    public event EventHandler<Core.Actions.UserActionEventArgs>? UserAction;

    /// <summary>Raised when a user interacts with a rendered component (e.g., button click).</summary>
    public event EventHandler<UserActionEventArgs>? UserActionFired;

    /// <summary>Raised when the data model is mutated via two-way binding (e.g., text input).</summary>
    public event EventHandler<DataModelChangedEventArgs>? DataModelChanged;

    /// <summary>Raised when a renderer error occurs during action dispatch, expression evaluation, or RPC routing.</summary>
    public event EventHandler<RendererToAgentMessage>? ErrorReported;

    private Control RenderComponent(A2UiComponent component, Surface surface, RenderContext context)
    {
        RendererLog.RenderComponent(this._logger, component.Id, component.Component, component.Parent ?? "(none)");

        if (
            surface.Version == A2UiProtocolVersion.V10
            && !string.IsNullOrEmpty(component.CatalogId)
            && !this._catalog.IsKnownCatalog(component.CatalogId)
        )
        {
            throw new A2UiCatalogException(
                $"Component '{component.Id}' specifies unregistered catalog '{component.CatalogId}'."
            );
        }

        if (!this._catalog.TryResolveEntry(surface, component, out var entry))
        {
            RendererLog.UnknownComponentTypeRendered(this._logger, component.Id, component.Component);
            return new TextBlock { Text = $"[Unknown component: {component.Component}]", Classes = { "Caption" } };
        }

        context.ActiveAncestors.Add(component.Id);
        try
        {
            var cache = this._surfaceCaches.GetValueOrDefault(surface.SurfaceId);
            if (cache is not null && cache.TryGetValue(component.Id, out var existing))
            {
                Control? previousContainer = context.UpdatingContainer;
                context.UpdatingContainer = existing;
                bool updated;
                try
                {
                    updated = entry.Update(existing, component, surface.DataModel, context);
                }
                finally
                {
                    context.UpdatingContainer = previousContainer;
                }

                if (updated)
                {
                    ApplyAccessibility(existing, component, context);
                    return existing;
                }
            }

            Control? previousForCreate = context.UpdatingContainer;
            context.UpdatingContainer = null;
            Control control;
            try
            {
                control = entry.Create(component, surface.DataModel, context);
            }
            finally
            {
                context.UpdatingContainer = previousForCreate;
            }

            ApplyAccessibility(control, component, context);
            cache?[component.Id] = control;

            return control;
        }
        finally
        {
            context.ActiveAncestors.Remove(component.Id);
        }
    }

    /// <summary>Clear control cache for a specific surface and cancel in-flight async operations.</summary>
    public void ClearSurface(string surfaceId)
    {
        this._surfaceInstances.Remove(surfaceId);
        this._surfaceCaches.Remove(surfaceId);
        this._rpcCaches.Remove(surfaceId);

        if (this._surfaceCts.Remove(surfaceId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    /// <summary>
    /// Disposes the renderer, cancelling and disposing all per-surface cancellation tokens and clearing caches.
    /// </summary>
    public void Dispose()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        this._surfaceInstances.Clear();
        this._surfaceCaches.Clear();
        this._rpcCaches.Clear();
        foreach (var cts in this._surfaceCts.Values)
        {
            cts.Cancel();
            cts.Dispose();
        }

        this._surfaceCts.Clear();
    }

    private static readonly AttachedProperty<bool> s_isExplicitlyHiddenProperty =
        AvaloniaProperty.RegisterAttached<A2UiRenderer, Control, bool>("IsExplicitlyHidden");

    internal static void ApplyAccessibility(Control control, A2UiComponent component, IRenderContext context)
    {
        var acc = component.Accessibility;

        string? label = acc?.Label is not null ? context.Resolve(acc.Label) : null;
        if (string.IsNullOrEmpty(label) && component is ImageComponent img && img.Description is not null)
        {
            label = context.Resolve(img.Description);
        }

        AutomationProperties.SetName(control, string.IsNullOrEmpty(label) ? null : label);

        string? description = acc?.Description is not null ? context.Resolve(acc.Description) : null;
        AutomationProperties.SetHelpText(control, string.IsNullOrEmpty(description) ? null : description);

        bool supportsV10Accessibility =
            context is not RenderContext rc || rc.Surface.Version == A2UiProtocolVersion.V10;

        if (!supportsV10Accessibility)
        {
            AutomationProperties.SetLiveSetting(control, AutomationLiveSetting.Off);
            control.SetValue(s_isExplicitlyHiddenProperty, false);
            PropagateSubtreeAccessibilityView(control, HasExplicitlyHiddenAncestor(control));
            return;
        }

        var setting = acc?.Live switch
        {
            "polite" => AutomationLiveSetting.Polite,
            "assertive" => AutomationLiveSetting.Assertive,
            _ => AutomationLiveSetting.Off,
        };
        AutomationProperties.SetLiveSetting(control, setting);

        bool isHidden = false;
        if (acc?.Hidden is not null)
        {
            string? hiddenStr = context.Resolve(acc.Hidden);
            isHidden = BuiltInFunctions.CoerceDynamicBoolean(hiddenStr);
        }

        control.SetValue(s_isExplicitlyHiddenProperty, isHidden);
        bool effectiveHidden = isHidden || HasExplicitlyHiddenAncestor(control);
        PropagateSubtreeAccessibilityView(control, effectiveHidden);
    }

    private static bool HasExplicitlyHiddenAncestor(Control control)
    {
        ILogical? parent = ((ILogical)control).LogicalParent;
        while (parent is not null)
        {
            if (parent is Control parentControl && parentControl.GetValue(s_isExplicitlyHiddenProperty))
            {
                return true;
            }

            parent = parent.LogicalParent;
        }

        return false;
    }

    private static void PropagateSubtreeAccessibilityView(Control control, bool effectiveHidden)
    {
        AutomationProperties.SetAccessibilityView(
            control,
            effectiveHidden ? AccessibilityView.Raw : AccessibilityView.Content
        );

        foreach (ILogical logicalChild in ((ILogical)control).LogicalChildren)
        {
            if (logicalChild is Control childControl)
            {
                bool childEffectiveHidden =
                    effectiveHidden || childControl.GetValue(s_isExplicitlyHiddenProperty);
                PropagateSubtreeAccessibilityView(childControl, childEffectiveHidden);
            }
        }
    }

    private static Core.Actions.UserActionEventArgs BuildCoreUserActionEventArgs(
        string surfaceId,
        string eventName,
        object? payload,
        string? componentId,
        string? userMessage,
        string? catalogId
    ) =>
        new()
        {
            SurfaceId = surfaceId,
            ComponentId = componentId ?? string.Empty,
            ActionName = eventName,
            Context = ConvertPayloadToContext(payload),
            CatalogId = string.IsNullOrEmpty(catalogId) ? null : catalogId,
            UserMessage = userMessage,
        };

    private static IReadOnlyDictionary<string, JsonElement> ConvertPayloadToContext(object? payload)
    {
        switch (payload)
        {
            case null:
                return FrozenDictionary<string, JsonElement>.Empty;
            case IReadOnlyDictionary<string, JsonElement> dict:
                return dict;
            case JsonElement { ValueKind: JsonValueKind.Object } obj:
            {
                var copy = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (JsonProperty prop in obj.EnumerateObject())
                {
                    copy[prop.Name] = prop.Value.Clone();
                }

                return copy;
            }
            case JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined }:
                return FrozenDictionary<string, JsonElement>.Empty;
            case JsonElement element:
                return new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["value"] = element.Clone(),
                };
            case string str:
                return new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["value"] = JsonSerializer.SerializeToElement(str, A2UiJsonSerializerContext.Default.String),
                };
            case bool flag:
                return new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["value"] = JsonSerializer.SerializeToElement(flag, A2UiJsonSerializerContext.Default.Boolean),
                };
            case int i32:
                return new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["value"] = JsonSerializer.SerializeToElement(i32, A2UiJsonSerializerContext.Default.Int32),
                };
            case long i64:
                return new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["value"] = JsonSerializer.SerializeToElement(i64, A2UiJsonSerializerContext.Default.Int64),
                };
            case double f64:
                return new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["value"] = DataModel.SerializeNumberToElement(f64),
                };
            default:
                return FrozenDictionary<string, JsonElement>.Empty;
        }
    }
}

/// <summary>Event arguments for a user action triggered on a rendered A2UI component.</summary>
/// <param name="SurfaceId">Identifier of the surface containing the source component.</param>
/// <param name="EventName">Action event name from the component definition.</param>
/// <param name="Payload">Resolved action context data, or <see langword="null"/>.</param>
/// <param name="ComponentId">Optional component ID that triggered the action.</param>
/// <param name="UserMessage">Optional human-readable description of the action (v1.0).</param>
public sealed record UserActionEventArgs(
    string SurfaceId,
    string EventName,
    object? Payload,
    string? ComponentId = null,
    string? UserMessage = null
);

/// <summary>Event arguments when the data model is mutated via two-way binding.</summary>
/// <param name="SurfaceId">Identifier of the surface whose data model changed.</param>
public sealed record DataModelChangedEventArgs(string SurfaceId);
