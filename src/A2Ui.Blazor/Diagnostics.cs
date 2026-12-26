using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Blazor;

/// <summary>
/// Centralized <see cref="ActivitySource"/> instance for <c>Blazejewicz.A2Ui.Blazor</c> (<c>A2Ui.Blazor.Renderer</c>).
/// </summary>
internal static class Diagnostics
{
    public static readonly ActivitySource RendererSource = new(
        name: A2UiBlazorTelemetry.ActivitySourceName,
        version: typeof(Diagnostics).Assembly.GetName().Version?.ToString() ?? "0.0.0"
    );
}

internal static partial class BlazorRendererLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Debug,
        Message = "Render Blazor component {ComponentId} (type={ComponentType})"
    )]
    public static partial void RenderComponent(ILogger logger, string componentId, string componentType);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Unknown component type rendered as fallback: id={ComponentId}, type={ComponentType}"
    )]
    public static partial void UnknownComponentTypeRendered(ILogger logger, string componentId, string componentType);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Cyclic reference detected for component '{ComponentId}' in surface '{SurfaceId}'"
    )]
    public static partial void CyclicReferenceDetected(ILogger logger, string componentId, string surfaceId);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Error,
        Message = "Exception in Blazor UI dispatcher action"
    )]
    public static partial void DispatcherActionFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Warning,
        Message = "Blocked unsafe URL in component '{ComponentId}'"
    )]
    public static partial void BlockedUnsafeUrl(ILogger logger, string componentId);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Warning,
        Message = "Rejected invalid SVG path in component '{ComponentId}'"
    )]
    public static partial void InvalidSvgPath(ILogger logger, string componentId);
}
