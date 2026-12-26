using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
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

    private A2UiRenderer _renderer;
    private IServiceProvider? _appliedServiceProvider;
    private Surface? _subscribedSurface;
    private bool _isRendering;
    private bool _renderPending;
    private bool _disposed;

    /// <summary>Initializes a new instance with default catalog and function registries.</summary>
    public A2UiSurface()
        : this(CatalogRegistry.CreateDefault(), FunctionRegistry.CreateDefault()) { }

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
        this._renderer = new A2UiRenderer(catalog, functionRegistry, loggerFactory);
        this.AttachRendererEvents(this._renderer);

        // Load default component styles (typography, card, button variants).
        // Consuming apps override these via Application-level styles.
        this.Styles.Add(
            new global::Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://Blazejewicz.A2Ui.Avalonia"))
            {
                Source = new Uri("avares://Blazejewicz.A2Ui.Avalonia/Themes/A2UiDefaultStyles.axaml"),
            }
        );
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

    /// <summary>Gets or sets an optional command executed when a rendered component emits a user action.</summary>
    public ICommand? UserActionCommand
    {
        get => this.GetValue(UserActionCommandProperty);
        set => this.SetValue(UserActionCommandProperty, value);
    }

    /// <summary>Gets or sets the optional RPC handler for bidirectional function invocation.</summary>
    public RpcHandler? RpcHandler
    {
        get => this._renderer.RpcHandler;
        set => this._renderer.RpcHandler = value;
    }

    /// <summary>Raised when a user interacts with a rendered component (e.g., button click).</summary>
    public event EventHandler<Core.Actions.UserActionEventArgs>? UserAction;

    /// <summary>Raised when a user interacts with a rendered component (e.g., button click).</summary>
    public event EventHandler<UserActionEventArgs>? UserActionFired;

    /// <summary>Raised when the data model is mutated via two-way binding.</summary>
    public event EventHandler<DataModelChangedEventArgs>? DataModelChanged;

    /// <summary>Raised when a renderer error occurs (e.g. invalid action or action failure).</summary>
    public event EventHandler<RendererToAgentMessage>? ErrorReported;

    /// <summary>
    /// Re-create the internal renderer with logging enabled.
    /// Call this from code-behind after the XAML parameterless constructor
    /// to wire logging from the application's DI container.
    /// </summary>
    public void SetLoggerFactory(ILoggerFactory loggerFactory)
    {
        if (this._disposed)
        {
            return;
        }

        this.RebuildRenderer(
            CatalogRegistry.CreateDefault(loggerFactory),
            FunctionRegistry.CreateDefault(loggerFactory),
            loggerFactory,
            options: null,
            urlLauncher: null
        );
    }

    /// <summary>
    /// Re-render the current surface. Coalesces concurrent or off-thread requests onto <see cref="Dispatcher.UIThread"/>.
    /// </summary>
    public void Refresh()
    {
        if (this._disposed)
        {
            return;
        }

        Surface? surface = this.Surface;
        if (surface is null)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            this.RenderAndRestoreFocus(surface);
        }
        else
        {
            Dispatcher.UIThread.Post(() => this.RenderAndRestoreFocus(surface));
        }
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
        this.UnsubscribeSurface();
        this.DetachRendererEvents(this._renderer);
        this._renderer.Dispose();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (this._disposed)
        {
            return;
        }

        this.SubscribeSurface(this.Surface);
        this.ApplyHostServices(GetHostServices(this));
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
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
            // Clear the renderer's control cache for the old surface so that
            // stale controls (with closures over the old Surface/DataModel)
            // are not reused when a new surface is created with the same ID.
            Surface? oldSurface = change.GetOldValue<Surface?>();
            if (oldSurface is not null)
            {
                this._renderer.ClearSurface(oldSurface.SurfaceId);
            }

            Surface? surface = change.GetNewValue<Surface?>();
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
        else if (change.Property == HostServicesProperty)
        {
            this.ApplyHostServices(change.GetNewValue<IServiceProvider?>());
        }
    }

    private void ApplyHostServices(IServiceProvider? services)
    {
        if (this._disposed || services is null || ReferenceEquals(this._appliedServiceProvider, services))
        {
            return;
        }

        this._appliedServiceProvider = services;

        ILoggerFactory? loggerFactory = services.GetService<ILoggerFactory>();
        A2UiAvaloniaOptions? options = services.GetService<IOptions<A2UiAvaloniaOptions>>()?.Value;
        CatalogRegistry catalog = services.GetService<CatalogRegistry>()
            ?? CatalogRegistry.CreateDefault(loggerFactory, options);
        IFunctionRegistry functionRegistry = services.GetService<IFunctionRegistry>()
            ?? FunctionRegistry.CreateDefault(loggerFactory);
        IUrlLauncher? urlLauncher = services.GetService<IUrlLauncher>();

        this.RebuildRenderer(catalog, functionRegistry, loggerFactory, options, urlLauncher);

        if (this.Surface is not null)
        {
            this.Refresh();
        }
    }

    private void RebuildRenderer(
        CatalogRegistry catalog,
        IFunctionRegistry? functionRegistry,
        ILoggerFactory? loggerFactory,
        A2UiAvaloniaOptions? options,
        IUrlLauncher? urlLauncher
    )
    {
        RpcHandler? existingRpc = this._renderer.RpcHandler;
        this.DetachRendererEvents(this._renderer);
        this._renderer.Dispose();

        this._renderer = new A2UiRenderer(
            catalog,
            functionRegistry,
            loggerFactory,
            existingRpc,
            options,
            urlLauncher
        );
        this.AttachRendererEvents(this._renderer);
    }

    private void AttachRendererEvents(A2UiRenderer renderer)
    {
        renderer.UserAction += this.OnUserAction;
        renderer.UserActionFired += this.OnUserActionFired;
        renderer.DataModelChanged += this.OnDataModelChanged;
        renderer.ErrorReported += this.OnErrorReported;
    }

    private void DetachRendererEvents(A2UiRenderer renderer)
    {
        renderer.UserAction -= this.OnUserAction;
        renderer.UserActionFired -= this.OnUserActionFired;
        renderer.DataModelChanged -= this.OnDataModelChanged;
        renderer.ErrorReported -= this.OnErrorReported;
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

            Control? rendered = this._renderer.Render(surface);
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

        Control? rendered = surface is null ? null : this._renderer.Render(surface);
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

    private void OnUserActionFired(object? sender, UserActionEventArgs e) => this.UserActionFired?.Invoke(this, e);

    private void OnDataModelChanged(object? sender, DataModelChangedEventArgs e) => this.DataModelChanged?.Invoke(this, e);

    private void OnErrorReported(object? sender, RendererToAgentMessage e) => this.ErrorReported?.Invoke(this, e);
}
