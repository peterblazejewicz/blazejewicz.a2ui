using System.Collections.Frozen;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Validates and dispatches <see cref="ComponentAction"/> events and function calls
/// through an <see cref="IA2UiEvaluationContext"/>.
/// </summary>
public static class ActionDispatcher
{
    /// <summary>
    /// Dispatches <paramref name="action"/> for <paramref name="component"/>, validating event names,
    /// <c>userMessage</c> types, and context entries, and translating evaluation, catalog, or JSON errors
    /// into <see cref="RendererError"/> reports.
    /// </summary>
    /// <param name="component">The component that triggered the action.</param>
    /// <param name="action">The action descriptor to validate and dispatch.</param>
    /// <param name="context">The evaluation context supplying resolution, dispatch, logging, and error reporting.</param>
    /// <param name="userActivation">
    /// <see langword="true"/> when triggered by a user gesture; <see langword="false"/> when invoked programmatically.
    /// </param>
    public static void Dispatch(
        A2UiComponent component,
        ComponentAction action,
        IA2UiEvaluationContext context,
        bool userActivation = true
    )
    {
        try
        {
            if (action.Event is { } actionEvent)
            {
                if (string.IsNullOrEmpty(actionEvent.Name))
                {
                    context.ReportRendererError(
                        new RendererError
                        {
                            Code = A2UiErrorCodes.InvalidAction,
                            Message = "Action event 'name' must be a non-empty string.",
                            SurfaceId = context.Surface.SurfaceId,
                        }
                    );
                    return;
                }

                string? userMessage = null;
                if (actionEvent.UserMessage is not null)
                {
                    JsonElement? userMsgEl = ResolveActionJsonElement(actionEvent.UserMessage, context);
                    if (userMsgEl is { ValueKind: not (JsonValueKind.String or JsonValueKind.Null) })
                    {
                        context.ReportRendererError(
                            new RendererError
                            {
                                Code = A2UiErrorCodes.InvalidAction,
                                Message = "Action event 'userMessage' must evaluate to a string.",
                                SurfaceId = context.Surface.SurfaceId,
                            }
                        );
                        return;
                    }

                    userMessage = userMsgEl is { ValueKind: JsonValueKind.String } strEl ? strEl.GetString() : null;
                }

                IReadOnlyDictionary<string, JsonElement> payload = ResolveContext(actionEvent.Context, context);
                string? catalogId = component.CatalogId;
                if (string.IsNullOrEmpty(catalogId))
                {
                    catalogId = string.IsNullOrEmpty(context.Surface.CatalogId) ? null : context.Surface.CatalogId;
                }

                context.FireUserAction(
                    new UserActionEventArgs
                    {
                        SurfaceId = context.Surface.SurfaceId,
                        ComponentId = component.Id,
                        ActionName = actionEvent.Name,
                        Context = payload,
                        CatalogId = catalogId,
                        UserMessage = userMessage,
                    }
                );
            }
            else if (action.FunctionCall is { } fnCall)
            {
                context.InvokeActionFunction(fnCall, userActivation);
            }
            else
            {
                context.ReportRendererError(
                    new RendererError
                    {
                        Code = A2UiErrorCodes.InvalidAction,
                        Message = "ComponentAction has neither 'event' nor 'functionCall' set — spec requires exactly one.",
                        SurfaceId = context.Surface.SurfaceId,
                    }
                );
            }
        }
        catch (Exception ex) when (ex is A2UiEvaluationException or A2UiCatalogException or JsonException)
        {
            if (context.Logger is not null)
            {
                ActionDispatcherLog.ActionInvocationFailed(context.Logger, component.Id, ex);
            }

            RendererError error = ex switch
            {
                A2UiEvaluationException evalEx when !string.IsNullOrEmpty(evalEx.FunctionCallId) =>
                    new RendererError
                    {
                        Code = A2UiErrorCodes.ExpressionError,
                        FunctionCallId = evalEx.FunctionCallId,
                        Message = evalEx.Message,
                    },
                A2UiEvaluationException evalEx => new RendererError
                {
                    Code = evalEx.ErrorCode,
                    Message = evalEx.Message,
                    SurfaceId = context.Surface.SurfaceId,
                },
                _ => new RendererError
                {
                    Code = A2UiErrorCodes.ExecutionError,
                    Message = ex.Message,
                    SurfaceId = context.Surface.SurfaceId,
                },
            };

            context.ReportRendererError(error);
        }
    }

    private static IReadOnlyDictionary<string, JsonElement> ResolveContext(
        Dictionary<string, DynamicValue>? contextSpec,
        IA2UiEvaluationContext context
    )
    {
        if (contextSpec is null || contextSpec.Count == 0)
        {
            return FrozenDictionary<string, JsonElement>.Empty;
        }

        Dictionary<string, JsonElement> resolved = new(contextSpec.Count, StringComparer.Ordinal);
        foreach ((string key, DynamicValue dynVal) in contextSpec)
        {
            try
            {
                resolved[key] = ResolveActionJsonElement(dynVal, context) ?? DataModel.NullElement;
            }
            catch (Exception ex) when (ex is A2UiEvaluationException or A2UiCatalogException or JsonException)
            {
                throw new A2UiEvaluationException(
                    $"Action event context entry '{key}' is invalid: {ex.Message}",
                    (ex as A2UiEvaluationException)?.FunctionCallId,
                    ex
                )
                {
                    ErrorCode = ex is A2UiEvaluationException evalEx ? evalEx.ErrorCode : A2UiErrorCodes.ExpressionError,
                };
            }
        }

        return resolved;
    }

    private static JsonElement? ResolveActionJsonElement(DynamicValue? value, IA2UiEvaluationContext context) =>
        context.ResolveJsonElement(value, FunctionCallerRole.RendererAction);
}

internal static partial class ActionDispatcherLog
{
    [LoggerMessage(
        EventId = 15,
        Level = LogLevel.Warning,
        Message = "Failed to evaluate action for component '{ComponentId}'"
    )]
    public static partial void ActionInvocationFailed(
        ILogger logger,
        string componentId,
        Exception exception
    );
}
