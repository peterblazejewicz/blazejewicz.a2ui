namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Dispatches UI-bound work onto the host platform's UI thread or synchronization context.
/// </summary>
public interface IUiDispatcher
{
    /// <summary>
    /// Determines whether the caller is currently executing on the UI thread.
    /// </summary>
    /// <returns><see langword="true"/> if on the UI thread; otherwise, <see langword="false"/>.</returns>
    bool CheckAccess();

    /// <summary>
    /// Queues an action for asynchronous execution on the UI thread without waiting for completion.
    /// </summary>
    /// <param name="action">The action to execute on the UI thread.</param>
    void Post(Action action);

    /// <summary>
    /// Executes an asynchronous delegate on the UI thread and returns a task representing its completion.
    /// </summary>
    /// <param name="action">The asynchronous delegate to execute on the UI thread.</param>
    /// <returns>A task representing the queued operation.</returns>
    Task InvokeAsync(Func<Task> action);
}
