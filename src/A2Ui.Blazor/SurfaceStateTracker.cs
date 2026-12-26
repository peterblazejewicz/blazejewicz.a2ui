using System.Collections.Concurrent;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Tracks surface mutations and per-node RFC 6901 JSON Pointer read dependencies,
/// coalescing rapid streaming updates into a single scheduled Blazor render pass.
/// </summary>
public sealed class SurfaceStateTracker : IDisposable
{
    private readonly SurfaceManager? _surfaceManager;
    private readonly Surface _surface;
    private readonly Action _scheduleRender;
    private readonly ConcurrentDictionary<string, HashSet<string>> _nodeReads = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, long> _nodeDirtyGeneration = new(StringComparer.Ordinal);
    private int _renderScheduled;
    private long _generation;
    private int _disposed;

    /// <summary>
    /// Initializes a new <see cref="SurfaceStateTracker"/> bound to <paramref name="surface"/>.
    /// </summary>
    /// <param name="surface">The active surface to track.</param>
    /// <param name="scheduleRender">Callback invoked (at most once per burst) when the surface requires re-rendering.</param>
    /// <param name="surfaceManager">Optional surface manager for path-scoped <see cref="SurfaceManager.DataModelUpdated"/> filtering.</param>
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

    /// <summary>Gets the monotonically increasing mutation generation counter for this surface.</summary>
    public long Generation => Interlocked.Read(ref this._generation);

    /// <summary>Gets whether the tracked surface has been deleted from its <see cref="SurfaceManager"/>.</summary>
    public bool IsDeleted { get; private set; }

    /// <summary>
    /// Records the normalized RFC 6901 JSON Pointer paths read while rendering the node identified by <paramref name="nodeKey"/>.
    /// </summary>
    /// <param name="nodeKey">Stable key identifying the rendered node instance.</param>
    /// <param name="paths">The set of normalized JSON Pointer paths read during the node's render pass.</param>
    public void RegisterNodeReads(string nodeKey, IReadOnlySet<string> paths)
    {
        ArgumentException.ThrowIfNullOrEmpty(nodeKey);
        ArgumentNullException.ThrowIfNull(paths);
        this._nodeReads[nodeKey] = paths.Count == 0 ? [] : new HashSet<string>(paths, StringComparer.Ordinal);
    }

    /// <summary>Removes read tracking state for a node that has been disposed or unmounted.</summary>
    /// <param name="nodeKey">Stable key identifying the rendered node instance.</param>
    public void UnregisterNode(string nodeKey)
    {
        if (string.IsNullOrEmpty(nodeKey))
        {
            return;
        }

        this._nodeReads.TryRemove(nodeKey, out _);
        this._nodeDirtyGeneration.TryRemove(nodeKey, out _);
    }

    /// <summary>
    /// Determines whether the node identified by <paramref name="nodeKey"/> has been invalidated
    /// since <paramref name="lastRenderedGeneration"/>.
    /// </summary>
    /// <param name="nodeKey">Stable key identifying the rendered node instance.</param>
    /// <param name="lastRenderedGeneration">The tracker <see cref="Generation"/> recorded on the node's last render.</param>
    /// <returns><see langword="true"/> if the node must re-render; otherwise, <see langword="false"/>.</returns>
    public bool IsNodeDirty(string nodeKey, long lastRenderedGeneration)
    {
        if (string.IsNullOrEmpty(nodeKey))
        {
            return true;
        }

        if (!this._nodeDirtyGeneration.TryGetValue(nodeKey, out long dirtyGen))
        {
            return false;
        }

        return dirtyGen > lastRenderedGeneration;
    }

    /// <summary>
    /// Marks the entire surface as dirty (for example, after local data-model write-back or RPC settlement)
    /// and coalesces a render notification.
    /// </summary>
    /// <param name="changedPath">Optional normalized RFC 6901 JSON Pointer that changed; <see langword="null"/> invalidates all nodes.</param>
    public void NotifyChanged(string? changedPath = null)
    {
        if (Volatile.Read(ref this._disposed) != 0)
        {
            return;
        }

        this.MarkDirty(changedPath);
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

        this._nodeReads.Clear();
        this._nodeDirtyGeneration.Clear();
    }

    private void OnDataModelUpdated(object? sender, DataModelUpdatedEventArgs e)
    {
        if (!ReferenceEquals(e.Surface, this._surface) && e.Surface.SurfaceId != this._surface.SurfaceId)
        {
            return;
        }

        this.NotifyChanged(e.Path);
    }

    private void OnComponentsUpdated(object? sender, ComponentsUpdatedEventArgs e)
    {
        if (!ReferenceEquals(e.Surface, this._surface) && e.Surface.SurfaceId != this._surface.SurfaceId)
        {
            return;
        }

        this.NotifyChanged(changedPath: null);
    }

    private void OnSurfaceDeleted(object? sender, SurfaceDeletedEventArgs e)
    {
        if (e.Surface.SurfaceId != this._surface.SurfaceId)
        {
            return;
        }

        this.IsDeleted = true;
        this.NotifyChanged(changedPath: null);
    }

    private void OnSurfaceChanged(object? sender, EventArgs e) => this.NotifyChanged(changedPath: null);

    private void MarkDirty(string? changedPath)
    {
        long gen = Interlocked.Increment(ref this._generation);
        bool invalidateAll = string.IsNullOrEmpty(changedPath) || changedPath == "/";

        foreach ((string nodeKey, HashSet<string> reads) in this._nodeReads)
        {
            if (invalidateAll || reads.Count == 0 || PathsOverlap(reads, changedPath!))
            {
                this._nodeDirtyGeneration[nodeKey] = gen;
            }
        }
    }

    private void CoalesceRender()
    {
        if (Interlocked.Exchange(ref this._renderScheduled, 1) == 0)
        {
            this._scheduleRender();
        }
    }

    private static bool PathsOverlap(HashSet<string> reads, string changedPath)
    {
        foreach (string readPath in reads)
        {
            if (string.IsNullOrEmpty(readPath) || readPath == "/")
            {
                return true;
            }

            if (string.Equals(readPath, changedPath, StringComparison.Ordinal))
            {
                return true;
            }

            // Ancestor or descendant JSON Pointer overlap.
            if (IsPointerPrefix(readPath, changedPath) || IsPointerPrefix(changedPath, readPath))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPointerPrefix(string prefix, string path) =>
        path.Length > prefix.Length
        && path.StartsWith(prefix, StringComparison.Ordinal)
        && path[prefix.Length] == '/';
}
