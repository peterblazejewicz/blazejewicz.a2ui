using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Blazor implementation of <see cref="IUiDispatcher"/> delegating callbacks to a component's
/// synchronization context (<c>ComponentBase.InvokeAsync</c>) or, when used as a scoped DI service
/// without an actively bound component, to the captured/current <see cref="SynchronizationContext"/>.
/// </summary>
public sealed class BlazorUiDispatcher : IUiDispatcher
{
    private readonly record struct BoundOwner(
        object Owner,
        Func<Action, Task> InvokeActionAsync,
        Func<Func<Task>, Task> InvokeTaskAsync,
        SynchronizationContext? OwningContext
    );

    private readonly Lock _bindingLock = new();
    private readonly List<BoundOwner> _boundOwners = [];
    private volatile Func<Action, Task>? _invokeActionAsync;
    private volatile Func<Func<Task>, Task>? _invokeTaskAsync;
    private volatile SynchronizationContext? _owningContext;
    private readonly SynchronizationContext? _fallbackContext;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new scoped, lazily bindable <see cref="BlazorUiDispatcher"/> suitable for
    /// DI registration alongside <c>AddA2UiAgUi</c>.
    /// </summary>
    /// <param name="logger">Optional logger used when a posted action throws.</param>
    public BlazorUiDispatcher(ILogger? logger = null)
    {
        this._fallbackContext = SynchronizationContext.Current;
        this._owningContext = this._fallbackContext;
        this._logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Initializes a new <see cref="BlazorUiDispatcher"/> bound directly to a component's
    /// <c>InvokeAsync</c> delegates.
    /// </summary>
    /// <param name="invokeActionAsync">Delegate executing a synchronous action on the Blazor renderer synchronization context.</param>
    /// <param name="invokeTaskAsync">Delegate executing an asynchronous action on the Blazor renderer synchronization context.</param>
    /// <param name="logger">Optional logger used when a posted action throws.</param>
    public BlazorUiDispatcher(
        Func<Action, Task> invokeActionAsync,
        Func<Func<Task>, Task> invokeTaskAsync,
        ILogger? logger = null
    )
    {
        this._invokeActionAsync = invokeActionAsync ?? throw new ArgumentNullException(nameof(invokeActionAsync));
        this._invokeTaskAsync = invokeTaskAsync ?? throw new ArgumentNullException(nameof(invokeTaskAsync));
        this._fallbackContext = SynchronizationContext.Current;
        this._owningContext = this._fallbackContext;
        this._logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Binds an active Blazor component owner to this dispatcher. The most recently bound active owner
    /// handles dispatches until unbound via <see cref="Unbind"/>.
    /// </summary>
    internal void Bind(object owner, Func<Action, Task> invokeActionAsync, Func<Func<Task>, Task> invokeTaskAsync)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(invokeActionAsync);
        ArgumentNullException.ThrowIfNull(invokeTaskAsync);

        SynchronizationContext? context = SynchronizationContext.Current;
        lock (this._bindingLock)
        {
            for (int i = this._boundOwners.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(this._boundOwners[i].Owner, owner))
                {
                    this._boundOwners.RemoveAt(i);
                    break;
                }
            }

            BoundOwner entry = new(owner, invokeActionAsync, invokeTaskAsync, context);
            this._boundOwners.Add(entry);
            this._invokeActionAsync = entry.InvokeActionAsync;
            this._invokeTaskAsync = entry.InvokeTaskAsync;
            this._owningContext = entry.OwningContext ?? this._fallbackContext;
        }
    }

    /// <summary>
    /// Releases a previously bound component owner, preventing disposed component retention and
    /// falling back to the previous remaining active owner or the ambient synchronization context.
    /// </summary>
    internal void Unbind(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        lock (this._bindingLock)
        {
            bool removed = false;
            for (int i = this._boundOwners.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(this._boundOwners[i].Owner, owner))
                {
                    this._boundOwners.RemoveAt(i);
                    removed = true;
                    break;
                }
            }

            if (!removed)
            {
                return;
            }

            if (this._boundOwners.Count > 0)
            {
                BoundOwner active = this._boundOwners[^1];
                this._invokeActionAsync = active.InvokeActionAsync;
                this._invokeTaskAsync = active.InvokeTaskAsync;
                this._owningContext = active.OwningContext ?? this._fallbackContext;
            }
            else
            {
                this._invokeActionAsync = null;
                this._invokeTaskAsync = null;
                this._owningContext = this._fallbackContext;
            }
        }
    }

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

        if (this._invokeTaskAsync is { } bound)
        {
            return bound(action);
        }

        if (this._owningContext is { } ctx && !ReferenceEquals(SynchronizationContext.Current, ctx))
        {
            TaskCompletionSource tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            ctx.Post(
                static state =>
                {
                    var (work, completion) = ((Func<Task>, TaskCompletionSource))state!;
                    _ = RunAsync(work, completion);
                },
                (action, tcs)
            );
            return tcs.Task;
        }

        return action();
    }

    private async Task PostCoreAsync(Action action)
    {
        try
        {
            if (this._invokeActionAsync is { } bound)
            {
                await bound(action).ConfigureAwait(false);
                return;
            }

            if (this._owningContext is { } ctx && !ReferenceEquals(SynchronizationContext.Current, ctx))
            {
                ctx.Post(
                    state =>
                    {
                        try
                        {
                            ((Action)state!)();
                        }
                        catch (OperationCanceledException)
                        {
                            // Normal teardown cancellation.
                        }
                        catch (Exception ex)
                        {
                            BlazorRendererLog.DispatcherActionFailed(this._logger, ex);
                        }
                    },
                    action
                );
                return;
            }

            action();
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

    private static async Task RunAsync(Func<Task> work, TaskCompletionSource tcs)
    {
        try
        {
            await work().ConfigureAwait(false);
            tcs.TrySetResult();
        }
        catch (OperationCanceledException ex)
        {
            tcs.TrySetCanceled(ex.CancellationToken);
        }
        catch (Exception ex)
        {
            tcs.TrySetException(ex);
        }
    }
}
