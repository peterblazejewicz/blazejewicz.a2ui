using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Avalonia;

internal static partial class RendererLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Cannot detach control from unknown parent type {ParentTypeName}"
    )]
    public static partial void CannotDetachFromUnknownParent(ILogger logger, string parentTypeName);

    [LoggerMessage(
        EventId = 11,
        Level = LogLevel.Debug,
        Message = "Render component {ComponentId} (type={ComponentType}, parent={ParentComponentId})"
    )]
    public static partial void RenderComponent(
        ILogger logger,
        string componentId,
        string componentType,
        string parentComponentId
    );

    [LoggerMessage(
        EventId = 12,
        Level = LogLevel.Warning,
        Message = "Unknown component type rendered as fallback: id={ComponentId}, type={ComponentType}"
    )]
    public static partial void UnknownComponentTypeRendered(ILogger logger, string componentId, string componentType);

    [LoggerMessage(
        EventId = 13,
        Level = LogLevel.Debug,
        Message = "Template instantiated: {ComponentId} (template={TemplateType}) × {InstanceCount}"
    )]
    public static partial void TemplateInstantiated(
        ILogger logger,
        string componentId,
        string templateType,
        int instanceCount
    );

    [LoggerMessage(
        EventId = 14,
        Level = LogLevel.Warning,
        Message = "Cyclic reference detected for component '{ComponentId}' in surface '{SurfaceId}'"
    )]
    public static partial void CyclicReferenceDetected(
        ILogger logger,
        string componentId,
        string surfaceId
    );
}
