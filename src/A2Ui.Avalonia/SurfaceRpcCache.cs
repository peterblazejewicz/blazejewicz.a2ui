namespace Blazejewicz.A2Ui.Avalonia;

internal sealed class SurfaceRpcCache
{
    private const int MaxEntries = 256;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, (bool HasError, string? Value)> _settled = new(StringComparer.Ordinal);
    private readonly Queue<string> _fifo = new();
    private readonly HashSet<string> _inFlight = new(StringComparer.Ordinal);

    public bool TryGetSettled(string key, out bool hasError, out string? value)
    {
        lock (this._gate)
        {
            if (this._settled.TryGetValue(key, out var entry))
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

    public bool TryMarkInFlight(string key)
    {
        lock (this._gate)
        {
            return this._inFlight.Add(key);
        }
    }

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

    public void RemoveInFlight(string key)
    {
        lock (this._gate)
        {
            this._inFlight.Remove(key);
        }
    }
}
