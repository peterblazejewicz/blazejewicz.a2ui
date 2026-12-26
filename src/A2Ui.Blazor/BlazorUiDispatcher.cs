using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Blazor implementation of <see cref="IUiDispatcher"/> delegating callbacks to a component's
/// synchronization context (<c>ComponentBase.InvokeAsync</c>).
/// </summary>
/// <param name="invokeActionAsync">Delegate executing a synchronous action on the Blazor renderer synchronization context.</param>
/// <param name="invokeTaskAsync">Delegate executing an asynchronous action on the Blazor renderer synchronization context.</param>
/// <param name="logger">Optional logger used when a posted action throws.</param>
public sealed class BlazorUiDispatcher(
    Func<Action, Task> invokeActionAsync,
    Func<Func<Task>, Task> invokeTaskAsync,
    ILogger? logger = null
) : IUiDispatcher
{
    private readonly Func<Action, Task> _invokeActionAsync =
        invokeActionAsync ?? throw new ArgumentNullException(nameof(invokeActionAsync));
    private readonly Func<Func<Task>, Task> _invokeTaskAsync =
        invokeTaskAsync ?? throw new ArgumentNullException(nameof(invokeTaskAsync));
    private readonly SynchronizationContext? _owningContext = SynchronizationContext.Current;
    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    /// <inheritdoc />
    public bool CheckAccess() =>
        this._owningContext is not null && ReferenceEquals(SynchronizationContext.Current, this._owningContext);

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _ = this.PostCoreAsync(action);
    }

    /// <inheritdoc />
    public Task InvokeAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return this._invokeTaskAsync(action);
    }

    private async Task PostCoreAsync(Action action)
    {
        try
        {
            await this._invokeActionAsync(action).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Normal teardown cancellation.
        }
        catch (Exception ex)
        {
            BlazorRendererLog.DispatcherActionFailed(this._logger, ex);
        }
    }
}
