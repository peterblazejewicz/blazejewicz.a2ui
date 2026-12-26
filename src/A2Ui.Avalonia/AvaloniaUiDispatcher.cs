using Avalonia.Threading;
using Blazejewicz.A2Ui.Core.Rendering;

namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// <see cref="IUiDispatcher"/> implementation backed by Avalonia's <see cref="Dispatcher.UIThread"/>.
/// </summary>
public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    /// <summary>
    /// Gets the shared singleton instance targeting <see cref="Dispatcher.UIThread"/>.
    /// </summary>
    public static AvaloniaUiDispatcher Instance { get; } = new();

    /// <inheritdoc />
    public bool CheckAccess() => Dispatcher.UIThread.CheckAccess();

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Dispatcher.UIThread.Post(action);
    }

    /// <inheritdoc />
    public Task InvokeAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Dispatcher.UIThread.InvokeAsync(action);
    }
}
