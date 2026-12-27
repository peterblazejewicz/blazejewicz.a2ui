using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Blazejewicz.A2Ui.Blazor.Services;

/// <summary>
/// Scoped service caching the single ES module import of <c>a2ui-interop.js</c> per circuit/WASM session
/// and centralizing Static SSR and disconnect-safe JS interop handling.
/// </summary>
/// <param name="jsRuntime">The Blazor JavaScript runtime.</param>
internal sealed class A2UiJsInterop(IJSRuntime jsRuntime) : IAsyncDisposable
{
    /// <summary>Relative static web asset path for the standalone A2UI interop ES module.</summary>
    internal const string ModulePath = "./_content/Blazejewicz.A2Ui.Blazor/js/a2ui-interop.js";

    private readonly IJSRuntime _jsRuntime = jsRuntime ?? throw new ArgumentNullException(nameof(jsRuntime));
    private Task<IJSObjectReference>? _moduleTask;
    private bool _disposed;

    public async ValueTask EnsureLoadedAsync(CancellationToken cancellationToken = default)
    {
        if (this._disposed)
        {
            return;
        }

        try
        {
            _ = await this.GetModuleAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException or TaskCanceledException)
        {
            // Safe no-op during Static SSR prerendering or after Blazor Server circuit disconnect.
        }
    }

    public ValueTask ShowModalAsync(ElementReference dialog, CancellationToken cancellationToken = default) =>
        this.InvokeVoidAsync("showModal", cancellationToken, dialog);

    public ValueTask CloseModalAsync(ElementReference dialog, CancellationToken cancellationToken = default) =>
        this.InvokeVoidAsync("closeModal", cancellationToken, dialog);

    public ValueTask OpenUrlAsync(string url, CancellationToken cancellationToken = default) =>
        this.InvokeVoidAsync("openUrl", cancellationToken, url);

    public async ValueTask<bool> ObserveWeightsAsync(ElementReference root, CancellationToken cancellationToken = default)
    {
        if (this._disposed)
        {
            return false;
        }

        try
        {
            IJSObjectReference module = await this.GetModuleAsync(cancellationToken).ConfigureAwait(false);
            if (this._disposed)
            {
                return false;
            }

            await module.InvokeVoidAsync("observeWeights", cancellationToken, root).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException or TaskCanceledException)
        {
            return false;
        }
    }

    public ValueTask UnobserveWeightsAsync(ElementReference root, CancellationToken cancellationToken = default) =>
        this.InvokeVoidAsync("unobserveWeights", cancellationToken, root);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        Task<IJSObjectReference>? moduleTask = this._moduleTask;
        this._moduleTask = null;
        if (moduleTask is null)
        {
            return;
        }

        try
        {
            IJSObjectReference module = await moduleTask.ConfigureAwait(false);
            await module.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException or TaskCanceledException or ObjectDisposedException)
        {
            // Circuit already disconnected or runtime unavailable during disposal.
        }
    }

    private async ValueTask InvokeVoidAsync(string method, CancellationToken cancellationToken, params object?[] args)
    {
        if (this._disposed)
        {
            return;
        }

        try
        {
            IJSObjectReference module = await this.GetModuleAsync(cancellationToken).ConfigureAwait(false);
            if (this._disposed)
            {
                return;
            }

            await module.InvokeVoidAsync(method, cancellationToken, args).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException or TaskCanceledException)
        {
            // Safe no-op during Static SSR prerendering or after Blazor Server circuit disconnect.
        }
    }

    private async Task<IJSObjectReference> GetModuleAsync(CancellationToken cancellationToken)
    {
        Task<IJSObjectReference>? task = this._moduleTask;
        if (task is null)
        {
            task = this._jsRuntime
                .InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath)
                .AsTask();
            this._moduleTask = task;
        }

        try
        {
            return await task.ConfigureAwait(false);
        }
        catch
        {
            // Clear failed task so SSR prerender failures do not poison subsequent interactive calls.
            if (ReferenceEquals(this._moduleTask, task))
            {
                this._moduleTask = null;
            }

            throw;
        }
    }
}
