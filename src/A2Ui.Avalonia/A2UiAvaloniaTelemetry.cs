namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Public OpenTelemetry instrumentation identifiers for <c>Blazejewicz.A2Ui.Avalonia</c>.
/// </summary>
public static class A2UiAvaloniaTelemetry
{
    /// <summary>
    /// Name of the <see cref="System.Diagnostics.ActivitySource"/> used for Avalonia renderer tracing (<c>"A2Ui.Avalonia.Renderer"</c>).
    /// </summary>
    public const string RendererActivitySourceName = "A2Ui.Avalonia.Renderer";

    /// <summary>
    /// Name of the <see cref="System.Diagnostics.ActivitySource"/> used for AG-UI event bridge tracing (<c>"A2Ui.Avalonia.Bridge"</c>).
    /// </summary>
    public const string BridgeActivitySourceName = "A2Ui.Avalonia.Bridge";
}
