using Microsoft.JSInterop;

namespace Blazejewicz.A2Ui.Composer.Blazor;

/// <summary>
/// Asynchronous <see cref="IJSRuntime"/> implementation of <see cref="IComposerBridgeTransport"/>
/// suitable for Blazor WebAssembly, Blazor Server, Auto, and Static SSR (gracefully no-ops before interactivity).
/// </summary>
/// <param name="jsRuntime">Asynchronous Blazor JS runtime.</param>
public sealed class BlazorComposerBridgeTransport(IJSRuntime jsRuntime) : IComposerBridgeTransport
{
    private const string ModulePath = "./_content/Blazejewicz.A2Ui.Composer.Blazor/js/a2ui-composer-blazor.js";

    private readonly IJSRuntime _jsRuntime = jsRuntime ?? throw new ArgumentNullException(nameof(jsRuntime));
    private IJSObjectReference? _module;
    private DotNetObjectReference<InboundCallbackAdapter>? _callbackRef;
    private bool _disposed;

    /// <inheritdoc />
    public async ValueTask InitializeAsync(
        IReadOnlyList<string> allowedOrigins,
        int maxInboundMessageBytes,
        Func<string, ValueTask> onInboundMessageJson,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(allowedOrigins);
        ArgumentNullException.ThrowIfNull(onInboundMessageJson);
        if (this._disposed)
        {
            return;
        }

        IJSObjectReference? module = await this.EnsureModuleAsync(cancellationToken).ConfigureAwait(false);
        if (module is null)
        {
            return;
        }

        this._callbackRef?.Dispose();
        this._callbackRef = DotNetObjectReference.Create(new InboundCallbackAdapter(onInboundMessageJson));

        await this.TryInvokeVoidAsync(
            module,
            "attach",
            cancellationToken,
            allowedOrigins,
            maxInboundMessageBytes,
            this._callbackRef
        ).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask PostMessageAsync(string messageJson, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messageJson);
        if (this._disposed)
        {
            return;
        }

        IJSObjectReference? module = await this.EnsureModuleAsync(cancellationToken).ConfigureAwait(false);
        if (module is not null)
        {
            await this.TryInvokeVoidAsync(module, "postMessage", cancellationToken, messageJson).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask ReportSurfaceResizeAsync(
        bool contentReady,
        int? explicitHeight = null,
        int? explicitWidth = null,
        CancellationToken cancellationToken = default
    )
    {
        if (this._disposed)
        {
            return;
        }

        IJSObjectReference? module = await this.EnsureModuleAsync(cancellationToken).ConfigureAwait(false);
        if (module is not null)
        {
            await this.TryInvokeVoidAsync(
                module,
                "reportSurfaceResize",
                cancellationToken,
                contentReady,
                explicitHeight,
                explicitWidth
            ).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask SetDocumentThemeAsync(string theme, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(theme);
        if (this._disposed)
        {
            return;
        }

        IJSObjectReference? module = await this.EnsureModuleAsync(cancellationToken).ConfigureAwait(false);
        if (module is not null)
        {
            await this.TryInvokeVoidAsync(module, "setTheme", cancellationToken, theme).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        if (this._module is { } module)
        {
            this._module = null;
            await this.TryInvokeVoidAsync(module, "detach", CancellationToken.None).ConfigureAwait(false);
            try
            {
                await module.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (IsDisconnectedOrCanceled(ex))
            {
                // Circuit or browser context already torn down.
            }
        }

        this._callbackRef?.Dispose();
        this._callbackRef = null;
    }

    private async ValueTask<IJSObjectReference?> EnsureModuleAsync(CancellationToken cancellationToken)
    {
        if (this._module is not null)
        {
            return this._module;
        }

        try
        {
            this._module = await this._jsRuntime
                .InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath)
                .ConfigureAwait(false);
            return this._module;
        }
        catch (Exception ex) when (IsDisconnectedOrCanceled(ex))
        {
            return null;
        }
    }

    private async ValueTask TryInvokeVoidAsync(
        IJSObjectReference module,
        string identifier,
        CancellationToken cancellationToken,
        params object?[] args
    )
    {
        try
        {
            await module.InvokeVoidAsync(identifier, cancellationToken, args).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsDisconnectedOrCanceled(ex))
        {
            // Ignore disconnects during prerender, navigation, or circuit teardown.
        }
    }

    private static bool IsDisconnectedOrCanceled(Exception ex) =>
        ex is JSDisconnectedException or InvalidOperationException or ObjectDisposedException or TaskCanceledException;

    private sealed class InboundCallbackAdapter(Func<string, ValueTask> handler)
    {
        [JSInvokable]
        public ValueTask OnInboundMessageAsync(string json) => handler(json);
    }
}
