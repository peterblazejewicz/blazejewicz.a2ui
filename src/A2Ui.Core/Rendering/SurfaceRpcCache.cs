namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Thread-safe per-surface cache for settled and in-flight asynchronous RPC function evaluations,
/// bounded with FIFO eviction.
/// </summary>
public sealed class SurfaceRpcCache
{
    private const int MaxEntries = 256;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (bool HasError, string? Value)> _settled = new(StringComparer.Ordinal);
    private readonly Queue<string> _fifo = new();
    private readonly HashSet<string> _inFlight = new(StringComparer.Ordinal);

    /// <summary>
    /// Attempts to retrieve a previously settled RPC evaluation result.
    /// </summary>
    /// <param name="key">The canonical cache key representing the catalog, function name, and resolved arguments.</param>
    /// <param name="hasError">When returning <see langword="true"/>, indicates whether the settled RPC call failed.</param>
    /// <param name="value">When returning <see langword="true"/>, the cached string result (or <see langword="null"/> on error or null return).</param>
    /// <returns><see langword="true"/> if a settled entry exists for <paramref name="key"/>; otherwise, <see langword="false"/>.</returns>
    public bool TryGetSettled(string key, out bool hasError, out string? value)
    {
        lock (this._gate)
        {
            if (this._settled.TryGetValue(key, out (bool HasError, string? Value) entry))
            {
                hasError = entry.HasError;
                value = entry.Value;
                return true;
            }

            hasError = false;
            value = null;
            return false;
        }
    }

    /// <summary>
    /// Marks <paramref name="key"/> as currently in flight if it is not already tracked as in flight.
    /// </summary>
    /// <param name="key">The canonical cache key.</param>
    /// <returns><see langword="true"/> if this caller transitioned the key to in flight; <see langword="false"/> if a call is already in flight.</returns>
    public bool TryMarkInFlight(string key)
    {
        lock (this._gate)
        {
            return this._inFlight.Add(key);
        }
    }

    /// <summary>
    /// Records the settled outcome for <paramref name="key"/>, removing any in-flight marker and evicting the oldest entry if the cache is full.
    /// </summary>
    /// <param name="key">The canonical cache key.</param>
    /// <param name="hasError">Whether the RPC evaluation completed with an error.</param>
    /// <param name="value">The resolved string value, or <see langword="null"/> if the call errored or returned null.</param>
    public void Settle(string key, bool hasError, string? value)
    {
        lock (this._gate)
        {
            this._inFlight.Remove(key);
            if (!this._settled.ContainsKey(key))
            {
                if (this._fifo.Count >= MaxEntries)
                {
                    string oldest = this._fifo.Dequeue();
                    this._settled.Remove(oldest);
                }

                this._fifo.Enqueue(key);
            }

            this._settled[key] = (hasError, value);
        }
    }

    /// <summary>
    /// Removes the in-flight marker for <paramref name="key"/> without settling a cached value (for example, after cancellation or transport failure).
    /// </summary>
    /// <param name="key">The canonical cache key.</param>
    public void RemoveInFlight(string key)
    {
        lock (this._gate)
        {
            this._inFlight.Remove(key);
        }
    }
}
