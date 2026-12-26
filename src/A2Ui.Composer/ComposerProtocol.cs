namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Constants and version pins for the A2UI Composer iframe bridge protocol.
/// </summary>
public static class ComposerProtocol
{
    /// <summary>
    /// Exact <c>a2ui-project/composer</c> commit that this preview bridge release was tested against.
    /// </summary>
    public const string TestedComposerCommit = "00a78e471b002deb2c9fa6a4e3e8fdc3db7deeee";

    /// <summary>
    /// Default maximum size (in UTF-8 bytes) accepted for a single inbound <c>postMessage</c> JSON payload.
    /// </summary>
    public const int DefaultMaxInboundMessageBytes = 1024 * 1024;
}

/// <summary>
/// Wire message type constants defined by the A2UI Composer bridge (<c>PreviewBridgeMessageType</c>).
/// </summary>
public static class ComposerMessageTypes
{
    // Renderer -> Host

    /// <summary>Sent by the renderer once message listeners are attached and it is ready to accept commands.</summary>
    public const string RendererReady = "RENDERER_READY";

    /// <summary>Sent in response to <see cref="GetCatalog"/> with the renderer's catalog schema(s).</summary>
    public const string A2UiCatalog = "A2UI_CATALOG";

    /// <summary>Sent in response to <see cref="GetDemos"/> with the host-supplied demo list.</summary>
    public const string Demos = "DEMOS";

    /// <summary>Sent in response to <see cref="GetComponentUsages"/> with example usages per component type.</summary>
    public const string ComponentUsages = "COMPONENT_USAGES";

    /// <summary>Sent when a <see cref="RenderA2Ui"/> batch succeeded.</summary>
    public const string RenderSuccess = "RENDER_SUCCESS";

    /// <summary>Sent when a <see cref="RenderA2Ui"/> batch failed validation or processing.</summary>
    public const string RenderError = "RENDER_ERROR";

    /// <summary>Reports the rendered content height and readiness state to Composer.</summary>
    public const string SurfaceResize = "SURFACE_RESIZE";

    /// <summary>Forwards a version-aware user action or RPC payload built by <c>A2UiActionSerializer</c>.</summary>
    public const string SendToServer = "SEND_TO_SERVER";

    /// <summary>Forwards renderer console output to Composer (reserved for future phases).</summary>
    public const string ConsoleLog = "CONSOLE_LOG";

    /// <summary>Requests clearing a blocking UI state in Composer (reserved for future phases).</summary>
    public const string ForceUnblock = "FORCE_UNBLOCK";

    /// <summary>Requests an MCP tool invocation via Composer (reserved for future phases).</summary>
    public const string McpRequest = "MCP_REQUEST";

    // Host -> Renderer

    /// <summary>Requests the renderer's catalog schema(s).</summary>
    public const string GetCatalog = "GET_CATALOG";

    /// <summary>Requests the renderer's demo definitions.</summary>
    public const string GetDemos = "GET_DEMOS";

    /// <summary>Requests example usages per component type.</summary>
    public const string GetComponentUsages = "GET_COMPONENT_USAGES";

    /// <summary>Delivers a batch of A2UI envelopes to render.</summary>
    public const string RenderA2Ui = "RENDER_A2UI";

    /// <summary>Sets the active light/dark theme.</summary>
    public const string SetTheme = "SET_THEME";

    /// <summary>Highlights a component by surface and component identifier.</summary>
    public const string HighlightComponent = "HIGHLIGHT_COMPONENT";

    /// <summary>Toggles Composer's blocking overlay state (reserved for future phases).</summary>
    public const string SetBlockingState = "SET_BLOCKING_STATE";

    /// <summary>Delivers an MCP tool response from Composer (reserved for future phases).</summary>
    public const string McpResponse = "MCP_RESPONSE";

    // Bidirectional

    /// <summary>Synchronizes surface data model changes in either direction.</summary>
    public const string DataModelChange = "DATA_MODEL_CHANGE";
}
