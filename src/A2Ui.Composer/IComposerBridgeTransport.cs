namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Platform-specific transport that connects <see cref="ComposerBridgeSession"/> to the browser's
/// <c>window.postMessage</c> channel, theme attributes, and surface resize reporting.
/// </summary>
public interface IComposerBridgeTransport : IAsyncDisposable
{
    /// <summary>
    /// Attaches the origin-validated inbound message listener before
    /// <see cref="ComposerMessageTypes.RendererReady"/> is emitted.
    /// </summary>
    /// <param name="allowedOrigins">Normalized HTTP(S) embedding origins allowed to send messages.</param>
    /// <param name="maxInboundMessageBytes">Maximum UTF-8 byte length accepted for an inbound JSON string.</param>
    /// <param name="onInboundMessageJson">Callback invoked for each accepted inbound message JSON string.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    ValueTask InitializeAsync(
        IReadOnlyList<string> allowedOrigins,
        int maxInboundMessageBytes,
        Func<string, ValueTask> onInboundMessageJson,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Sends a serialized bridge message JSON string to the verified parent window origin.
    /// </summary>
    /// <param name="messageJson">Serialized <see cref="ComposerBridgeMessage"/> JSON string.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    ValueTask PostMessageAsync(string messageJson, CancellationToken cancellationToken = default);

    /// <summary>
    /// Emits a <see cref="ComposerMessageTypes.SurfaceResize"/> message with the given readiness flag and
    /// optional explicit content dimensions.
    /// </summary>
    /// <param name="contentReady">Whether rendered content has settled and the height may be committed.</param>
    /// <param name="explicitHeight">Optional explicit content height in CSS pixels.</param>
    /// <param name="explicitWidth">Optional explicit content width in CSS pixels.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    ValueTask ReportSurfaceResizeAsync(
        bool contentReady,
        int? explicitHeight = null,
        int? explicitWidth = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Applies the active theme (<c>"light"</c> or <c>"dark"</c>) to the host document root.
    /// </summary>
    /// <param name="theme">Normalized theme name (<c>"light"</c> or <c>"dark"</c>).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    ValueTask SetDocumentThemeAsync(string theme, CancellationToken cancellationToken = default);
}
