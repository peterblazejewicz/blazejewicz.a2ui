using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Composer.Avalonia;

/// <summary>
/// Avalonia host view that binds a <see cref="ComposerBridgeSession"/> to one or more
/// <see cref="A2UiSurface"/> controls, applies light/dark theme switches, and reports
/// measured layout height via <see cref="ComposerBridgeSession.ReportLayoutReadyAsync"/>.
/// </summary>
public sealed class A2UiComposerHost : UserControl, IDisposable, IAsyncDisposable
{
    private readonly ComposerBridgeSession _session;
    private readonly StackPanel _surfacePanel = new() { Spacing = 8 };
    private readonly Dictionary<string, A2UiSurface> _surfaces = new(StringComparer.Ordinal);
    private bool _disposed;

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

        foreach (A2UiSurface host in this._surfaces.Values)
        {
            this.DetachAndDispose(host);
        }

        this._surfaces.Clear();
        this._surfacePanel.Children.Clear();
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        this.Dispose();
        return ValueTask.CompletedTask;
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
            if (Application.Current is { } app)
            {
                app.RequestedThemeVariant = e.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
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
                host = new A2UiSurface { Surface = surface };
                host.UserAction += this.OnUserAction;
                host.DataModelChanged += this.OnDataModelChanged;
                this._surfaces[surface.SurfaceId] = host;
                this._surfacePanel.Children.Add(host);
            }
            else if (!ReferenceEquals(host.Surface, surface))
            {
                host.Surface = surface;
            }
        }
    }

    private void MeasureAndReportResize()
    {
        if (this._disposed)
        {
            return;
        }

        this.SyncSurfaces();
        double availableWidth = this.Bounds.Width > 0 ? this.Bounds.Width : double.PositiveInfinity;
        this._surfacePanel.Measure(new Size(availableWidth, double.PositiveInfinity));
        int height = Math.Max(1, (int)Math.Ceiling(Math.Max(this._surfacePanel.DesiredSize.Height, this._surfacePanel.Bounds.Height)));
        int? width = this.Bounds.Width > 0 ? (int)Math.Ceiling(this.Bounds.Width) : null;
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
