namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Configuration options for <see cref="AgentEventBridge"/>.
/// </summary>
public sealed class AgentEventBridgeOptions
{
    /// <summary>
    /// Gets the set of AG-UI tool call names processed as A2UI message payloads.
    /// Defaults to <c>render_ui</c> and <c>update_surface</c> (ordinal comparison).
    /// </summary>
    public HashSet<string> A2UiToolNames { get; } = new(["render_ui", "update_surface"], StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the bounded channel capacity for buffering incoming AG-UI events.
    /// Must be greater than zero. Defaults to <c>1024</c>.
    /// </summary>
    public int ChannelCapacity
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, 0);
            field = value;
        }
    } = 1024;
}
