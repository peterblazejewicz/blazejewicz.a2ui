using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Themes;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Blazejewicz.A2Ui.Avalonia.Controls;

/// <summary>
/// Avalonia host control for an A2UI surface.
/// Automatically subscribes to <see cref="Surface.Changed"/> to re-render when the surface mutates in place,
/// and optionally inherits host DI services via the <see cref="HostServicesProperty"/> attached property.
/// </summary>
public sealed class A2UiSurface : ContentControl, IDisposable
{
    /// <summary>Identifies the <see cref="Surface"/> styled property.</summary>
    public static readonly StyledProperty<Surface?> SurfaceProperty = AvaloniaProperty.Register<A2UiSurface, Surface?>(
        nameof(Surface)
    );

    /// <summary>Identifies the <see cref="SurfaceId"/> styled property.</summary>
    public static readonly StyledProperty<string?> SurfaceIdProperty = AvaloniaProperty.Register<A2UiSurface, string?>(
        nameof(SurfaceId)
    );

    /// <summary>Identifies the inheriting <c>HostServices</c> attached property.</summary>
    public static readonly AttachedProperty<IServiceProvider?> HostServicesProperty =
        AvaloniaProperty.RegisterAttached<A2UiSurface, Control, IServiceProvider?>(
            "HostServices",
            inherits: true
        );

    /// <summary>Identifies the <see cref="UserActionCommand"/> styled property.</summary>
    public static readonly StyledProperty<ICommand?> UserActionCommandProperty =
        AvaloniaProperty.Register<A2UiSurface, ICommand?>(nameof(UserActionCommand));

    /// <summary>Identifies the bubbling <see cref="UserAction"/> routed event.</summary>
    public static readonly RoutedEvent<UserActionRoutedEventArgs> UserActionEvent =
        RoutedEvent.Register<A2UiSurface, UserActionRoutedEventArgs>(
            nameof(UserAction),
            RoutingStrategies.Bubble
        );

    private A2UiRenderer? _renderer;
    private RpcHandler? _pendingRpcHandler;
    private IServiceProvider? _appliedServiceProvider;
    private A2UiDefaultStyles? _appliedDefaultStyles;
    private A2UiComposerStyles? _appliedComposerStyles;
    private SurfaceManager? _subscribedManager;
    private Surface? _subscribedSurface;
    private bool _isRendering;
    private bool _renderPending;
    private bool _detached;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance with lazily created default catalog and function registries
    /// (avoiding wasted allocations when <see cref="HostServicesProperty"/> is inherited on visual tree attach).
    /// </summary>
    public A2UiSurface()
    {
        this._appliedDefaultStyles = new A2UiDefaultStyles();
        this.Styles.Add(this._appliedDefaultStyles);
    }

