namespace Blazejewicz.A2Ui.Composer.Avalonia;

/// <summary>
/// Browser WebAssembly <c>[JSImport]</c> implementation of <see cref="IComposerBridgeTransport"/>
/// for Avalonia WASM hosts.
/// </summary>
/// <param name="moduleUrl">
/// Relative or absolute URL to <c>a2ui-composer-bridge.js</c> resolved from <c>_framework/dotnet.js</c>.
/// Defaults to <c>"../js/a2ui-composer-bridge.js"</c>.
/// </param>
public sealed class AvaloniaComposerBridgeTransport(string moduleUrl = "../js/a2ui-composer-bridge.js")
    : IComposerBridgeTransport
{
    private readonly string _moduleUrl = string.IsNullOrWhiteSpace(moduleUrl)
        ? throw new ArgumentException("Module URL must not be empty.", nameof(moduleUrl))
        : moduleUrl;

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

        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("AvaloniaComposerBridgeTransport is supported only on browser WebAssembly.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        await BrowserComposerBridgeInterop.EnsureImportedAsync(this._moduleUrl).ConfigureAwait(false);
        BrowserComposerBridgeInterop.SetInboundHandler(onInboundMessageJson);
        BrowserComposerBridgeInterop.Attach(
            allowedOrigins.ToArray(),
            maxInboundMessageBytes,
            BrowserComposerBridgeInterop.DispatchInbound
        );
    }

    /// <inheritdoc />
    public async ValueTask PostMessageAsync(string messageJson, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messageJson);
        if (this._disposed)
        {
            return;
        }

        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("AvaloniaComposerBridgeTransport is supported only on browser WebAssembly.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        await BrowserComposerBridgeInterop.EnsureImportedAsync(this._moduleUrl).ConfigureAwait(false);
        BrowserComposerBridgeInterop.PostMessage(messageJson);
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

        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("AvaloniaComposerBridgeTransport is supported only on browser WebAssembly.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        await BrowserComposerBridgeInterop.EnsureImportedAsync(this._moduleUrl).ConfigureAwait(false);
        BrowserComposerBridgeInterop.ReportSurfaceResize(contentReady, explicitHeight, explicitWidth);
    }

    /// <inheritdoc />
    public async ValueTask SetDocumentThemeAsync(string theme, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(theme);
        if (this._disposed)
        {
            return;
        }

        if (!OperatingSystem.IsBrowser())
        {
            throw new PlatformNotSupportedException("AvaloniaComposerBridgeTransport is supported only on browser WebAssembly.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        await BrowserComposerBridgeInterop.EnsureImportedAsync(this._moduleUrl).ConfigureAwait(false);
        BrowserComposerBridgeInterop.SetTheme(theme);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return ValueTask.CompletedTask;
        }

        this._disposed = true;
        if (OperatingSystem.IsBrowser())
        {
            BrowserComposerBridgeInterop.TryDetach();
            BrowserComposerBridgeInterop.SetInboundHandler(null);
        }

        return ValueTask.CompletedTask;
    }
}
