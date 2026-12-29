using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Composer.Avalonia;

/// <summary>
/// Avalonia host view that binds a <see cref="ComposerBridgeSession"/> to one or more
/// <see cref="A2UiSurface"/> controls, applies light/dark theme switches, renders zero-layout-shift
/// <see cref="ComposerMessageTypes.HighlightComponent"/> adorners, and reports measured layout height
/// via <see cref="ComposerBridgeSession.ReportLayoutReadyAsync"/>.
/// </summary>
public sealed class A2UiComposerHost : UserControl, IDisposable
{
    private static readonly IBrush s_fallbackFocusBrush = new SolidColorBrush(Color.Parse("#0F6CBD"));
    private static readonly IBrush s_fallbackLabelBackgroundBrush = new SolidColorBrush(Color.Parse("#0F6CBD"));
    private static readonly IBrush s_fallbackLabelForegroundBrush = Brushes.White;

    private readonly ComposerBridgeSession _session;
    private readonly StackPanel _surfacePanel = new()
    {
        Spacing = 8,
        VerticalAlignment = VerticalAlignment.Top,
    };
    private readonly Dictionary<string, A2UiSurface> _surfaces = new(StringComparer.Ordinal);
    private Control? _highlightedTarget;
    private Surface? _highlightedSurface;
    private int _lastReportedHeight;
    private bool _isMeasuring;
    private bool _disposed;

    /// <summary>
    /// Gets the currently active highlight target, or <see langword="null"/> when no component is highlighted.
    /// </summary>
    public ComposerHighlightEventArgs? ActiveHighlight { get; private set; }

    /// <summary>
    /// Initializes a new instance of <see cref="A2UiComposerHost"/> bound to <paramref name="session"/>.
    /// </summary>
    /// <param name="session">The Composer bridge session driving active surfaces.</param>
    /// <param name="serviceProvider">Optional DI service provider attached via <see cref="A2UiSurface.HostServicesProperty"/>.</param>
    public A2UiComposerHost(ComposerBridgeSession session, IServiceProvider? serviceProvider = null)
    {
        this._session = session ?? throw new ArgumentNullException(nameof(session));
        this._session.AutoReportResizeOnRender = false;
        this.Content = this._surfacePanel;

        if (serviceProvider is not null)
        {
            A2UiSurface.SetHostServices(this, serviceProvider);
        }

        this._session.SurfacesChanged += this.OnSurfacesChanged;
        this._session.RenderCompleted += this.OnRenderCompleted;
        this._session.ThemeChanged += this.OnThemeChanged;
        this._session.HighlightRequested += this.OnHighlightRequested;
        this._surfacePanel.LayoutUpdated += this.OnSurfacePanelLayoutUpdated;

        this.SyncSurfaces();
    }

    /// <summary>
    /// Starts the underlying <see cref="ComposerBridgeSession"/> and emits <see cref="ComposerMessageTypes.RendererReady"/>.
    /// </summary>
    public ValueTask StartAsync(CancellationToken cancellationToken = default) =>
        this._session.StartAsync(cancellationToken);

    /// <inheritdoc />
    public void Dispose()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        this._session.SurfacesChanged -= this.OnSurfacesChanged;
        this._session.RenderCompleted -= this.OnRenderCompleted;
        this._session.ThemeChanged -= this.OnThemeChanged;
        this._session.HighlightRequested -= this.OnHighlightRequested;
        this._surfacePanel.LayoutUpdated -= this.OnSurfacePanelLayoutUpdated;

        this.ClearHighlight();

        foreach (A2UiSurface host in this._surfaces.Values)
        {
            this.DetachAndDispose(host);
        }