    /// <summary>
    /// Initializes a new instance with the specified catalog and function registries.
    /// </summary>
    /// <param name="catalog">Registry mapping component types to Avalonia control factories.</param>
    /// <param name="functionRegistry">Optional function registry for DynamicValue evaluation.</param>
    /// <param name="loggerFactory">Optional logger factory for diagnostics.</param>
    public A2UiSurface(
        CatalogRegistry catalog,
        IFunctionRegistry? functionRegistry = null,
        ILoggerFactory? loggerFactory = null
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);
        this._renderer = new A2UiRenderer(catalog, functionRegistry, loggerFactory);
        this.AttachRendererEvents(this._renderer);
        this._appliedDefaultStyles = new A2UiDefaultStyles();
        this.Styles.Add(this._appliedDefaultStyles);
    }

    /// <summary>Gets the <see cref="IServiceProvider"/> attached to or inherited by <paramref name="element"/>.</summary>
    /// <param name="element">The control from which to read the attached service provider.</param>
    /// <returns>The attached or inherited service provider, or <see langword="null"/>.</returns>
    public static IServiceProvider? GetHostServices(Control element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(HostServicesProperty);
    }

    /// <summary>Sets the <see cref="IServiceProvider"/> attached to <paramref name="element"/> for descendant <see cref="A2UiSurface"/> controls to inherit.</summary>
    /// <param name="element">The control on which to attach the service provider.</param>
    /// <param name="value">The service provider to attach, or <see langword="null"/> to clear it.</param>
    public static void SetHostServices(Control element, IServiceProvider? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(HostServicesProperty, value);
    }

    /// <summary>Gets or sets the A2UI surface to render.</summary>
    public Surface? Surface
    {
        get => this.GetValue(SurfaceProperty);
        set => this.SetValue(SurfaceProperty, value);
    }

    /// <summary>
    /// Gets or sets the identifier of a surface managed by the <see cref="SurfaceManager"/>
    /// resolved from <see cref="HostServicesProperty"/>. Ignored when <see cref="Surface"/> is set directly.
    /// </summary>
    public string? SurfaceId
    {
        get => this.GetValue(SurfaceIdProperty);
        set => this.SetValue(SurfaceIdProperty, value);
    }

    /// <summary>Gets or sets an optional command executed when a rendered component emits a user action.</summary>
    public ICommand? UserActionCommand
    {
        get => this.GetValue(UserActionCommandProperty);
        set => this.SetValue(UserActionCommandProperty, value);
    }

    /// <summary>Gets or sets the optional RPC handler for bidirectional function invocation.</summary>
    public RpcHandler? RpcHandler
    {
        get => this._renderer?.RpcHandler ?? this._pendingRpcHandler;
        set
        {
            this._pendingRpcHandler = value;
            if (this._renderer is not null)
            {
                this._renderer.RpcHandler = value;
            }
        }
    }

    /// <summary>Raised when a user interacts with a rendered component (e.g., button click).</summary>
    public event EventHandler<Core.Actions.UserActionEventArgs>? UserAction;

    /// <summary>Raised when the data model is mutated via two-way binding.</summary>
    public event EventHandler<DataModelChangedEventArgs>? DataModelChanged;

    /// <summary>Raised when a renderer error occurs (e.g. invalid action or action failure).</summary>
    public event EventHandler<RendererToAgentMessage>? ErrorReported;

    private Surface? EffectiveSurface => this.Surface ?? this.ResolveSurfaceById();

    /// <summary>
    /// Re-render the current surface. Coalesces concurrent or off-thread requests onto <see cref="Dispatcher.UIThread"/>.
    /// </summary>
    public void Refresh()
    {
        if (this._disposed)
        {
            return;
        }

        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(this.Refresh);
            return;
        }

        Surface? surface = this.EffectiveSurface;
        if (surface is null)
        {
            return;
        }

        this.RenderAndRestoreFocus(surface);
    }

    /// <summary>
    /// Unsubscribes from surface and renderer events and disposes the internal renderer.
    /// Safe to call multiple times.
    /// </summary>
    public void Dispose()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        this.UnsubscribeSurfaceManager();
        this.UnsubscribeSurface();
        if (this._renderer is not null)
        {
            this.DetachRendererEvents(this._renderer);
            this._renderer.Dispose();
            this._renderer = null;
        }
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (this._disposed)
        {
            return;
        }

        bool wasDetached = this._detached;
        this._detached = false;
        bool servicesApplied = this.ApplyHostServices(GetHostServices(this));
        this.UpdateSurfaceManagerSubscription();
        Surface? effective = this.EffectiveSurface;
        this.SubscribeSurface(effective);
        if (!servicesApplied && effective is not null && (this.Content is null || wasDetached))
        {
            this.Refresh();
        }
        else if (wasDetached && effective is null && this.Content is not null)
        {
            if (!string.IsNullOrEmpty(this.SurfaceId))
            {
                this._renderer?.ClearSurface(this.SurfaceId);
            }

            this.Content = null;
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        this._detached = true;
        this.UnsubscribeSurfaceManager();
        this.UnsubscribeSurface();
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (this._disposed)
        {
            return;
        }

        if (change.Property == SurfaceProperty)
        {
            // Clear the renderer's control cache and in-flight CTS when switching away from a
            // different surface instance (including a previously subscribed SurfaceId-managed surface).
            Surface? previous = change.GetOldValue<Surface?>() ?? this._subscribedSurface;
            this.UpdateSurfaceManagerSubscription();
            Surface? surface = this.EffectiveSurface;
            if (previous is not null && !ReferenceEquals(previous, surface))
            {
                this._renderer?.ClearSurface(previous.SurfaceId);
            }

            this.SubscribeSurface(surface);
            if (Dispatcher.UIThread.CheckAccess())
            {
                this.ApplyRenderedSurface(surface);
            }
            else
            {
                Dispatcher.UIThread.Post(() => this.ApplyRenderedSurface(surface));
            }
        }
        else if (change.Property == SurfaceIdProperty)
        {
            this.UpdateSurfaceManagerSubscription();
            if (this.Surface is null)
            {
                Surface? surface = this.ResolveSurfaceById();
                if (this._subscribedSurface is not null && !ReferenceEquals(this._subscribedSurface, surface))
                {
                    this._renderer?.ClearSurface(this._subscribedSurface.SurfaceId);
                }

                this.SubscribeSurface(surface);
                if (Dispatcher.UIThread.CheckAccess())
                {
                    this.ApplyRenderedSurface(surface);
                }
                else
                {
                    Dispatcher.UIThread.Post(() => this.ApplyRenderedSurface(surface));
                }
            }
        }
        else if (change.Property == HostServicesProperty)
        {
            this.ApplyHostServices(change.GetNewValue<IServiceProvider?>());
            this.UpdateSurfaceManagerSubscription();
            this.SubscribeSurface(this.EffectiveSurface);
        }
    }

    private A2UiRenderer EnsureRenderer()
    {
        if (this._renderer is not null)
        {
            return this._renderer;
        }

        A2UiRenderer renderer = new(
            CatalogRegistry.CreateDefault(),
            FunctionRegistry.CreateDefault(),
            rpcHandler: this._pendingRpcHandler,
            urlLauncher: AvaloniaUrlLauncher.Instance
        );
        this.AttachRendererEvents(renderer);
        this._renderer = renderer;
        return renderer;
    }

    private bool ApplyHostServices(IServiceProvider? services)
    {
        if (this._disposed || services is null || ReferenceEquals(this._appliedServiceProvider, services))
        {
            return false;
        }

        this._appliedServiceProvider = services;

        ILoggerFactory? loggerFactory = services.GetService<ILoggerFactory>();
        A2UiAvaloniaOptions? options = services.GetService<IOptions<A2UiAvaloniaOptions>>()?.Value;
        bool useDefaultStyles = options?.UseDefaultStyles ?? true;
        bool useComposerTheme = options?.UseComposerTheme ?? false;
        if (useDefaultStyles)
        {
            if (this._appliedDefaultStyles is null && !this.Styles.OfType<A2UiDefaultStyles>().Any())
            {
                this._appliedDefaultStyles = new A2UiDefaultStyles();
                this.Styles.Insert(0, this._appliedDefaultStyles);
            }
        }
        else if (this._appliedDefaultStyles is not null)
        {
            this.Styles.Remove(this._appliedDefaultStyles);
            this._appliedDefaultStyles = null;
        }

        if (useComposerTheme)
        {
            if (this._appliedComposerStyles is null && !this.Styles.OfType<A2UiComposerStyles>().Any())
            {
                this._appliedComposerStyles = new A2UiComposerStyles();
                this.Styles.Add(this._appliedComposerStyles);
            }
        }
        else if (this._appliedComposerStyles is not null)
        {
            this.Styles.Remove(this._appliedComposerStyles);
            this._appliedComposerStyles = null;
        }

        IA2UiImageLoader? imageLoader = services.GetService<IA2UiImageLoader>();
        CatalogRegistry catalog = services.GetService<CatalogRegistry>()
            ?? CatalogRegistry.CreateDefault(loggerFactory, options, imageLoader);
        IFunctionRegistry functionRegistry = services.GetService<IFunctionRegistry>()
            ?? FunctionRegistry.CreateDefault(loggerFactory);
        IUrlLauncher urlLauncher = services.GetService<IUrlLauncher>() ?? AvaloniaUrlLauncher.Instance;
        RpcHandler? rpcHandler = this._pendingRpcHandler ?? this._renderer?.RpcHandler ?? services.GetService<RpcHandler>();

        this.RebuildRenderer(catalog, functionRegistry, loggerFactory, urlLauncher, rpcHandler);

        if (this.EffectiveSurface is not null)
        {
            this.Refresh();
        }

        return true;
    }

    private void RebuildRenderer(
        CatalogRegistry catalog,
        IFunctionRegistry? functionRegistry,
        ILoggerFactory? loggerFactory,
        IUrlLauncher? urlLauncher,
        RpcHandler? rpcHandler = null
    )
    {
        RpcHandler? existingRpc = rpcHandler ?? this._renderer?.RpcHandler ?? this._pendingRpcHandler;
        if (this._renderer is not null)
        {
            this.DetachRendererEvents(this._renderer);
            this._renderer.Dispose();
        }

        this._renderer = new A2UiRenderer(
            catalog,
            functionRegistry,
            loggerFactory,
            existingRpc,
            urlLauncher
        );
        this.AttachRendererEvents(this._renderer);
    }

    private void AttachRendererEvents(A2UiRenderer renderer)
    {
        renderer.UserAction += this.OnUserAction;
        renderer.DataModelChanged += this.OnDataModelChanged;
        renderer.ErrorReported += this.OnErrorReported;
        renderer.RpcSettled += this.OnRpcSettled;
    }

    private void DetachRendererEvents(A2UiRenderer renderer)
    {
        renderer.UserAction -= this.OnUserAction;
        renderer.DataModelChanged -= this.OnDataModelChanged;
        renderer.ErrorReported -= this.OnErrorReported;
        renderer.RpcSettled -= this.OnRpcSettled;
    }

    private Surface? ResolveSurfaceById()
    {
        if (string.IsNullOrEmpty(this.SurfaceId))
        {
            return null;
        }

        SurfaceManager? manager = this._appliedServiceProvider?.GetService<SurfaceManager>()
            ?? GetHostServices(this)?.GetService<SurfaceManager>();
        return manager?.GetSurface(this.SurfaceId);
    }

    private void UpdateSurfaceManagerSubscription()
    {
        SurfaceManager? target = this.Surface is null && !string.IsNullOrEmpty(this.SurfaceId)
            ? (this._appliedServiceProvider?.GetService<SurfaceManager>() ?? GetHostServices(this)?.GetService<SurfaceManager>())
            : null;

        if (ReferenceEquals(this._subscribedManager, target))
        {
            return;
        }

        this.UnsubscribeSurfaceManager();
        if (target is not null)
        {
            target.SurfaceCreated += this.OnManagedSurfaceCreated;
            target.SurfaceDeleted += this.OnManagedSurfaceDeleted;
            this._subscribedManager = target;
        }
    }

    private void UnsubscribeSurfaceManager()
    {
        if (this._subscribedManager is not null)
        {
            this._subscribedManager.SurfaceCreated -= this.OnManagedSurfaceCreated;
            this._subscribedManager.SurfaceDeleted -= this.OnManagedSurfaceDeleted;
            this._subscribedManager = null;
        }
    }

    private void OnManagedSurfaceCreated(object? sender, SurfaceCreatedEventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => this.OnManagedSurfaceCreated(sender, e));
            return;
        }

        if (
            this.Surface is not null
            || !string.Equals(e.Surface.SurfaceId, this.SurfaceId, StringComparison.Ordinal)
        )
        {
            return;
        }

        this.SubscribeSurface(e.Surface);
        this.Refresh();
    }

    private void OnManagedSurfaceDeleted(object? sender, SurfaceDeletedEventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => this.OnManagedSurfaceDeleted(sender, e));
            return;
        }

        if (
            this.Surface is not null
            || !string.Equals(e.Surface.SurfaceId, this.SurfaceId, StringComparison.Ordinal)
        )
        {
            return;
        }

        this._renderer?.ClearSurface(e.Surface.SurfaceId);
        this.UnsubscribeSurface();
        this.Content = null;
    }

    private void SubscribeSurface(Surface? surface)
    {
        if (this._disposed || ReferenceEquals(this._subscribedSurface, surface))
        {
            return;
        }

        this.UnsubscribeSurface();
        if (surface is not null)
        {
            surface.Changed += this.OnSurfaceChanged;
            this._subscribedSurface = surface;
        }
    }

    private void UnsubscribeSurface()
    {
        if (this._subscribedSurface is not null)
        {
            this._subscribedSurface.Changed -= this.OnSurfaceChanged;
            this._subscribedSurface = null;
        }
    }

    private void OnSurfaceChanged(object? sender, EventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        this.Refresh();
    }

    private void OnRpcSettled(Surface surface)
    {
        if (this._disposed)
        {
            return;
        }

        this.Refresh();
    }

    /// <summary>
    /// Re-renders the surface while preserving keyboard focus and preventing re-entrant render passes.
    /// </summary>
    private void RenderAndRestoreFocus(Surface surface)
    {
        if (this._disposed)
        {
            return;
        }

        if (this._isRendering)
        {
            this._renderPending = true;
            return;
        }

        this._isRendering = true;
        try
        {
            // Save the currently focused element (may be a TextBox inside the surface)
            TopLevel? topLevel = TopLevel.GetTopLevel(this);
            IInputElement? focused = topLevel?.FocusManager?.GetFocusedElement();

            Control? rendered = this.EnsureRenderer().Render(surface);
            if (!ReferenceEquals(this.Content, rendered))
            {
                if (rendered is not null)
                {
                    RenderContext.DetachFromParent(rendered);
                }

                this.Content = rendered;
            }

            // Restore focus only if focus was actually lost during re-parenting, preserving
            // caret position and IME state on an active TextBox during data-model updates.
            if (
                focused is InputElement focusable
                && !ReferenceEquals(topLevel?.FocusManager?.GetFocusedElement(), focused)
            )
            {
                focusable.Focus();
            }
        }
        finally
        {
            this._isRendering = false;
        }

        // If a data model change requested a re-render while we were busy,
        // do a single follow-up render now that the first one is complete.
        if (this._renderPending)
        {
            this._renderPending = false;
            this.RenderAndRestoreFocus(surface);
        }
    }

    private void ApplyRenderedSurface(Surface? surface)
    {
        if (this._disposed)
        {
            return;
        }

        Control? rendered = surface is null ? null : this.EnsureRenderer().Render(surface);
        if (!ReferenceEquals(this.Content, rendered))
        {
            if (rendered is not null)
            {
                RenderContext.DetachFromParent(rendered);
            }

            this.Content = rendered;
        }
    }

    private void OnUserAction(object? sender, Core.Actions.UserActionEventArgs e)
    {
        this.UserAction?.Invoke(this, e);

        if (this.UserActionCommand is { } command && command.CanExecute(e))
        {
            command.Execute(e);
        }

        this.RaiseEvent(new UserActionRoutedEventArgs(UserActionEvent, e, this));
    }

    private void OnDataModelChanged(object? sender, DataModelChangedEventArgs e)
    {
        this.DataModelChanged?.Invoke(this, e);
        this.Refresh();
    }

    private void OnErrorReported(object? sender, RendererToAgentMessage e) => this.ErrorReported?.Invoke(this, e);
}
