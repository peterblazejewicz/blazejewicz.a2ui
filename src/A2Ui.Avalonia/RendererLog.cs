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
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Resolve exceeded max depth ({MaxDepth}), returning null"
    )]
    public static partial void ResolveExceededMaxDepth(ILogger logger, int maxDepth);

    [LoggerMessage(
        EventId = 3,
        Level = LogLevel.Warning,
        Message = "Failed to deserialize array element for function arg"
    )]
    public static partial void FailedToDeserializeArrayElement(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Warning,
        Message = "FunctionCall '{FunctionName}' encountered but no function registry configured"
    )]
    public static partial void NoFunctionRegistryForCall(ILogger logger, string functionName);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Warning,
        Message = "Failed to deserialize arg '{ArgName}' for function '{FunctionName}'"
    )]
    public static partial void FailedToDeserializeFunctionArg(
        ILogger logger,
        string argName,
        string functionName,
        Exception exception
    );

    [LoggerMessage(EventId = 6, Level = LogLevel.Warning, Message = "Failed to deserialize formatString 'value' arg")]
    public static partial void FailedToDeserializeFormatStringArg(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 7, Level = LogLevel.Warning, Message = "Failed to parse formatString template")]
    public static partial void FailedToParseFormatStringTemplate(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 8,
        Level = LogLevel.Warning,
        Message = "ResolveExpressionToken exceeded max depth ({MaxDepth})"
    )]
    public static partial void ExpressionTokenExceededMaxDepth(ILogger logger, int maxDepth);

    [LoggerMessage(
        EventId = 9,
        Level = LogLevel.Warning,
        Message = "Expression function '{FunctionName}' encountered but no function registry configured"
    )]
    public static partial void NoFunctionRegistryForExpression(ILogger logger, string functionName);

    [LoggerMessage(EventId = 10, Level = LogLevel.Warning, Message = "Failed to update data model at path '{Path}'")]
    public static partial void FailedToUpdateDataModel(ILogger logger, string path, Exception exception);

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

    [LoggerMessage(
        EventId = 15,
        Level = LogLevel.Warning,
        Message = "Failed to evaluate button action for component '{ComponentId}'"
    )]
    public static partial void ActionInvocationFailed(
        ILogger logger,
        string componentId,
        Exception exception
    );
}