        this._surfaces.Clear();
        this._surfacePanel.Children.Clear();
    }

    private void OnSurfacesChanged(object? sender, EventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            this.SyncSurfaces();
        }
        else
        {
            Dispatcher.UIThread.Post(this.SyncSurfaces);
        }
    }

    private void OnRenderCompleted(object? sender, ComposerRenderCompletedEventArgs e)
    {
        if (this._disposed || !e.Succeeded)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            this.MeasureAndReportResize();
        }
        else
        {
            Dispatcher.UIThread.Post(this.MeasureAndReportResize);
        }
    }

    private void OnThemeChanged(object? sender, ComposerThemeChangedEventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        void Apply()
        {
            if (this._disposed)
            {
                return;
            }

            if (Application.Current is { } app)
            {
                app.RequestedThemeVariant = e.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
            }

            if (this.ActiveHighlight is { } active)
            {
                this.ApplyHighlight(active);
            }
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    private void OnHighlightRequested(object? sender, ComposerHighlightEventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        void Apply()
        {
            if (this._disposed)
            {
                return;
            }

            this.ApplyHighlight(e);
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    private void ApplyHighlight(ComposerHighlightEventArgs args)
    {
        this.ClearHighlight();

        if (string.IsNullOrEmpty(args.SurfaceId) || string.IsNullOrEmpty(args.ComponentId))
        {
            return;
        }

        if (!this._surfaces.TryGetValue(args.SurfaceId, out A2UiSurface? surfaceHost) || surfaceHost.Surface is null)
        {
            return;
        }

        Control? target = FindTargetByAutomationId(surfaceHost, args.ComponentId);
        if (target is null)
        {
            return;
        }

        IBrush focusBrush = ResolveBrush(surfaceHost, "A2UiColorStrokeFocusBrush", s_fallbackFocusBrush);
        IBrush labelBgBrush = ResolveBrush(surfaceHost, "A2UiColorBrandBgBrush", s_fallbackLabelBackgroundBrush);
        IBrush labelFgBrush = ResolveBrush(surfaceHost, "A2UiColorBrandFgBrush", s_fallbackLabelForegroundBrush);

        var adorner = new Grid
        {
            IsHitTestVisible = false,
            Children =
            {
                new Border
                {
                    BorderBrush = focusBrush,
                    BorderThickness = new Thickness(2),
                    Margin = new Thickness(-2),
                    CornerRadius = new CornerRadius(2),
                    IsHitTestVisible = false,
                },
            },
        };

        if (!string.IsNullOrEmpty(args.Label))
        {
            adorner.Children.Add(
                new Border
                {
                    Background = labelBgBrush,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 2),
                    Margin = new Thickness(0, -24, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = args.Label,
                        Foreground = labelFgBrush,
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        MaxWidth = 240,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        IsHitTestVisible = false,
                    },
                }
            );
        }

        AdornerLayer.SetIsClipEnabled(adorner, false);
        AdornerLayer.SetAdorner(target, adorner);

        this._highlightedTarget = target;
        this._highlightedSurface = surfaceHost.Surface;
        this.ActiveHighlight = new ComposerHighlightEventArgs(
            args.SurfaceId,
            args.ComponentId,
            string.IsNullOrEmpty(args.Label) ? null : args.Label
        );
    }

    private void ClearHighlight()
    {
        if (this._highlightedTarget is { } previous)
        {
            AdornerLayer.SetAdorner(previous, null);
            this._highlightedTarget = null;
        }

        this._highlightedSurface = null;
        this.ActiveHighlight = null;
    }

    private static IBrush ResolveBrush(Control surfaceHost, string resourceKey, IBrush fallback)
    {
        if (surfaceHost.TryFindResource(resourceKey, surfaceHost.ActualThemeVariant, out object? value) && value is IBrush brush)
        {
            return brush;
        }

        if (Application.Current is { } app
            && app.TryFindResource(resourceKey, app.ActualThemeVariant, out object? appValue)
            && appValue is IBrush appBrush)
        {
            return appBrush;
        }

        return fallback;
    }

    private static Control? FindTargetByAutomationId(A2UiSurface surfaceHost, string componentId)
    {
        foreach (Control control in surfaceHost.GetVisualDescendants().OfType<Control>())
        {
            if (string.Equals(AutomationProperties.GetAutomationId(control), componentId, StringComparison.Ordinal))
            {
                return control;
            }
        }

        foreach (Control control in surfaceHost.GetLogicalDescendants().OfType<Control>())
        {
            if (string.Equals(AutomationProperties.GetAutomationId(control), componentId, StringComparison.Ordinal))
            {
                return control;
            }
        }

        return null;
    }

    private void SyncSurfaces()
    {
        IReadOnlyList<Surface> active = this._session.GetActiveSurfaces();
        var activeIds = new HashSet<string>(active.Count, StringComparer.Ordinal);
        foreach (Surface surface in active)
        {
            activeIds.Add(surface.SurfaceId);
        }

        foreach (string existingId in this._surfaces.Keys.ToArray())
        {
            if (!activeIds.Contains(existingId))
            {
                A2UiSurface removed = this._surfaces[existingId];
                if (this._highlightedSurface is not null && ReferenceEquals(removed.Surface, this._highlightedSurface))
                {
                    this.ClearHighlight();
                }

                this._surfaces.Remove(existingId);
                this._surfacePanel.Children.Remove(removed);
                this.DetachAndDispose(removed);
            }
        }

        for (int i = 0; i < active.Count; i++)
        {
            Surface surface = active[i];
            if (!this._surfaces.TryGetValue(surface.SurfaceId, out A2UiSurface? host))
            {
                host = new A2UiSurface();
                host.UserAction += this.OnUserAction;
                host.DataModelChanged += this.OnDataModelChanged;
                this._surfaces[surface.SurfaceId] = host;
                this._surfacePanel.Children.Add(host);
                host.Surface = surface;
            }
            else if (!ReferenceEquals(host.Surface, surface))
            {
                if (this._highlightedSurface is not null && ReferenceEquals(host.Surface, this._highlightedSurface))
                {
                    this.ClearHighlight();
                }

                host.Surface = surface;
            }
        }
    }

    private void OnSurfacePanelLayoutUpdated(object? sender, EventArgs e)
    {
        if (this._disposed || this._isMeasuring || this._surfaces.Count == 0)
        {
            return;
        }

        double totalHeight = 0;
        int visibleCount = 0;
        foreach (Control child in this._surfacePanel.Children)
        {
            if (!child.IsVisible)
            {
                continue;
            }

            totalHeight += child.DesiredSize.Height;
            visibleCount++;
        }

        if (visibleCount > 1)
        {
            totalHeight += this._surfacePanel.Spacing * (visibleCount - 1);
        }

        int height = Math.Max(1, (int)Math.Ceiling(totalHeight));
        if (Math.Abs(height - this._lastReportedHeight) < 2)
        {
            return;
        }

        this._lastReportedHeight = height;
        int? width = this.Bounds.Width > 0 ? (int)Math.Ceiling(this.Bounds.Width) : null;
        _ = this._session.ReportLayoutReadyAsync(height, width);
    }

    private void MeasureAndReportResize()
    {
        if (this._disposed)
        {
            return;
        }

        this._isMeasuring = true;
        int height;
        int? width;
        try
        {
            this.SyncSurfaces();
            // Flush ContentPresenter updates on same-surface replacement, then invalidate so Measure runs unconstrained vertically.
            this.UpdateLayout();
            double availableWidth = this.Bounds.Width > 0 ? this.Bounds.Width : double.PositiveInfinity;
            this._surfacePanel.InvalidateMeasure();
            this._surfacePanel.Measure(new Size(availableWidth, double.PositiveInfinity));
            height = Math.Max(1, (int)Math.Ceiling(this._surfacePanel.DesiredSize.Height));
            this._lastReportedHeight = height;
            width = this.Bounds.Width > 0 ? (int)Math.Ceiling(this.Bounds.Width) : null;
        }
        finally
        {
            this._isMeasuring = false;
        }

        _ = this._session.ReportLayoutReadyAsync(height, width);
    }

    private void DetachAndDispose(A2UiSurface host)
    {
        host.UserAction -= this.OnUserAction;
        host.DataModelChanged -= this.OnDataModelChanged;
        host.Dispose();
    }

    private void OnUserAction(object? sender, UserActionEventArgs args) =>
        _ = this._session.NotifyUserActionAsync(args);

    private void OnDataModelChanged(object? sender, DataModelChangedEventArgs args) =>
        _ = this._session.NotifyDataModelChangedAsync(args);
}
