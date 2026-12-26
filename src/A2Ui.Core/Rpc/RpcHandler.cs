using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.Core.Rpc;

/// <summary>
/// Manages catalog function definitions and bidirectional Remote Procedure Calls (RPC)
/// between the renderer and the agent per A2UI Protocol v1.0.
/// </summary>
/// <param name="functionRegistry">Optional function registry used to evaluate nested basic catalog functions.</param>
/// <param name="transport">Optional transport used to send outbound <see cref="RendererToAgentMessage"/> payloads.</param>
/// <param name="loggerFactory">Optional logger factory for structured diagnostics.</param>
public sealed partial class RpcHandler(
    IFunctionRegistry? functionRegistry = null,
    IRendererMessageTransport? transport = null,
    ILoggerFactory? loggerFactory = null
) : IDisposable, IAsyncDisposable
{
    private const int MaxStructuralDepth = 50;
    private const int MaxExpressionDepth = 100;
    private const string IndexOutOfScopeMessage = "@index function can only be evaluated inside a collection template iteration scope.";
    private static readonly ExpressionParser s_expressionParser = new();
    private static readonly JsonElement s_nullElement = CreateNullElement();
    private readonly ILogger _logger = (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<RpcHandler>();
    private readonly IRendererMessageTransport? _transport = transport;
    private readonly ConcurrentDictionary<string, FunctionDefinition> _functions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _registeredCatalogIds = new(StringComparer.Ordinal);
    private readonly IFunctionRegistry _functionRegistry = functionRegistry ?? FunctionRegistry.CreateDefault(loggerFactory);
    private readonly ConcurrentDictionary<
        string,
        (string? SurfaceId, TaskCompletionSource<FunctionResponse> Tcs)
    > _pendingAgentCalls = new(StringComparer.Ordinal);
    private readonly Lock _subscriptionsLock = new();
    private readonly List<Subscription> _subscriptions = [];
    private SurfaceManager? _surfaceManager;
    private volatile bool _disposed;

    /// <summary>
    /// Event raised when an outbound message (e.g. <see cref="CallAgentFunction"/>) must be sent to the agent asynchronously.
    /// </summary>
    public event Func<RendererToAgentMessage, Task>? MessageOutboundAsync;

    /// <summary>
    /// Event raised when an outbound message must be sent to the agent synchronously.
    /// </summary>
    public event Action<RendererToAgentMessage>? MessageOutbound;

    /// <summary>
    /// Registers a known catalog identifier so calls targeting unregistered catalogs can be distinguished from unknown functions.
    /// </summary>
    /// <param name="catalogId">The catalog identifier to register.</param>
    public void RegisterCatalog(string catalogId)
    {
        if (!string.IsNullOrEmpty(catalogId))
        {
            this._registeredCatalogIds[catalogId] = 0;
        }
    }

    /// <summary>
    /// Attempts to retrieve a registered function definition by name.
    /// </summary>
    public bool TryGetFunction(string name, [NotNullWhen(true)] out FunctionDefinition? definition) =>
        this._functions.TryGetValue(name, out definition);

    /// <summary>
    /// Registers a function definition with the RPC handler.
    /// </summary>
    /// <param name="definition">The function definition to register.</param>
    /// <param name="validateCatalogConstraints">Whether to enforce static catalog schema constraints.</param>
    public void RegisterFunction(FunctionDefinition definition, bool validateCatalogConstraints = true)
    {
        if (validateCatalogConstraints)
        {
            definition.Validate();
        }

        this._functions[definition.Name] = definition;
        if (!string.IsNullOrEmpty(definition.CatalogId))
        {
            this._registeredCatalogIds[definition.CatalogId] = 0;
            this._functions[$"{definition.CatalogId}:{definition.Name}"] = definition;
        }
    }

    /// <summary>
    /// Registers multiple function definitions.
    /// </summary>
    /// <param name="definitions">Collection of function definitions.</param>
    public void RegisterFunctions(IEnumerable<FunctionDefinition> definitions)
    {
        foreach (var def in definitions)
        {
            this.RegisterFunction(def);
        }
    }

    /// <summary>
    /// Registers all built-in A2UI Basic Catalog functions as local implementations.
    /// </summary>
    /// <param name="catalogId">Optional catalog ID to associate with the definitions.</param>
    public void RegisterBuiltInFunctions(string? catalogId = null)
    {
        var registry = FunctionRegistry.CreateDefault();
        void Reg(string name, string returnType, bool requiresUserActivation = false)
        {
            this.RegisterFunction(new FunctionDefinition
            {
                Name = name,
                CatalogId = catalogId,
                ReturnType = returnType,
                AllowedCallers = AllowedCallers.RendererOnly,
                RequiresUserActivation = requiresUserActivation,
                Implementation = args => registry.Evaluate(name, args),
            });
        }

        Reg("formatNumber", "string");
        Reg("formatCurrency", "string");
        Reg("formatDate", "string");
        Reg("pluralize", "string");
        Reg("and", "boolean");
        Reg("or", "boolean");
        Reg("not", "boolean");
        Reg("required", "validationResult");
        Reg("email", "validationResult");
        Reg("regex", "validationResult");
        Reg("length", "validationResult");
        Reg("numeric", "validationResult");
        Reg("openUrl", "void", requiresUserActivation: true);
    }

    /// <summary>
    /// Attaches this RPC handler to a <see cref="SurfaceManager"/>, wiring surface deletion cancellation,
    /// inbound <see cref="CallRendererFunction"/> execution, and inbound <see cref="FunctionResponse"/> correlation.
    /// </summary>
    /// <param name="surfaceManager">The surface manager to attach to.</param>
    /// <returns>An <see cref="IDisposable"/> subscription that detaches all event handlers when disposed.</returns>
    public IDisposable AttachTo(SurfaceManager surfaceManager)
    {
        ArgumentNullException.ThrowIfNull(surfaceManager);

        EventHandler<SurfaceDeletedEventArgs> onSurfaceDeleted = this.OnSurfaceDeleted;
        EventHandler<A2UiOperation.AgentFunctionResponse> onAgentFunctionResponseReceived =
            this.OnAgentFunctionResponseReceived;
        EventHandler<A2UiOperation.CallRendererFunction> onCallRendererFunctionReceived =
            this.OnCallRendererFunctionReceived;

        Subscription subscription;
        lock (this._subscriptionsLock)
        {
            ObjectDisposedException.ThrowIf(this._disposed, this);
            surfaceManager.SurfaceDeleted += onSurfaceDeleted;
            surfaceManager.AgentFunctionResponseReceived += onAgentFunctionResponseReceived;
            surfaceManager.CallRendererFunctionReceived += onCallRendererFunctionReceived;
            this._surfaceManager = surfaceManager;
            subscription = new Subscription(
                this,
                surfaceManager,
                onSurfaceDeleted,
                onAgentFunctionResponseReceived,
                onCallRendererFunctionReceived
            );
            this._subscriptions.Add(subscription);
        }

        return subscription;
    }

    private void OnSurfaceDeleted(object? sender, SurfaceDeletedEventArgs e)
    {
        _ = sender;
        this.CancelSurfaceCalls(e.Surface.SurfaceId);
    }

    private void OnAgentFunctionResponseReceived(object? sender, A2UiOperation.AgentFunctionResponse op)
    {
        _ = sender;
        this.HandleAgentFunctionResponse(
            new FunctionResponse
            {
                FunctionCallId = op.FunctionCallId,
                Value = op.Value,
                Error = op.Error,
            }
        );
    }

    private void OnCallRendererFunctionReceived(object? sender, A2UiOperation.CallRendererFunction op)
    {
        _ = sender;
        var call = new CallRendererFunction
        {
            SurfaceId = op.SurfaceId,
            FunctionCallId = op.FunctionCallId,
            CallFunction = op.CallFunction,
        };

        if (this.HasAsyncImplementation(call.CallFunction))
        {
            _ = this.ExecuteAndDispatchInboundAsync(call);
            return;
        }

        RendererToAgentMessage response = this.HandleCallRendererFunction(call);
        this.DispatchOutboundSync(response);
    }

    private bool HasAsyncImplementation(FunctionCallValue callFunction)
    {
        string funcName = callFunction.Call;
        if (!string.IsNullOrEmpty(callFunction.CatalogId))
        {
            return this._registeredCatalogIds.ContainsKey(callFunction.CatalogId)
                && this._functions.TryGetValue($"{callFunction.CatalogId}:{funcName}", out FunctionDefinition? scopedDef)
                && scopedDef.AsyncImplementation is not null;
        }

        return this._functions.TryGetValue(funcName, out FunctionDefinition? def)
            && def.AsyncImplementation is not null;
    }

    private async Task ExecuteAndDispatchInboundAsync(CallRendererFunction call)
    {
        try
        {
            RendererToAgentMessage response = await this.HandleCallRendererFunctionAsync(call)
                .ConfigureAwait(false);
            await this.DispatchOutboundResponseAsync(response).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.OutboundDispatchFailed(this._logger, call.CallFunction.Call, call.FunctionCallId, ex);
        }
    }

    private void DispatchOutboundSync(RendererToAgentMessage response)
    {
        if (this._transport is { } transport)
        {
            this.SendViaTransportObserved(transport, response);
        }

        this.MessageOutbound?.Invoke(response);
        if (this.MessageOutboundAsync is { } asyncHandlers)
        {
            foreach (Delegate d in asyncHandlers.GetInvocationList())
            {
                this.ObserveOutboundTask(((Func<RendererToAgentMessage, Task>)d)(response), response);
            }
        }
    }

    private async Task DispatchOutboundResponseAsync(RendererToAgentMessage response)
    {
        if (this._transport is { } transport)
        {
            try
            {
                await transport.SendAsync(response).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.TransportSendFailed(this._logger, GetFunctionCallId(response), ex);
            }
        }

        this.MessageOutbound?.Invoke(response);
        if (this.MessageOutboundAsync is { } asyncHandlers)
        {
            Delegate[] invocationList = asyncHandlers.GetInvocationList();
            var tasks = new Task[invocationList.Length];
            for (int i = 0; i < invocationList.Length; i++)
            {
                tasks[i] = ((Func<RendererToAgentMessage, Task>)invocationList[i])(response);
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
    }

    private void SendViaTransportObserved(IRendererMessageTransport transport, RendererToAgentMessage message)
    {
        try
        {
            ValueTask sendTask = transport.SendAsync(message);
            if (!sendTask.IsCompletedSuccessfully)
            {
                _ = this.AwaitTransportSendAsync(sendTask, message);
            }
        }
        catch (Exception ex)
        {
            Log.TransportSendFailed(this._logger, GetFunctionCallId(message), ex);
        }
    }

    private async Task AwaitTransportSendAsync(ValueTask sendTask, RendererToAgentMessage message)
    {
        try
        {
            await sendTask.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.TransportSendFailed(this._logger, GetFunctionCallId(message), ex);
        }
    }

    private void ObserveOutboundTask(Task task, RendererToAgentMessage message)
    {
        if (task.IsCompletedSuccessfully)
        {
            return;
        }

        _ = this.AwaitOutboundHandlerAsync(task, message);
    }

    private async Task AwaitOutboundHandlerAsync(Task task, RendererToAgentMessage message)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.TransportSendFailed(this._logger, GetFunctionCallId(message), ex);
        }
    }

    private static string? GetFunctionCallId(RendererToAgentMessage message) =>
        message.RendererFunctionResponse?.FunctionCallId ?? message.CallAgentFunction?.FunctionCallId;

    private void RemoveSubscription(Subscription subscription)
    {
        lock (this._subscriptionsLock)
        {
            this._subscriptions.Remove(subscription);
            if (this._subscriptions.Count == 0)
            {
                this._surfaceManager = null;
            }
            else if (ReferenceEquals(this._surfaceManager, subscription.SurfaceManager))
            {
                this._surfaceManager = this._subscriptions[^1].SurfaceManager;
            }
        }
    }

    /// <summary>
    /// Handles an incoming <see cref="CallRendererFunction"/> request from the agent.
    /// </summary>
    /// <param name="call">The inbound function call message.</param>
    /// <param name="dataModel">Optional surface data model for resolving dynamic arguments.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="userActivationPresent">Whether a user activation gesture context is present.</param>
    /// <returns>A <see cref="RendererToAgentMessage"/> containing the function result or error.</returns>
    public async Task<RendererToAgentMessage> HandleCallRendererFunctionAsync(
        CallRendererFunction call,
        DataModel? dataModel = null,
        CancellationToken cancellationToken = default,
        bool userActivationPresent = false
    )
    {
        if (!this.TryPrepareRendererFunctionCall(
            call,
            dataModel,
            userActivationPresent,
            out FunctionDefinition? def,
            out Dictionary<string, string?>? resolvedArgs,
            out RendererToAgentMessage? errorResponse))
        {
            return errorResponse;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (def.AsyncImplementation is not null)
            {
                var context = new FunctionInvocationContext(
                    resolvedArgs,
                    call.CallFunction.Args,
                    call.SurfaceId,
                    userActivationPresent
                );
                JsonElement? asyncResult = await def.AsyncImplementation(context, cancellationToken)
                    .ConfigureAwait(false);

                return CreateJsonSuccessResponse(call.FunctionCallId, asyncResult);
            }

            string? result = await Task.Run(() => def.Implementation!(resolvedArgs), cancellationToken)
                .ConfigureAwait(false);

            return CreateSuccessResponse(call.FunctionCallId, result, def.ReturnType);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.FunctionExecutionFailed(this._logger, call.CallFunction.Call, call.FunctionCallId, ex);
            return CreateErrorResponse(
                call.FunctionCallId,
                A2UiErrorCodes.ExecutionError,
                "An error occurred during function execution."
            );
        }
    }

    /// <summary>
    /// Synchronously handles an incoming <see cref="CallRendererFunction"/> request on the calling thread.
    /// </summary>
    public RendererToAgentMessage HandleCallRendererFunction(
        CallRendererFunction call,
        DataModel? dataModel = null,
        bool userActivationPresent = false
    )
    {
        if (!this.TryPrepareRendererFunctionCall(
            call,
            dataModel,
            userActivationPresent,
            out FunctionDefinition? def,
            out Dictionary<string, string?>? resolvedArgs,
            out RendererToAgentMessage? errorResponse))
        {
            return errorResponse;
        }

        if (def.Implementation is null)
        {
            return CreateErrorResponse(
                call.FunctionCallId,
                A2UiErrorCodes.ExecutionError,
                $"Function '{call.CallFunction.Call}' is asynchronous and cannot be executed synchronously."
            );
        }

        try
        {
            string? result = def.Implementation(resolvedArgs);
            return CreateSuccessResponse(call.FunctionCallId, result, def.ReturnType);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.FunctionExecutionFailed(this._logger, call.CallFunction.Call, call.FunctionCallId, ex);
            return CreateErrorResponse(
                call.FunctionCallId,
                A2UiErrorCodes.ExecutionError,
                "An error occurred during function execution."
            );
        }
    }

    private bool TryPrepareRendererFunctionCall(
        CallRendererFunction call,
        DataModel? dataModel,
        bool userActivationPresent,
        [NotNullWhen(true)] out FunctionDefinition? def,
        [NotNullWhen(true)] out Dictionary<string, string?>? resolvedArgs,
        [NotNullWhen(false)] out RendererToAgentMessage? errorResponse
    )
    {
        call.Validate();
        string funcName = call.CallFunction.Call;
        resolvedArgs = null;
        errorResponse = null;
        def = null;

        SurfaceManager? surfaceManager = this._surfaceManager;
        if (!string.IsNullOrEmpty(call.SurfaceId) && surfaceManager is not null)
        {
            Surface? surface = surfaceManager.GetSurface(call.SurfaceId);
            if (surface is null)
            {
                errorResponse = CreateErrorResponse(
                    call.FunctionCallId,
                    "INVALID_FUNCTION_CALL",
                    $"Surface not found: {call.SurfaceId}"
                );
                return false;
            }

            dataModel ??= surface.DataModel;
        }
        else if (string.IsNullOrEmpty(call.SurfaceId) && dataModel is null)
        {
            dataModel = new DataModel();
        }

        if (!string.IsNullOrEmpty(call.CallFunction.CatalogId))
        {
            if (!this._registeredCatalogIds.ContainsKey(call.CallFunction.CatalogId))
            {
                errorResponse = CreateErrorResponse(
                    call.FunctionCallId,
                    A2UiErrorCodes.InvalidFunctionCall,
                    $"Catalog not found: {call.CallFunction.CatalogId}"
                );
                return false;
            }

            if (!this._functions.TryGetValue($"{call.CallFunction.CatalogId}:{funcName}", out def))
            {
                errorResponse = CreateErrorResponse(
                    call.FunctionCallId,
                    A2UiErrorCodes.InvalidFunctionCall,
                    $"Function not found: {funcName}"
                );
                return false;
            }
        }
        else if (!this._functions.TryGetValue(funcName, out def))
        {
            errorResponse = CreateErrorResponse(
                call.FunctionCallId,
                A2UiErrorCodes.InvalidFunctionCall,
                $"Function not found: {funcName}"
            );
            return false;
        }

        if (def.Implementation is null && def.AsyncImplementation is null)
        {
            errorResponse = CreateErrorResponse(
                call.FunctionCallId,
                A2UiErrorCodes.InvalidFunctionCall,
                $"Function not found: {funcName}"
            );
            return false;
        }

        if (def.AllowedCallers == AllowedCallers.RendererOnly)
        {
            errorResponse = CreateErrorResponse(
                call.FunctionCallId,
                A2UiErrorCodes.InvalidFunctionCall,
                $"Function '{funcName}' cannot be called by agent (allowedCallers is rendererOnly)."
            );
            return false;
        }

        if (def.RequiresUserActivation && !userActivationPresent)
        {
            errorResponse = CreateErrorResponse(
                call.FunctionCallId,
                A2UiErrorCodes.InvalidFunctionCall,
                $"Function '{funcName}' requires user activation context to execute."
            );
            return false;
        }

        if (call.CallFunction.Args is not null)
        {
            foreach (JsonElement arg in call.CallFunction.Args.Values)
            {
                if (!this.PreCheckArgJsonElement(
                    arg,
                    call.CallFunction.CatalogId,
                    userActivationPresent,
                    depth: 0,
                    out string? errorCode,
                    out string? errorMessage))
                {
                    errorResponse = CreateErrorResponse(call.FunctionCallId, errorCode, errorMessage);
                    return false;
                }
            }
        }

        resolvedArgs = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (call.CallFunction.Args is not null)
        {
            foreach (var (k, v) in call.CallFunction.Args)
            {
                if (dataModel is not null && v.ValueKind == JsonValueKind.Object)
                {
                    try
                    {
                        DynamicValue? dv = JsonSerializer.Deserialize(
                            v,
                            A2UiJsonUtilities.V10Context.DynamicValue
                        );
                        resolvedArgs[k] = this.ResolveArgDynamicValue(
                            dv,
                            dataModel,
                            call.CallFunction.CatalogId
                        );
                    }
                    catch (A2UiEvaluationException ex)
                    {
                        errorResponse = CreateErrorResponse(call.FunctionCallId, ex.ErrorCode, ex.Message);
                        return false;
                    }
                    catch
                    {
                        resolvedArgs[k] = v.GetRawText();
                    }
                }
                else
                {
                    resolvedArgs[k] = v.ValueKind switch
                    {
                        JsonValueKind.String => v.GetString(),
                        JsonValueKind.Null => null,
                        _ => v.GetRawText(),
                    };
                }
            }
        }

        return true;
    }

    private string? ResolveArgDynamicValue(
        DynamicValue? dv,
        DataModel dataModel,
        string? enclosingCatalogId = null,
        int depth = 0
    )
    {
        if (depth > MaxExpressionDepth)
        {
            throw new A2UiEvaluationException($"Maximum expression nesting depth ({MaxExpressionDepth}) exceeded.")
            {
                ErrorCode = A2UiErrorCodes.RecursionLimitExceeded,
            };
        }

        if (dv is null)
        {
            return null;
        }

        if (dv is DynamicValue.FunctionValue fv)
        {
            return this.ResolveArgFunctionCall(fv.Call, dataModel, enclosingCatalogId, depth);
        }

        return dataModel.Resolve(dv);
    }

    private string? ResolveArgFunctionCall(
        FunctionCallValue fc,
        DataModel dataModel,
        string? enclosingCatalogId = null,
        int depth = 0
    )
    {
        if (depth > MaxExpressionDepth)
        {
            throw new A2UiEvaluationException($"Maximum expression nesting depth ({MaxExpressionDepth}) exceeded.")
            {
                ErrorCode = A2UiErrorCodes.RecursionLimitExceeded,
            };
        }

        if (fc.Call == "@index")
        {
            throw new A2UiEvaluationException(IndexOutOfScopeMessage);
        }

        string? effectiveCatalogId = !string.IsNullOrEmpty(fc.CatalogId) ? fc.CatalogId : enclosingCatalogId;

        if (fc.Call == "formatString")
        {
            string? template = null;
            if (fc.Args is not null && fc.Args.TryGetValue("value", out JsonElement valEl))
            {
                if (valEl.ValueKind == JsonValueKind.String)
                {
                    template = valEl.GetString();
                }
                else
                {
                    DynamicValue? valDv = JsonSerializer.Deserialize(
                        valEl,
                        A2UiJsonUtilities.V10Context.DynamicValue
                    );
                    template = this.ResolveArgDynamicValue(valDv, dataModel, effectiveCatalogId, depth + 1);
                }
            }

            if (string.IsNullOrEmpty(template))
            {
                return string.Empty;
            }

            IReadOnlyList<ExpressionToken> tokens = s_expressionParser.Parse(template, catalogId: effectiveCatalogId);
            var sb = new StringBuilder();
            foreach (ExpressionToken token in tokens)
            {
                string? part = this.EvaluateExpressionToken(token, dataModel, effectiveCatalogId, depth + 1);
                if (part is not null)
                {
                    sb.Append(part);
                }
            }

            return sb.ToString();
        }

        var nestedArgs = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (fc.Args is not null)
        {
            foreach (var (k, v) in fc.Args)
            {
                DynamicValue? argDv = JsonSerializer.Deserialize(v, A2UiJsonUtilities.V10Context.DynamicValue);
                nestedArgs[k] = this.ResolveArgDynamicValue(argDv, dataModel, effectiveCatalogId, depth + 1);
            }
        }

        if (this.TryResolveFunction(fc.Call, fc.CatalogId, enclosingCatalogId, out FunctionDefinition? def)
            && def.Implementation is not null)
        {
            if (def.AllowedCallers == AllowedCallers.RendererOnly)
            {
                throw new A2UiEvaluationException(
                    $"Function '{fc.Call}' cannot be called by agent (allowedCallers is rendererOnly)."
                )
                {
                    ErrorCode = A2UiErrorCodes.InvalidFunctionCall,
                };
            }

            return def.Implementation(nestedArgs);
        }

        return this._functionRegistry.Evaluate(fc.Call, nestedArgs);
    }

    private string? EvaluateExpressionToken(
        ExpressionToken token,
        DataModel dataModel,
        string? enclosingCatalogId,
        int depth
    )
    {
        if (depth > MaxExpressionDepth)
        {
            throw new A2UiEvaluationException($"Maximum expression nesting depth ({MaxExpressionDepth}) exceeded.")
            {
                ErrorCode = A2UiErrorCodes.RecursionLimitExceeded,
            };
        }

        switch (token)
        {
            case LiteralToken lit:
                return lit.Value;
            case PathToken pt:
                return pt.Path == "@index"
                    ? throw new A2UiEvaluationException(IndexOutOfScopeMessage)
                    : dataModel.Resolve(DynamicValue.FromPath(pt.Path));
            case NumberToken nlt:
                return nlt.Value.ToString("G", CultureInfo.InvariantCulture);
            case BoolToken blt:
                return blt.Value ? "true" : "false";
            case NullToken:
                return null;
            case FunctionCallToken fct:
                if (fct.Name == "@index")
                {
                    throw new A2UiEvaluationException(IndexOutOfScopeMessage);
                }

                string? effectiveCatalogId = !string.IsNullOrEmpty(fct.CatalogId) ? fct.CatalogId : enclosingCatalogId;
                var nestedArgs = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var (k, v) in fct.Args)
                {
                    nestedArgs[k] = this.EvaluateExpressionToken(v, dataModel, effectiveCatalogId, depth + 1);
                }

                if (this.TryResolveFunction(fct.Name, fct.CatalogId, enclosingCatalogId, out FunctionDefinition? def)
                    && def.Implementation is not null)
                {
                    if (def.AllowedCallers == AllowedCallers.RendererOnly)
                    {
                        throw new A2UiEvaluationException(
                            $"Function '{fct.Name}' cannot be called by agent (allowedCallers is rendererOnly)."
                        )
                        {
                            ErrorCode = A2UiErrorCodes.InvalidFunctionCall,
                        };
                    }

                    return def.Implementation(nestedArgs);
                }

                return this._functionRegistry.Evaluate(fct.Name, nestedArgs);
            default:
                return null;
        }
    }

    private static JsonElement CreateNullElement()
    {
        using JsonDocument nullDoc = JsonDocument.Parse("null");
        return nullDoc.RootElement.Clone();
    }

    private static RendererToAgentMessage CreateJsonSuccessResponse(
        string functionCallId,
        JsonElement? result
    ) =>
        new()
        {
            Version = A2UiProtocol.Version10,
            RendererFunctionResponse = new FunctionResponse
            {
                FunctionCallId = functionCallId,
                Value = result is { ValueKind: not JsonValueKind.Undefined } value ? value.Clone() : s_nullElement,
            },
        };

    private static RendererToAgentMessage CreateSuccessResponse(
        string functionCallId,
        string? result,
        string? returnType
    ) =>
        new()
        {
            Version = A2UiProtocol.Version10,
            RendererFunctionResponse = new FunctionResponse
            {
                FunctionCallId = functionCallId,
                Value = SerializeFunctionResult(result, returnType),
            },
        };

    private static JsonElement SerializeFunctionResult(string? result, string? returnType)
    {
        if (result is null)
        {
            using JsonDocument nullDoc = JsonDocument.Parse("null");
            return nullDoc.RootElement.Clone();
        }

        if (string.Equals(returnType, "boolean", StringComparison.OrdinalIgnoreCase)
            || string.Equals(returnType, "number", StringComparison.OrdinalIgnoreCase)
            || string.Equals(returnType, "object", StringComparison.OrdinalIgnoreCase)
            || string.Equals(returnType, "array", StringComparison.OrdinalIgnoreCase)
            || string.Equals(returnType, "any", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using JsonDocument parsedDoc = JsonDocument.Parse(result);
                return parsedDoc.RootElement.Clone();
            }
            catch (JsonException)
            {
                // Fall back to string serialization below.
            }
        }

        return JsonSerializer.SerializeToElement(result, A2UiJsonSerializerContext.Default.String!);
    }

    /// <summary>
    /// Invokes a remote function on the agent per v1.0 <c>callAgentFunction</c>.
    /// </summary>
    /// <param name="surfaceId">Surface identifier where the invocation originated.</param>
    /// <param name="callFunction">Function call name, catalogId, and arguments.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="timeout">Optional timeout for the agent response.</param>
    /// <returns>The agent's function response.</returns>
    public async Task<FunctionResponse> InvokeAgentFunctionAsync(
        string surfaceId,
        FunctionCallValue callFunction,
        CancellationToken cancellationToken = default,
        TimeSpan? timeout = null
    )
    {
        ObjectDisposedException.ThrowIf(this._disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(surfaceId);

        if (this._transport is null && this.MessageOutboundAsync is null && this.MessageOutbound is null)
        {
            throw new InvalidOperationException("RPC_NO_LISTENER: No outbound message listener is attached to RpcHandler.");
        }

        string callId = Guid.NewGuid().ToString("n");
        var tcs = new TaskCompletionSource<FunctionResponse>(TaskCreationOptions.RunContinuationsAsynchronously);

        using CancellationTokenRegistration reg = cancellationToken.Register(
            () => tcs.TrySetCanceled(cancellationToken)
        );
        this._pendingAgentCalls[callId] = (surfaceId, tcs);

        var msg = new RendererToAgentMessage
        {
            Version = A2UiProtocol.Version10,
            CallAgentFunction = new CallAgentFunction
            {
                FunctionCallId = callId,
                SurfaceId = surfaceId,
                CallFunction = callFunction,
            },
        };

        try
        {
            if (this._transport is { } transport)
            {
                await transport.SendAsync(msg, cancellationToken).ConfigureAwait(false);
            }

            if (this.MessageOutboundAsync is { } asyncHandlers)
            {
                Delegate[] invocationList = asyncHandlers.GetInvocationList();
                if (invocationList.Length == 1)
                {
                    await ((Func<RendererToAgentMessage, Task>)invocationList[0])(msg).ConfigureAwait(false);
                }
                else
                {
                    var tasks = new Task[invocationList.Length];
                    for (int i = 0; i < invocationList.Length; i++)
                    {
                        tasks[i] = ((Func<RendererToAgentMessage, Task>)invocationList[i])(msg);
                    }

                    await Task.WhenAll(tasks).ConfigureAwait(false);
                }
            }
            else if (this.MessageOutbound is { } syncHandler)
            {
                syncHandler.Invoke(msg);
            }

            if (timeout.HasValue)
            {
                return await tcs.Task.WaitAsync(timeout.Value, cancellationToken).ConfigureAwait(false);
            }

            return await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            this._pendingAgentCalls.TryRemove(callId, out _);
        }
    }

    /// <summary>
    /// Delivers an incoming <see cref="FunctionResponse"/> from the agent to the matching pending call.
    /// </summary>
    /// <param name="response">The agent's function response.</param>
    /// <returns>True if a pending call was found and completed; false otherwise.</returns>
    public bool HandleAgentFunctionResponse(FunctionResponse response)
    {
        if (this._disposed)
        {
            return false;
        }

        if (this._pendingAgentCalls.TryRemove(response.FunctionCallId, out var entry))
        {
            entry.Tcs.TrySetResult(response);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Cancels all pending agent function calls associated with the specified surface ID.
    /// </summary>
    /// <param name="surfaceId">The surface ID whose pending calls should be cancelled.</param>
    public void CancelSurfaceCalls(string surfaceId)
    {
        foreach (var (k, v) in this._pendingAgentCalls)
        {
            if (v.SurfaceId == surfaceId && this._pendingAgentCalls.TryRemove(k, out var removed))
            {
                removed.Tcs.TrySetCanceled();
            }
        }
    }

    /// <summary>
    /// Cancels all pending agent function calls.
    /// </summary>
    public void CancelAll()
    {
        foreach (var (k, _) in this._pendingAgentCalls)
        {
            if (this._pendingAgentCalls.TryRemove(k, out var removed))
            {
                removed.Tcs.TrySetCanceled();
            }
        }
    }

    /// <summary>
    /// Validates component dynamic value bindings and function calls, ensuring no component
    /// attempts to call a function with <see cref="AllowedCallers"/> set to <see cref="AllowedCallers.AgentOnly"/>.
    /// </summary>
    /// <param name="components">Collection of components to validate.</param>
    /// <exception cref="A2UiMessageValidationException">
    /// Thrown when a component binding references a function with AllowedCallers set to AgentOnly.
    /// </exception>
    public void ValidateComponentBindings(IEnumerable<A2UiComponent> components)
    {
        ArgumentNullException.ThrowIfNull(components);

        foreach (var c in components)
        {
            this.InspectDynamicValue(c.Text);
            this.InspectDynamicValue(c.Label);

            if (c.Checks is not null)
            {
                foreach (var check in c.Checks)
                {
                    this.InspectDynamicValue(check.Condition);
                }
            }

            switch (c)
            {
                case ButtonComponent btn:
                    if (btn.Action is not null)
                    {
                        if (btn.Action.FunctionCall is not null)
                        {
                            this.CheckFunctionCall(btn.Action.FunctionCall);
                        }

                        if (btn.Action.Event?.UserMessage is not null)
                        {
                            this.InspectDynamicValue(btn.Action.Event.UserMessage);
                        }

                        if (btn.Action.Event?.Context is not null)
                        {
                            foreach (var ctxVal in btn.Action.Event.Context.Values)
                            {
                                this.InspectDynamicValue(ctxVal);
                            }
                        }
                    }
                    break;
                case TextFieldComponent tf:
                    this.InspectDynamicValue(tf.Value);
                    this.InspectDynamicValue(tf.Placeholder);
                    break;
                case ImageComponent img:
                    this.InspectDynamicValue(img.Url);
                    this.InspectDynamicValue(img.Description);
                    break;
                case VideoComponent vid:
                    this.InspectDynamicValue(vid.Url);
                    this.InspectDynamicValue(vid.PosterUrl);
                    break;
                case AudioPlayerComponent audio:
                    this.InspectDynamicValue(audio.Url);
                    this.InspectDynamicValue(audio.Description);
                    break;
                case IconComponent icon:
                    this.InspectDynamicValue(icon.Name);
                    break;
                case SliderComponent slider:
                    this.InspectDynamicValue(slider.Value);
                    this.InspectDynamicValue(slider.Min);
                    this.InspectDynamicValue(slider.Max);
                    this.InspectDynamicValue(slider.Steps);
                    break;
                case ChoicePickerComponent choice:
                    this.InspectDynamicValue(choice.Value);
                    if (choice.Options is not null)
                    {
                        foreach (var opt in choice.Options)
                        {
                            this.InspectDynamicValue(opt.Label);
                        }
                    }
                    break;
                case TabsComponent tabs:
                    if (tabs.Tabs is not null)
                    {
                        foreach (var tab in tabs.Tabs)
                        {
                            this.InspectDynamicValue(tab.Title);
                        }
                    }
                    break;
                case CheckBoxComponent cb:
                    this.InspectDynamicValue(cb.Value);
                    break;
                case DateTimeInputComponent dt:
                    this.InspectDynamicValue(dt.Value);
                    this.InspectDynamicValue(dt.Min);
                    this.InspectDynamicValue(dt.Max);
                    break;
                case TextComponent text:
                    this.InspectDynamicValue(text.Description);
                    break;
                case GenericComponent gen:
                    foreach (var prop in gen.Properties.Values)
                    {
                        this.InspectJsonElement(prop);
                    }
                    break;
            }

            if (c.ExtensionData is not null)
            {
                foreach (var ext in c.ExtensionData.Values)
                {
                    this.InspectJsonElement(ext);
                }
            }
        }
    }

    private bool PreCheckArgJsonElement(
        JsonElement el,
        string? enclosingCatalogId,
        bool userActivationPresent,
        int depth,
        [NotNullWhen(false)] out string? errorCode,
        [NotNullWhen(false)] out string? errorMessage
    )
    {
        if (depth > MaxStructuralDepth)
        {
            errorCode = A2UiErrorCodes.RecursionLimitExceeded;
            errorMessage = $"Maximum argument nesting depth ({MaxStructuralDepth}) exceeded.";
            return false;
        }

        if (el.ValueKind == JsonValueKind.Object)
        {
            string? childCatalogId = enclosingCatalogId;
            if (TryReadFunctionCallHeader(el, out string? call, out string? cat))
            {
                if (!string.IsNullOrEmpty(cat))
                {
                    childCatalogId = cat;
                }

                if (this.TryResolveFunction(call, cat, enclosingCatalogId, out FunctionDefinition? def))
                {
                    if (def.AllowedCallers == AllowedCallers.RendererOnly)
                    {
                        errorCode = A2UiErrorCodes.InvalidFunctionCall;
                        errorMessage = $"Function '{call}' cannot be called by agent (allowedCallers is rendererOnly).";
                        return false;
                    }

                    if (def.RequiresUserActivation && !userActivationPresent)
                    {
                        errorCode = A2UiErrorCodes.InvalidFunctionCall;
                        errorMessage = $"Function '{call}' requires user activation context to execute.";
                        return false;
                    }
                }
            }

            foreach (JsonProperty prop in el.EnumerateObject())
            {
                if (!this.PreCheckArgJsonElement(
                    prop.Value,
                    childCatalogId,
                    userActivationPresent,
                    depth + 1,
                    out errorCode,
                    out errorMessage))
                {
                    return false;
                }
            }
        }
        else if (el.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in el.EnumerateArray())
            {
                if (!this.PreCheckArgJsonElement(
                    item,
                    enclosingCatalogId,
                    userActivationPresent,
                    depth + 1,
                    out errorCode,
                    out errorMessage))
                {
                    return false;
                }
            }
        }
        else if (el.ValueKind == JsonValueKind.String)
        {
            string? text = el.GetString();
            if (!string.IsNullOrEmpty(text) && text.Contains("${", StringComparison.Ordinal))
            {
                try
                {
                    foreach (ExpressionToken token in s_expressionParser.Parse(text, catalogId: enclosingCatalogId))
                    {
                        if (!this.PreCheckExpressionToken(
                            token,
                            enclosingCatalogId,
                            userActivationPresent,
                            depth + 1,
                            out errorCode,
                            out errorMessage))
                        {
                            return false;
                        }
                    }
                }
                catch (A2UiExpressionException)
                {
                    // Let normal evaluation handle syntax errors.
                }
            }
        }

        errorCode = null;
        errorMessage = null;
        return true;
    }

    private bool PreCheckExpressionToken(
        ExpressionToken token,
        string? enclosingCatalogId,
        bool userActivationPresent,
        int depth,
        [NotNullWhen(false)] out string? errorCode,
        [NotNullWhen(false)] out string? errorMessage
    )
    {
        if (depth > MaxExpressionDepth)
        {
            errorCode = A2UiErrorCodes.RecursionLimitExceeded;
            errorMessage = $"Maximum expression nesting depth ({MaxExpressionDepth}) exceeded.";
            return false;
        }

        if (token is FunctionCallToken fct)
        {
            string? effectiveCatalogId = !string.IsNullOrEmpty(fct.CatalogId) ? fct.CatalogId : enclosingCatalogId;
            if (this.TryResolveFunction(fct.Name, fct.CatalogId, enclosingCatalogId, out FunctionDefinition? def))
            {
                if (def.AllowedCallers == AllowedCallers.RendererOnly)
                {
                    errorCode = A2UiErrorCodes.InvalidFunctionCall;
                    errorMessage = $"Function '{fct.Name}' cannot be called by agent (allowedCallers is rendererOnly).";
                    return false;
                }

                if (def.RequiresUserActivation && !userActivationPresent)
                {
                    errorCode = A2UiErrorCodes.InvalidFunctionCall;
                    errorMessage = $"Function '{fct.Name}' requires user activation context to execute.";
                    return false;
                }
            }

            foreach (ExpressionToken arg in fct.Args.Values)
            {
                if (!this.PreCheckExpressionToken(
                    arg,
                    effectiveCatalogId,
                    userActivationPresent,
                    depth + 1,
                    out errorCode,
                    out errorMessage))
                {
                    return false;
                }
            }
        }

        errorCode = null;
        errorMessage = null;
        return true;
    }

    private bool TryResolveFunction(
        string name,
        string? explicitCatalogId,
        string? enclosingCatalogId,
        [NotNullWhen(true)] out FunctionDefinition? def
    )
    {
        if (!string.IsNullOrEmpty(explicitCatalogId))
        {
            if (this._functions.TryGetValue($"{explicitCatalogId}:{name}", out def))
            {
                return true;
            }

            if (
                this._functions.TryGetValue(name, out FunctionDefinition? unqualified)
                && (
                    unqualified.CatalogId is null
                    || string.Equals(unqualified.CatalogId, explicitCatalogId, StringComparison.Ordinal)
                )
            )
            {
                def = unqualified;
                return true;
            }

            def = null;
            return false;
        }

        if (!string.IsNullOrEmpty(enclosingCatalogId)
            && this._functions.TryGetValue($"{enclosingCatalogId}:{name}", out def))
        {
            return true;
        }

        if (
            this._functions.TryGetValue(name, out FunctionDefinition? fallback)
            && (
                string.IsNullOrEmpty(enclosingCatalogId)
                || fallback.CatalogId is null
                || string.Equals(fallback.CatalogId, enclosingCatalogId, StringComparison.Ordinal)
            )
        )
        {
            def = fallback;
            return true;
        }

        def = null;
        return false;
    }

    private static bool TryReadFunctionCallHeader(
        JsonElement el,
        [NotNullWhen(true)] out string? call,
        out string? catalogId
    )
    {
        call = null;
        catalogId = null;
        if (el.TryGetProperty("@call", out JsonElement atCall) && atCall.ValueKind == JsonValueKind.String)
        {
            call = atCall.GetString();
        }
        else if (el.TryGetProperty("call", out JsonElement legCall) && legCall.ValueKind == JsonValueKind.String)
        {
            call = legCall.GetString();
        }

        if (string.IsNullOrEmpty(call))
        {
            call = null;
            return false;
        }

        catalogId = el.TryGetProperty("catalogId", out JsonElement catEl) && catEl.ValueKind == JsonValueKind.String
            ? catEl.GetString()
            : null;
        return true;
    }

    private static void EnsureStructuralDepth(int depth)
    {
        if (depth > MaxStructuralDepth)
        {
            throw new A2UiMessageValidationException(
                $"{A2UiErrorCodes.RecursionLimitExceeded}: Maximum structural traversal depth ({MaxStructuralDepth}) exceeded."
            );
        }
    }

    private void InspectDynamicValue(DynamicValue? dv, int depth = 0)
    {
        if (dv is null)
        {
            return;
        }

        EnsureStructuralDepth(depth);

        if (dv is DynamicValue.FunctionValue fv)
        {
            this.CheckFunctionCall(fv.Call, depth);
        }
        else if (dv is DynamicValue.ArrayValue av)
        {
            this.InspectJsonElement(av.Value, depth);
        }
        else if (dv is DynamicValue.ObjectValue ov)
        {
            this.InspectObjectValue(ov.Value, depth);
        }
    }

    private void CheckFunctionCall(FunctionCallValue fc, int depth = 0)
    {
        EnsureStructuralDepth(depth);

        if (this.TryResolveFunction(fc.Call, fc.CatalogId, enclosingCatalogId: null, out FunctionDefinition? def)
            && def.AllowedCallers == AllowedCallers.AgentOnly)
        {
            throw new A2UiMessageValidationException(
                $"INVALID_FUNCTION_CALL: Function '{fc.Call}' has allowedCallers set to agentOnly and cannot be called by the renderer."
            );
        }

        if (fc.Args is not null)
        {
            foreach (JsonElement arg in fc.Args.Values)
            {
                this.InspectJsonElement(arg, depth + 1);
            }
        }
    }

    private void InspectJsonElement(JsonElement el, int depth = 0)
    {
        EnsureStructuralDepth(depth);

        if (el.ValueKind == JsonValueKind.Object)
        {
            if (TryReadFunctionCallHeader(el, out string? call, out string? cat)
                && this.TryResolveFunction(call, cat, enclosingCatalogId: null, out FunctionDefinition? def)
                && def.AllowedCallers == AllowedCallers.AgentOnly)
            {
                throw new A2UiMessageValidationException(
                    $"INVALID_FUNCTION_CALL: Function '{call}' has allowedCallers set to agentOnly and cannot be called by the renderer."
                );
            }

            foreach (JsonProperty prop in el.EnumerateObject())
            {
                this.InspectJsonElement(prop.Value, depth + 1);
            }
        }
        else if (el.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in el.EnumerateArray())
            {
                this.InspectJsonElement(item, depth + 1);
            }
        }
    }

    private void InspectObjectValue(object? val, int depth = 0)
    {
        if (val is null)
        {
            return;
        }

        EnsureStructuralDepth(depth);

        if (val is DynamicValue dv)
        {
            this.InspectDynamicValue(dv, depth);
        }
        else if (val is FunctionCallValue fc)
        {
            this.CheckFunctionCall(fc, depth);
        }
        else if (val is JsonElement el)
        {
            this.InspectJsonElement(el, depth);
        }
        else if (val is IReadOnlyDictionary<string, object?> dict)
        {
            foreach (object? v in dict.Values)
            {
                this.InspectObjectValue(v, depth + 1);
            }
        }
        else if (val is IEnumerable<object?> list)
        {
            foreach (object? item in list)
            {
                this.InspectObjectValue(item, depth + 1);
            }
        }
    }

    /// <summary>
    /// Disposes the RPC handler, detaching active subscriptions and cancelling all pending agent function calls.
    /// </summary>
    public void Dispose()
    {
        Subscription[] toDispose;
        lock (this._subscriptionsLock)
        {
            if (this._disposed)
            {
                return;
            }

            this._disposed = true;
            toDispose = [.. this._subscriptions];
            this._subscriptions.Clear();
            this._surfaceManager = null;
        }

        foreach (Subscription subscription in toDispose)
        {
            subscription.Dispose();
        }

        foreach (var (k, _) in this._pendingAgentCalls)
        {
            if (this._pendingAgentCalls.TryRemove(k, out var removed))
            {
                removed.Tcs.TrySetException(
                    new ObjectDisposedException(nameof(RpcHandler), "RPC_DISPOSED: RpcHandler was disposed.")
                );
            }
        }
    }

    /// <summary>
    /// Asynchronously disposes the RPC handler, detaching active subscriptions and cancelling all pending agent function calls.
    /// </summary>
    /// <returns>A completed <see cref="ValueTask"/>.</returns>
    public ValueTask DisposeAsync()
    {
        this.Dispose();
        return ValueTask.CompletedTask;
    }

    private sealed class Subscription(
        RpcHandler owner,
        SurfaceManager surfaceManager,
        EventHandler<SurfaceDeletedEventArgs> onSurfaceDeleted,
        EventHandler<A2UiOperation.AgentFunctionResponse> onAgentFunctionResponseReceived,
        EventHandler<A2UiOperation.CallRendererFunction> onCallRendererFunctionReceived
    ) : IDisposable
    {
        private int _disposed;

        public SurfaceManager SurfaceManager { get; } = surfaceManager;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref this._disposed, 1) != 0)
            {
                return;
            }

            this.SurfaceManager.SurfaceDeleted -= onSurfaceDeleted;
            this.SurfaceManager.AgentFunctionResponseReceived -= onAgentFunctionResponseReceived;
            this.SurfaceManager.CallRendererFunctionReceived -= onCallRendererFunctionReceived;
            owner.RemoveSubscription(this);
        }
    }

    private static RendererToAgentMessage CreateErrorResponse(string functionCallId, string code, string message) =>
        new()
        {
            Version = A2UiProtocol.Version10,
            RendererFunctionResponse = new FunctionResponse
            {
                FunctionCallId = functionCallId,
                Error = new FunctionError { Code = code, Message = message },
            },
        };

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 1,
            Level = LogLevel.Error,
            Message = "Renderer function '{FunctionName}' (callId={FunctionCallId}) threw an unhandled exception"
        )]
        public static partial void FunctionExecutionFailed(
            ILogger logger,
            string functionName,
            string functionCallId,
            Exception exception
        );

        [LoggerMessage(
            EventId = 2,
            Level = LogLevel.Error,
            Message = "Failed to dispatch outbound RPC message (callId={FunctionCallId})"
        )]
        public static partial void TransportSendFailed(
            ILogger logger,
            string? functionCallId,
            Exception exception
        );

        [LoggerMessage(
            EventId = 3,
            Level = LogLevel.Error,
            Message = "Failed to execute or dispatch async renderer function '{FunctionName}' (callId={FunctionCallId})"
        )]
        public static partial void OutboundDispatchFailed(
            ILogger logger,
            string functionName,
            string functionCallId,
            Exception exception
        );
    }
}
