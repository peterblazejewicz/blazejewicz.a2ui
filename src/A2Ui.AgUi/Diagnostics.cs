using System.Diagnostics;

namespace Blazejewicz.A2Ui.AgUi;

/// <summary>
/// Centralized <see cref="ActivitySource"/> instance for <see cref="AgentEventBridge"/> (<c>A2Ui.AgUi</c>).
/// </summary>
internal static class Diagnostics
{
    public static readonly ActivitySource BridgeSource = new(
        name: A2UiAgUiTelemetry.ActivitySourceName,
        version: typeof(Diagnostics).Assembly.GetName().Version?.ToString() ?? "0.0.0"
    );
}
