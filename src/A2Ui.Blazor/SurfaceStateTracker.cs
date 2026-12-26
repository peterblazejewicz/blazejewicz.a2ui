using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Tracks surface mutations and deletion, coalescing rapid streaming updates
/// into a single scheduled Blazor render pass.
/// </summary>
public sealed class SurfaceStateTracker : IDisposable
{
    private readonly SurfaceManager? _surfaceManager;
    private readonly Surface _surface;
    private readonly Action _scheduleRender;
    private int _renderScheduled;
    private int _disposed;

    /// <summary>
    /// Initializes a new <see cref="SurfaceStateTracker"/> bound to <paramref name="surface"/>.
    /// </summary>
    /// <param name="surface">The active surface to track.</param>
    /// <param name="scheduleRender">Callback invoked (at most once per burst) when the surface requires re-rendering.</param>
    /// <param name="surfaceManager">Optional surface manager for lifecycle and mutation event subscriptions.</param>
    public SurfaceStateTracker(
        Surface surface,
        Action scheduleRender,
        SurfaceManager? surfaceManager = null
    )
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(scheduleRender);

        this._surface = surface;
        this._scheduleRender = scheduleRender;
        this._surfaceManager = surfaceManager;

        if (this._surfaceManager is not null)
        {
            this._surfaceManager.DataModelUpdated += this.OnDataModelUpdated;
            this._surfaceManager.ComponentsUpdated += this.OnComponentsUpdated;
            this._surfaceManager.SurfaceDeleted += this.OnSurfaceDeleted;
        }
        else
        {
            this._surface.Changed += this.OnSurfaceChanged;
        }
    }

    /// <summary>Gets whether the tracked surface has been deleted from its <see cref="SurfaceManager"/>.</summary>
    public bool IsDeleted { get; private set; }

    /// <summary>
    /// Marks the surface as needing a re-render (for example, after local data-model write-back or RPC settlement)
    /// and coalesces rapid updates into a single scheduled callback.
    /// </summary>
    public void NotifyChanged()
    {
        if (Volatile.Read(ref this._disposed) != 0)
        {
            return;
        }

        this.CoalesceRender();
    }

    /// <summary>
    /// Resets the coalescing gate immediately before the host executes a render pass so subsequent
    /// mutations schedule a follow-up render.
    /// </summary>
    public void BeginRenderPass() => Interlocked.Exchange(ref this._renderScheduled, 0);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref this._disposed, 1) != 0)
        {
            return;
        }

        if (this._surfaceManager is not null)
        {
            this._surfaceManager.DataModelUpdated -= this.OnDataModelUpdated;
            this._surfaceManager.ComponentsUpdated -= this.OnComponentsUpdated;
            this._surfaceManager.SurfaceDeleted -= this.OnSurfaceDeleted;
        }
        else
        {
            this._surface.Changed -= this.OnSurfaceChanged;
        }
    }

    private void OnDataModelUpdated(object? sender, DataModelUpdatedEventArgs e)
    {
        if (!ReferenceEquals(e.Surface, this._surface) && e.Surface.SurfaceId != this._surface.SurfaceId)
        {
            return;
        }

        this.NotifyChanged();
    }

    private void OnComponentsUpdated(object? sender, ComponentsUpdatedEventArgs e)
    {
        if (!ReferenceEquals(e.Surface, this._surface) && e.Surface.SurfaceId != this._surface.SurfaceId)
        {
            return;
        }

        this.NotifyChanged();
    }

    private void OnSurfaceDeleted(object? sender, SurfaceDeletedEventArgs e)
    {
        if (e.Surface.SurfaceId != this._surface.SurfaceId)
        {
            return;
        }

        this.IsDeleted = true;
        this.NotifyChanged();
    }

    private void OnSurfaceChanged(object? sender, EventArgs e) => this.NotifyChanged();

    private void CoalesceRender()
    {
        if (Interlocked.Exchange(ref this._renderScheduled, 1) == 0)
        {
            this._scheduleRender();
        }
    }
}
