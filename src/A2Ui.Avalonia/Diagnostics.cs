using System.Diagnostics;

namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Centralized <see cref="ActivitySource"/> instance for <see cref="A2UiRenderer"/> (<c>A2Ui.Avalonia.Renderer</c>).
/// </summary>
internal static class Diagnostics
{
    public static readonly ActivitySource RendererSource = new(
        name: A2UiAvaloniaTelemetry.RendererActivitySourceName,
        version: typeof(Diagnostics).Assembly.GetName().Version?.ToString() ?? "0.0.0"
    );
}
