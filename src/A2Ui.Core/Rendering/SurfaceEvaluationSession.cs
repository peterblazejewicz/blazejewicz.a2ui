using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Rendering;

/// <summary>
/// Renderer-agnostic evaluation session implementing <see cref="IA2UiEvaluationContext"/> with
/// v0.9/v0.9.1/v1.0 binding resolution, expression interpolation, <c>@index</c> and relative-path scoping,
/// recursion-depth guards, RPC caching and settlement notifications, and optional data-model read-path tracking.
/// </summary>
public sealed partial class SurfaceEvaluationSession : IA2UiEvaluationContext
{
    internal const int MaxResolveDepth = 100;
    internal const string IndexOutOfScopeMessage =
        "@index function can only be evaluated inside a collection template iteration scope.";

    private static readonly ExpressionParser s_expressionParser = new();

    private readonly SessionState _state;

    /// <summary>
    /// Initializes a new root <see cref="SurfaceEvaluationSession"/> for the specified surface.
    /// </summary>
    /// <param name="surface">The active surface whose data model and version scope evaluations.</param>
    /// <param name="functionRegistry">Optional function registry used to evaluate local catalog functions.</param>
    /// <param name="rpcHandler">Optional RPC handler for metadata lookup and v1.0 remote agent function calls.</param>
    /// <param name="rpcCache">Optional cache for settled and in-flight asynchronous RPC results.</param>
    /// <param name="urlLauncher">Optional asynchronous URL launcher for <c>openUrl</c> invocations.</param>
    /// <param name="logger">Optional logger for structured evaluation warnings.</param>
    /// <param name="onUserAction">Optional callback invoked when a user action event is emitted.</param>
    /// <param name="onDataModelChanged">Optional callback invoked after <see cref="UpdateDataModel(string, JsonElement?, string?)"/> applies an update.</param>
    /// <param name="onRendererError">Optional callback invoked when a renderer error is reported.</param>
    /// <param name="onRpcSettled">Optional callback invoked when an asynchronous RPC call settles and the surface should re-evaluate.</param>
    /// <param name="surfaceCancellation">Cancellation token tied to the surface lifetime.</param>
    public SurfaceEvaluationSession(
        Surface surface,
        IFunctionRegistry? functionRegistry,
        RpcHandler? rpcHandler = null,
        SurfaceRpcCache? rpcCache = null,
        IUrlLauncher? urlLauncher = null,
        ILogger? logger = null,
        Action<UserActionEventArgs>? onUserAction = null,
        Action<DataModelChangedEventArgs>? onDataModelChanged = null,
        Action<RendererError>? onRendererError = null,
        Action<Surface>? onRpcSettled = null,
        CancellationToken surfaceCancellation = default
    )
    {
        ArgumentNullException.ThrowIfNull(surface);

        this._state = new SessionState(
            surface,
            functionRegistry,
            rpcHandler,
            rpcCache,
            urlLauncher,
            logger,
            onUserAction,
            onDataModelChanged,
            onRendererError,
            onRpcSettled,
            surfaceCancellation
        );
    }

    private SurfaceEvaluationSession(SessionState state, string? basePath, int? collectionIndex)
    {
        this._state = state;
        this.BasePath = basePath;
        this.CollectionIndex = collectionIndex;
    }

    /// <inheritdoc />
    public Surface Surface => this._state.Surface;

    /// <inheritdoc />
    public int? CollectionIndex { get; }

    /// <summary>Gets the optional absolute RFC 6901 base pointer used to resolve relative paths in this scope.</summary>
    public string? BasePath { get; }

    /// <inheritdoc />
    public ILogger? Logger => this._state.Logger;

    /// <summary>Gets the cancellation token tied to the active surface lifetime.</summary>
    public CancellationToken SurfaceCancellation => this._state.SurfaceCancellation;

    /// <summary>Gets the optional RPC handler attached to this session.</summary>
    public RpcHandler? RpcHandler => this._state.RpcHandler;

    /// <summary>Gets the optional RPC result cache attached to this session.</summary>
    public SurfaceRpcCache? RpcCache => this._state.RpcCache;

    /// <summary>Gets the optional function registry attached to this session.</summary>
    public IFunctionRegistry? FunctionRegistry => this._state.FunctionRegistry;

    /// <summary>
    /// Gets or initializes an optional predicate that reports whether a catalog ID is known to the host renderer
    /// when routing v1.0 remote RPC function calls.
    /// </summary>
    public Func<string, bool>? IsKnownCatalog
    {
        get => this._state.IsKnownCatalog;
        init => this._state.IsKnownCatalog = value;
    }

    /// <summary>
    /// Gets or initializes an optional UI dispatcher used to marshal asynchronous RPC settlement callbacks.
    /// When <see langword="null"/>, settlement callbacks run directly after the cancellation check.
    /// </summary>
    public IUiDispatcher? UiDispatcher
    {
        get => this._state.UiDispatcher;
        init => this._state.UiDispatcher = value;
    }

    private A2UiJsonSerializerContext VersionContext =>
        this.Surface.Version == A2UiProtocolVersion.V10
            ? A2UiJsonUtilities.V10Context
            : A2UiJsonUtilities.V09Context;

    /// <inheritdoc />
    public string? Resolve(DynamicValue? value) =>
        this.ResolveCore(value, depth: 0, FunctionCallerRole.RendererPropertyBinding, out _);

    /// <inheritdoc />
    public string? ResolveCheck(DynamicValue? value) =>
        this.ResolveCore(value, depth: 0, FunctionCallerRole.RendererCheck, out _);

    /// <inheritdoc />
    public JsonElement? ResolveJsonElement(
        DynamicValue? value,
        FunctionCallerRole callerRole = FunctionCallerRole.RendererPropertyBinding
    ) => this.ResolveJsonElementCore(value, depth: 0, callerRole, out _);

    /// <inheritdoc />
    public void InvokeActionFunction(FunctionCallValue functionCall) =>
        this.InvokeActionFunction(functionCall, userActivation: true);

    /// <inheritdoc />
    public void InvokeActionFunction(FunctionCallValue functionCall, bool userActivation) =>
        this.ResolveFunction(functionCall, depth: 0, FunctionCallerRole.RendererAction, out _, userActivation);

    /// <inheritdoc />
    public void FireUserAction(UserActionEventArgs action)
    {
        ArgumentNullException.ThrowIfNull(action);
        this._state.OnUserAction?.Invoke(action);
    }

    /// <summary>
    /// Updates the surface data model at <paramref name="path"/> with a string value (or deletes it when <see langword="null"/>).
    /// </summary>
    /// <param name="path">The target RFC 6901 JSON Pointer path.</param>
    /// <param name="value">The new string value, or <see langword="null"/> to delete the path.</param>
    public void UpdateDataModel(string path, string? value) =>
        this.UpdateDataModel(path, value, componentId: null);

    /// <summary>
    /// Updates the surface data model at <paramref name="path"/> with a string value (or deletes it when <see langword="null"/>),
    /// attributing the mutation to <paramref name="componentId"/> when available.
    /// </summary>
    /// <param name="path">The target RFC 6901 JSON Pointer path.</param>
    /// <param name="value">The new string value, or <see langword="null"/> to delete the path.</param>
    /// <param name="componentId">Optional identifier of the component that originated the update.</param>
    public void UpdateDataModel(string path, string? value, string? componentId)
    {
        JsonElement? element = value is not null
            ? JsonSerializer.SerializeToElement(value, A2UiJsonSerializerContext.Default.String)
            : null;
        this.UpdateDataModel(path, element, componentId);
    }

    /// <inheritdoc />
    public void UpdateDataModel(string path, JsonElement? value) =>
        this.UpdateDataModel(path, value, componentId: null);

    /// <inheritdoc />
    public void UpdateDataModel(string path, JsonElement? value, string? componentId)
    {
        try
        {
            UpdateDataModel update = new()
            {
                SurfaceId = this.Surface.SurfaceId,
                Path = path,
                Value = value,
            };
            this.Surface.DataModel.Apply(update);
            if (this._state.OnDataModelChanged is { } handler)
            {
                handler(
                    new DataModelChangedEventArgs
                    {
                        SurfaceId = this.Surface.SurfaceId,
                        Path = path,
                        Value = value,
                        ComponentId = componentId,
                    }
                );
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        {
            if (this._state.Logger is not null)
            {
                EvaluationLog.FailedToUpdateDataModel(this._state.Logger, path, ex);
            }

            this.ReportRendererError(
                new RendererError
                {
                    Code = A2UiErrorCodes.DataError,
                    SurfaceId = this.Surface.SurfaceId,
                    Path = path,
                    Message = ex.Message,
                }
            );
        }
    }

    /// <inheritdoc />
    public void ReportRendererError(RendererError error)
    {
        if (string.IsNullOrEmpty(error.SurfaceId) && string.IsNullOrEmpty(error.FunctionCallId))
        {
            error = error with { SurfaceId = this.Surface.SurfaceId };
        }

        this._state.OnRendererError?.Invoke(error);
    }

    /// <summary>
    /// Returns a child evaluation session scoped to the specified zero-based collection index while retaining
    /// the current <see cref="BasePath"/> and shared session state (including active read tracking).
    /// </summary>
    /// <param name="index">The zero-based collection item index.</param>
    /// <returns>A scoped <see cref="SurfaceEvaluationSession"/>.</returns>
    public SurfaceEvaluationSession WithIndex(int index) =>
        new(this._state, this.BasePath, index);

    /// <inheritdoc />
    IA2UiEvaluationContext IA2UiEvaluationContext.WithIndex(int index) => this.WithIndex(index);

    /// <summary>
    /// Returns a child evaluation session that resolves relative JSON Pointer paths against <paramref name="basePath"/>
    /// and optionally updates the active collection <c>@index</c> scope.
    /// </summary>
    /// <param name="basePath">An absolute RFC 6901 JSON Pointer starting with <c>/</c>, or empty/root.</param>
    /// <param name="index">Optional zero-based collection index; when <see langword="null"/>, preserves the current index.</param>
    /// <returns>A scoped <see cref="SurfaceEvaluationSession"/> sharing state and read tracking with this session.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="basePath"/> is non-empty and does not start with <c>/</c>.</exception>
    public SurfaceEvaluationSession WithScope(string basePath, int? index = null)
    {
        if (!string.IsNullOrEmpty(basePath) && !basePath.StartsWith('/'))
        {
            throw new ArgumentException(
                $"basePath must be an absolute JSON Pointer starting with '/', got '{basePath}'.",
                nameof(basePath)
            );
        }

        string? normalizedBase = string.IsNullOrEmpty(basePath) ? null : basePath;
        return new(this._state, normalizedBase, index ?? this.CollectionIndex);
    }

    /// <summary>
    /// Starts tracking every normalized RFC 6901 JSON Pointer path read from the surface data model during
    /// evaluations on this session or any child session derived via <see cref="WithIndex"/> or <see cref="WithScope"/>.
    /// Dispose the returned handle to stop tracking for <paramref name="onPathRead"/>.
    /// </summary>
    /// <param name="onPathRead">Callback receiving each normalized RFC 6901 JSON Pointer path as it is read.</param>
    /// <returns>An <see cref="IDisposable"/> scope that unregisters <paramref name="onPathRead"/> when disposed.</returns>
    public IDisposable BeginReadTracking(Action<string> onPathRead)
    {
        ArgumentNullException.ThrowIfNull(onPathRead);
        return this._state.BeginReadTracking(onPathRead);
    }

    // ── Shared internal helpers (also reused by RpcHandler) ──────────

    internal static bool CheckResolveDepth(int depth, bool throwOnDepthExceeded, ILogger? logger)
    {
        if (depth <= MaxResolveDepth)
        {
            return true;
        }

        if (throwOnDepthExceeded)
        {
            throw new A2UiEvaluationException($"Maximum expression nesting depth ({MaxResolveDepth}) exceeded.")
            {
                ErrorCode = A2UiErrorCodes.RecursionLimitExceeded,
            };
        }

        if (logger is not null)
        {
            EvaluationLog.ResolveExceededMaxDepth(logger, MaxResolveDepth);
        }

        return false;
    }

    internal static string? ResolveDynamicValueString(
        DynamicValue? value,
        DataModel dataModel,
        string? basePath,
        string? enclosingCatalogId,
        int depth,
        bool throwOnDepthExceeded,
        Func<FunctionCallValue, string?, int, string?> resolveFunction,
        ILogger? logger = null
    )
    {
        if (!CheckResolveDepth(depth, throwOnDepthExceeded, logger))
        {
            return null;
        }

        if (value is null)
        {
            return null;
        }

        if (value is DynamicValue.FunctionValue { Call: var fc })
        {
            return resolveFunction(fc, enclosingCatalogId, depth);
        }

        return dataModel.Resolve(value, basePath);
    }

    internal static string ResolveFormatStringTemplate(
        FunctionCallValue fc,
        A2UiJsonSerializerContext jsonContext,
        string? enclosingCatalogId,
        int depth,
        bool catchErrors,
        Func<DynamicValue?, string?, int, string?> resolveDynamicValue,
        Func<ExpressionToken, string?, int, string?> resolveToken,
        ILogger? logger = null
    )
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
                try
                {
                    DynamicValue? valDv = JsonSerializer.Deserialize(valEl, jsonContext.DynamicValue);
                    template = valDv is DynamicValue.StringValue sv
                        ? sv.Value
                        : resolveDynamicValue(valDv, enclosingCatalogId, depth + 1);
                }
                catch (JsonException ex) when (catchErrors)
                {
                    if (logger is not null)
                    {
                        EvaluationLog.FailedToDeserializeFormatStringArg(logger, ex);
                    }
                }
            }
        }

        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        IReadOnlyList<ExpressionToken> tokens;
        try
        {
            tokens = s_expressionParser.Parse(template, catalogId: enclosingCatalogId);
        }
        catch (A2UiExpressionException ex) when (catchErrors)
        {
            if (logger is not null)
            {
                EvaluationLog.FailedToParseFormatStringTemplate(logger, ex);
            }

            return template;
        }

        StringBuilder sb = new();
        foreach (ExpressionToken token in tokens)
        {
            string? resolved = resolveToken(token, enclosingCatalogId, depth + 1);
            if (resolved is not null)
            {
                sb.Append(resolved);
            }
        }

        return sb.ToString();
    }

    internal static string? EvaluateExpressionTokenCore(
        ExpressionToken token,
        string? enclosingCatalogId,
        int depth,
        bool throwOnDepthExceeded,
        Func<string, int, string?> resolvePath,
        Func<FunctionCallToken, string?, int, string?> resolveFunctionToken,
        ILogger? logger = null
    )
    {
        if (depth > MaxResolveDepth)
        {
            if (throwOnDepthExceeded)
            {
                throw new A2UiEvaluationException($"Maximum expression nesting depth ({MaxResolveDepth}) exceeded.")
                {
                    ErrorCode = A2UiErrorCodes.RecursionLimitExceeded,
                };
            }

            if (logger is not null)
            {
                EvaluationLog.ExpressionTokenExceededMaxDepth(logger, MaxResolveDepth);
            }

            return null;
        }

        return token switch
        {
            LiteralToken lit => lit.Value,
            PathToken pt => resolvePath(pt.Path, depth),
            BoolToken b => b.Value ? "true" : "false",
            NumberToken n => n.Value.ToString("G", CultureInfo.InvariantCulture),
            NullToken => null,
            FunctionCallToken fct => resolveFunctionToken(fct, enclosingCatalogId, depth),
            _ => null,
        };
    }

    internal static string NormalizePointer(string path, string? basePath) =>
        DataModel.NormalizePointer(ScopePath(path, basePath));

    private static string ScopePath(string path, string? basePath)
    {
        if (string.IsNullOrEmpty(basePath) || path.StartsWith('/'))
        {
            return path;
        }

        string trimmedBase = basePath.TrimEnd('/');
        if (path.Length == 0 || path == ".")
        {
            return trimmedBase.Length == 0 ? "/" : trimmedBase;
        }

        return trimmedBase + "/" + path;
    }

    // ── Instance resolution pipeline ─────────────────────────────────

    private JsonElement? ResolveJsonElementCore(
        DynamicValue? value,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;
        if (value is null || !CheckResolveDepth(depth, throwOnDepthExceeded: false, this._state.Logger))
        {
            return null;
        }

        if (value is DynamicValue.PathValue { DataPath: var dataPath })
        {
            this._state.NotifyPathRead(NormalizePointer(dataPath, this.BasePath));
            return this.Surface.DataModel.ResolveJsonElement(value, this.BasePath);
        }

        return value switch
        {
            DynamicValue.FunctionValue { Call: var fc } => this.ResolveFunctionToElement(
                fc,
                depth,
                callerRole,
                out hasPendingOrFailedRpc,
                userActivation
            ),
            DynamicValue.ArrayValue { Value: var arrayEl } => this.ResolveArrayLiteralToElement(
                arrayEl,
                depth,
                callerRole,
                out hasPendingOrFailedRpc,
                userActivation
            ),
            DynamicValue.ObjectValue { Value: var dict } => this.ResolveObjectLiteralToElement(
                dict,
                depth,
                callerRole,
                out hasPendingOrFailedRpc,
                userActivation
            ),
            _ => this.Surface.DataModel.ResolveJsonElement(value, this.BasePath),
        };
    }

    private JsonElement ResolveFunctionToElement(
        FunctionCallValue fc,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        if (fc.Call == "@index")
        {
            hasPendingOrFailedRpc = false;
            int idx = this.EvaluateCollectionIndex(fc, depth);
            return JsonSerializer.SerializeToElement(idx, A2UiJsonSerializerContext.Default.Int32);
        }

        string? result = this.ResolveFunction(fc, depth, callerRole, out hasPendingOrFailedRpc, userActivation);
        if (result is null)
        {
            return DataModel.NullElement;
        }

        string? returnType = fc.ReturnType;
        if (returnType is null && this._state.RpcHandler is not null && this._state.RpcHandler.TryGetFunction(fc.Call, out FunctionDefinition? def))
        {
            returnType = def.ReturnType;
        }

        returnType ??= GetBuiltInReturnType(fc.Call);

        if (returnType == "number" && double.TryParse(result, NumberStyles.Float, CultureInfo.InvariantCulture, out double num))
        {
            return DataModel.SerializeNumberToElement(num);
        }

        if (returnType == "boolean" && result is "true" or "false")
        {
            return JsonSerializer.SerializeToElement(result == "true", A2UiJsonSerializerContext.Default.Boolean);
        }

        if (returnType is "array" or "object" or "any" && (result.StartsWith('[') || result.StartsWith('{')))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(result);
                return doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                // Fall back to string representation.
            }
        }

        return JsonSerializer.SerializeToElement(result, A2UiJsonSerializerContext.Default.String);
    }

    private static string GetBuiltInReturnType(string call) =>
        call switch
        {
            "and"
            or "or"
            or "not"
            or "required"
            or "email"
            or "regex"
            or "length"
            or "numeric" => "boolean",
            _ => "string",
        };

    private JsonElement ResolveArrayLiteralToElement(
        JsonElement arrayEl,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;
        if (arrayEl.ValueKind != JsonValueKind.Array)
        {
            return arrayEl.Clone();
        }

        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartArray();
            foreach (JsonElement item in arrayEl.EnumerateArray())
            {
                try
                {
                    DynamicValue? itemDv = JsonSerializer.Deserialize(item, this.VersionContext.DynamicValue);
                    JsonElement? resolved = this.ResolveJsonElementCore(
                        itemDv,
                        depth + 1,
                        callerRole,
                        out bool itemPendingOrFailed,
                        userActivation
                    );
                    hasPendingOrFailedRpc |= itemPendingOrFailed;
                    if (resolved is { } je)
                    {
                        je.WriteTo(writer);
                    }
                    else
                    {
                        writer.WriteNullValue();
                    }
                }
                catch (JsonException)
                {
                    item.WriteTo(writer);
                }
            }

            writer.WriteEndArray();
        }

        using JsonDocument doc = JsonDocument.Parse(stream.GetBuffer().AsMemory(0, (int)stream.Length));
        return doc.RootElement.Clone();
    }

    private JsonElement ResolveObjectLiteralToElement(
        IReadOnlyDictionary<string, object?> dict,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            this.WriteResolvedObjectValue(writer, dict, depth + 1, callerRole, out hasPendingOrFailedRpc, userActivation);
        }

        using JsonDocument doc = JsonDocument.Parse(stream.GetBuffer().AsMemory(0, (int)stream.Length));
        return doc.RootElement.Clone();
    }

    private void WriteResolvedObjectValue(
        Utf8JsonWriter writer,
        object? val,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;
        if (!CheckResolveDepth(depth, throwOnDepthExceeded: false, this._state.Logger))
        {
            writer.WriteNullValue();
            return;
        }

        switch (val)
        {
            case null:
                writer.WriteNullValue();
                break;
            case DynamicValue dv:
                JsonElement? resolved = this.ResolveJsonElementCore(
                    dv,
                    depth,
                    callerRole,
                    out hasPendingOrFailedRpc,
                    userActivation
                );
                if (resolved is { } je)
                {
                    je.WriteTo(writer);
                }
                else
                {
                    writer.WriteNullValue();
                }

                break;
            case IReadOnlyDictionary<string, object?> nestedDict:
                writer.WriteStartObject();
                foreach ((string k, object? v) in nestedDict)
                {
                    writer.WritePropertyName(k);
                    this.WriteResolvedObjectValue(writer, v, depth + 1, callerRole, out bool childPendingOrFailed, userActivation);
                    hasPendingOrFailedRpc |= childPendingOrFailed;
                }

                writer.WriteEndObject();
                break;
            case IEnumerable seq when val is not string:
                writer.WriteStartArray();
                foreach (object? item in seq)
                {
                    this.WriteResolvedObjectValue(writer, item, depth + 1, callerRole, out bool itemPendingOrFailed, userActivation);
                    hasPendingOrFailedRpc |= itemPendingOrFailed;
                }

                writer.WriteEndArray();
                break;
            default:
                DataModel.WritePrimitiveOrElementValue(writer, val);
                break;
        }
    }

    private int EvaluateCollectionIndex(FunctionCallValue fc, int depth)
    {
        if (this.CollectionIndex is null)
        {
            throw new A2UiEvaluationException(IndexOutOfScopeMessage);
        }

        int offset = 0;
        if (fc.Args is not null && fc.Args.TryGetValue("offset", out JsonElement offsetEl))
        {
            if (offsetEl.ValueKind == JsonValueKind.Number && offsetEl.TryGetInt32(out int offVal))
            {
                offset = offVal;
            }
            else
            {
                try
                {
                    DynamicValue? offDv = JsonSerializer.Deserialize(offsetEl, this.VersionContext.DynamicValue);
                    string? offResolved = this.ResolveCore(
                        offDv,
                        depth + 1,
                        FunctionCallerRole.RendererPropertyBinding,
                        out _
                    );
                    if (
                        int.TryParse(
                            offResolved,
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture,
                            out int parsedOff
                        )
                    )
                    {
                        offset = parsedOff;
                    }
                }
                catch (Exception ex) when (ex is not A2UiEvaluationException)
                {
                    // Default offset 0.
                }
            }
        }

        return this.CollectionIndex.Value + offset;
    }

    private string? ResolveCore(
        DynamicValue? value,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;
        if (value is null || !CheckResolveDepth(depth, throwOnDepthExceeded: false, this._state.Logger))
        {
            return null;
        }

        if (value is DynamicValue.FunctionValue { Call: var fc })
        {
            return this.ResolveFunction(fc, depth, callerRole, out hasPendingOrFailedRpc, userActivation);
        }

        if (value is DynamicValue.ArrayValue { Value: var arrayEl })
        {
            FunctionCallerRole elementRole =
                callerRole == FunctionCallerRole.RendererAction
                    ? FunctionCallerRole.RendererAction
                    : FunctionCallerRole.RendererPropertyBinding;
            return this.ResolveArrayLiteral(arrayEl, depth, elementRole, out hasPendingOrFailedRpc, userActivation);
        }

        if (value is DynamicValue.ObjectValue { Value: var dict })
        {
            return this.ResolveObjectLiteralToElement(dict, depth, callerRole, out hasPendingOrFailedRpc, userActivation).GetRawText();
        }

        if (value is DynamicValue.PathValue { DataPath: var dataPath })
        {
            this._state.NotifyPathRead(NormalizePointer(dataPath, this.BasePath));
        }

        return this.Surface.DataModel.Resolve(value, this.BasePath);
    }

    private string? ResolveArrayLiteral(
        JsonElement arrayEl,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;
        if (arrayEl.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartArray();
            foreach (JsonElement item in arrayEl.EnumerateArray())
            {
                try
                {
                    DynamicValue? itemDv = JsonSerializer.Deserialize(item, this.VersionContext.DynamicValue);
                    string? resolved = this.ResolveCore(itemDv, depth + 1, callerRole, out bool itemPendingOrFailed, userActivation);
                    hasPendingOrFailedRpc |= itemPendingOrFailed;
                    if (resolved is null)
                    {
                        writer.WriteNullValue();
                    }
                    else
                    {
                        writer.WriteStringValue(resolved);
                    }
                }
                catch (JsonException ex)
                {
                    if (this._state.Logger is not null)
                    {
                        EvaluationLog.FailedToDeserializeArrayElement(this._state.Logger, ex);
                    }

                    writer.WriteNullValue();
                }
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    private string? ResolveFunction(
        FunctionCallValue fc,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;

        if (fc.Call == "@index")
        {
            return this.EvaluateCollectionIndex(fc, depth).ToString(CultureInfo.InvariantCulture);
        }

        if (fc.Call.StartsWith('@'))
        {
            throw new A2UiEvaluationException($"Unknown system function '{fc.Call}'.")
            {
                ErrorCode = A2UiErrorCodes.ExpressionError,
            };
        }

        if (fc.Call == "formatString")
        {
            return this.ResolveFormatString(fc, depth);
        }

        bool isActivated = callerRole == FunctionCallerRole.RendererAction && userActivation;
        FunctionCallerRole argRole =
            callerRole == FunctionCallerRole.RendererAction
                ? FunctionCallerRole.RendererAction
                : FunctionCallerRole.RendererPropertyBinding;

        FunctionDefinition? def = null;
        if (
            this._state.RpcHandler is not null
            && this._state.RpcHandler.TryResolveFunction(fc.Call, fc.CatalogId, enclosingCatalogId: null, out def)
        )
        {
            if (def.AllowedCallers == AllowedCallers.AgentOnly)
            {
                throw new A2UiEvaluationException(
                    $"Function '{fc.Call}' cannot be called by renderer (allowedCallers is agentOnly)."
                )
                {
                    ErrorCode = A2UiErrorCodes.ExpressionError,
                };
            }

            if (def.RequiresUserActivation && !isActivated)
            {
                throw new A2UiEvaluationException(
                    $"Function '{fc.Call}' requires user activation and cannot be called in a non-action context."
                )
                {
                    ErrorCode = A2UiErrorCodes.ExpressionError,
                };
            }

            if (def.Implementation is null)
            {
                return this.RouteToRpcHandler(fc, depth, callerRole, out hasPendingOrFailedRpc, userActivation);
            }
        }

        if (this._state.FunctionRegistry?.IsRegistered(fc.Call) == true)
        {
            if (
                !this.TryEvaluateStringFunctionArgs(
                    fc,
                    depth,
                    argRole,
                    out Dictionary<string, string?> resolvedArgs,
                    out hasPendingOrFailedRpc,
                    userActivation
                )
            )
            {
                return null;
            }

            return this._state.FunctionRegistry.Evaluate(fc.Call, resolvedArgs, this.CreateEvaluationContext(callerRole, isActivated));
        }

        if (def?.Implementation is not null)
        {
            if (
                !this.TryEvaluateStringFunctionArgs(
                    fc,
                    depth,
                    argRole,
                    out Dictionary<string, string?> resolvedArgs,
                    out hasPendingOrFailedRpc,
                    userActivation
                )
            )
            {
                return null;
            }

            return def.Implementation(resolvedArgs);
        }

        if (this._state.FunctionRegistry is not null and not Functions.FunctionRegistry)
        {
            if (
                !this.TryEvaluateStringFunctionArgs(
                    fc,
                    depth,
                    argRole,
                    out Dictionary<string, string?> resolvedArgs,
                    out hasPendingOrFailedRpc,
                    userActivation
                )
            )
            {
                return null;
            }

            FunctionEvaluationContext evalContext = this.CreateEvaluationContext(callerRole, isActivated);

            try
            {
                string? localResult = this._state.FunctionRegistry.Evaluate(fc.Call, resolvedArgs, evalContext);
                if (localResult is not null || this._state.RpcHandler is null)
                {
                    if (localResult is null && callerRole == FunctionCallerRole.RendererAction)
                    {
                        throw new A2UiEvaluationException($"Unknown action function '{fc.Call}'.")
                        {
                            ErrorCode = A2UiErrorCodes.ExecutionError,
                        };
                    }

                    return localResult;
                }
            }
            catch (A2UiEvaluationException) when (this._state.RpcHandler is not null)
            {
                // Fall back to RPC handler if local evaluation fails for custom IFunctionRegistry.
            }
        }

        if (this._state.RpcHandler is not null)
        {
            return this.RouteToRpcHandler(fc, depth, callerRole, out hasPendingOrFailedRpc, userActivation);
        }

        if (callerRole == FunctionCallerRole.RendererAction)
        {
            throw new A2UiEvaluationException($"Unknown action function '{fc.Call}'.")
            {
                ErrorCode = A2UiErrorCodes.ExecutionError,
            };
        }

        if (this._state.Logger is not null)
        {
            EvaluationLog.NoFunctionRegistryForCall(this._state.Logger, fc.Call);
        }

        return null;
    }

    private bool TryEvaluateStringFunctionArgs(
        FunctionCallValue fc,
        int depth,
        FunctionCallerRole argRole,
        out Dictionary<string, string?> resolvedArgs,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        resolvedArgs = this.EvaluateFunctionArgs(
            fc.Call,
            fc.Args,
            argRole,
            (dv, out pending) => this.ResolveCore(dv, depth + 1, argRole, out pending, userActivation),
            fallbackValue: null,
            out hasPendingOrFailedRpc
        );
        return !hasPendingOrFailedRpc;
    }

    private FunctionEvaluationContext CreateEvaluationContext(FunctionCallerRole callerRole, bool? isUserActivated = null) =>
        new()
        {
            CallerRole = callerRole,
            IsUserActivated = isUserActivated ?? (callerRole == FunctionCallerRole.RendererAction),
            UrlLauncher = this._state.UrlLauncher,
            CollectionIndex = this.CollectionIndex,
            ProtocolVersion = this.Surface.Version.ToWireString(),
        };

    private delegate T ArgValueResolver<out T>(DynamicValue? value, out bool hasPendingOrFailedRpc);

    private Dictionary<string, T> EvaluateFunctionArgs<T>(
        string functionName,
        Dictionary<string, JsonElement>? rawArgs,
        FunctionCallerRole argRole,
        ArgValueResolver<T> resolveArg,
        T fallbackValue,
        out bool hasPendingOrFailedRpc
    )
    {
        hasPendingOrFailedRpc = false;
        Dictionary<string, T> resolvedArgs = [];
        if (rawArgs is null || rawArgs.Count == 0)
        {
            return resolvedArgs;
        }

        foreach ((string key, JsonElement jsonEl) in rawArgs)
        {
            try
            {
                DynamicValue? argValue = JsonSerializer.Deserialize(jsonEl, this.VersionContext.DynamicValue);
                resolvedArgs[key] = resolveArg(argValue, out bool argPendingOrFailed);
                hasPendingOrFailedRpc |= argPendingOrFailed;
            }
            catch (JsonException ex)
            {
                if (this._state.Logger is not null)
                {
                    EvaluationLog.FailedToDeserializeFunctionArg(this._state.Logger, key, functionName, ex);
                }

                if (argRole == FunctionCallerRole.RendererAction)
                {
                    throw;
                }

                resolvedArgs[key] = fallbackValue;
            }
        }

        return resolvedArgs;
    }

    private string? RouteToRpcHandler(
        FunctionCallValue fc,
        int depth,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc,
        bool userActivation = true
    )
    {
        hasPendingOrFailedRpc = false;

        if (this.Surface.Version != A2UiProtocolVersion.V10)
        {
            if (callerRole == FunctionCallerRole.RendererAction)
            {
                throw new A2UiEvaluationException($"Unknown function '{fc.Call}'.");
            }

            if (this._state.Logger is not null)
            {
                EvaluationLog.NoFunctionRegistryForCall(this._state.Logger, fc.Call);
            }

            return null;
        }

        string? resolvedCatalogId = !string.IsNullOrEmpty(fc.CatalogId) ? fc.CatalogId : this.Surface.CatalogId;
        if (string.IsNullOrEmpty(resolvedCatalogId))
        {
            throw new A2UiEvaluationException($"Cannot route agent function '{fc.Call}' without a catalogId.")
            {
                ErrorCode = A2UiErrorCodes.CatalogError,
            };
        }

        if (
            !string.IsNullOrEmpty(fc.CatalogId)
            && !string.Equals(fc.CatalogId, this.Surface.CatalogId, StringComparison.Ordinal)
            && !this.IsCatalogKnown(fc.CatalogId)
            && !IsRpcFunctionRegisteredForCatalog(this._state.RpcHandler, fc.Call, fc.CatalogId)
        )
        {
            throw new A2UiEvaluationException(
                $"Catalog '{fc.CatalogId}' is not registered for function '{fc.Call}'."
            )
            {
                ErrorCode = A2UiErrorCodes.CatalogError,
            };
        }

        FunctionCallerRole argRole =
            callerRole == FunctionCallerRole.RendererAction
                ? FunctionCallerRole.RendererAction
                : FunctionCallerRole.RendererPropertyBinding;

        Dictionary<string, JsonElement> resolvedArgsElements = this.EvaluateFunctionArgs(
            fc.Call,
            fc.Args,
            argRole,
            (dv, out pending) =>
                this.ResolveJsonElementCore(dv, depth + 1, argRole, out pending, userActivation) ?? DataModel.NullElement,
            fallbackValue: DataModel.NullElement,
            out bool argsPendingOrFailed
        );

        if (argsPendingOrFailed)
        {
            hasPendingOrFailedRpc = true;
            return null;
        }

        FunctionCallValue resolvedFc = new()
        {
            Call = fc.Call,
            CatalogId = resolvedCatalogId,
            Args = resolvedArgsElements,
            ReturnType = fc.ReturnType,
        };

        return this.InvokeRpcAgentFunction(fc.Call, resolvedFc, callerRole, out hasPendingOrFailedRpc);
    }

    private bool IsCatalogKnown(string catalogId) =>
        this._state.IsKnownCatalog?.Invoke(catalogId) ?? IsBuiltInCatalog(catalogId);

    internal static bool IsBuiltInCatalog(string? catalogId)
    {
        if (string.IsNullOrEmpty(catalogId))
        {
            return true;
        }

        return catalogId is "basic"
            or "minimal"
            or A2UiProtocol.BasicCatalogIdV10
            or A2UiProtocol.BasicCatalogIdV091
            or A2UiProtocol.BasicCatalogIdV09
            || catalogId.Contains("specification/v1_0/", StringComparison.Ordinal)
            || catalogId.Contains("specification/v0_9/", StringComparison.Ordinal)
            || catalogId.Contains("specification/v0_9_1/", StringComparison.Ordinal);
    }

    private static bool IsRpcFunctionRegisteredForCatalog(
        RpcHandler? handler,
        string functionName,
        string catalogId
    )
    {
        if (handler is null)
        {
            return false;
        }

        if (handler.TryGetFunction($"{catalogId}:{functionName}", out _))
        {
            return true;
        }

        return handler.TryGetFunction(functionName, out FunctionDefinition? def)
            && (def.CatalogId is null || string.Equals(def.CatalogId, catalogId, StringComparison.Ordinal));
    }

    private string? InvokeRpcAgentFunction(
        string functionName,
        FunctionCallValue resolvedFc,
        FunctionCallerRole callerRole,
        out bool hasPendingOrFailedRpc
    )
    {
        hasPendingOrFailedRpc = false;
        if (this._state.RpcHandler is null)
        {
            return null;
        }

        string? cacheKey = callerRole == FunctionCallerRole.RendererAction ? null : BuildRpcCacheKey(resolvedFc);
        if (cacheKey is not null && this._state.RpcCache is not null)
        {
            if (this._state.RpcCache.TryGetSettled(cacheKey, out bool hasError, out string? cachedValue))
            {
                if (hasError)
                {
                    hasPendingOrFailedRpc = true;
                    return null;
                }

                return cachedValue;
            }

            if (!this._state.RpcCache.TryMarkInFlight(cacheKey))
            {
                hasPendingOrFailedRpc = true;
                return null;
            }
        }

        Task<FunctionResponse> rpcTask;
        try
        {
            rpcTask = this._state.RpcHandler.InvokeAgentFunctionAsync(
                this.Surface.SurfaceId,
                resolvedFc,
                this._state.SurfaceCancellation
            );
        }
        catch (OperationCanceledException)
        {
            if (cacheKey is not null)
            {
                this._state.RpcCache?.RemoveInFlight(cacheKey);
            }

            throw;
        }
        catch (Exception ex)
        {
            if (cacheKey is not null)
            {
                this._state.RpcCache?.RemoveInFlight(cacheKey);
            }

            throw new A2UiEvaluationException($"RPC invocation of '{functionName}' failed: {ex.Message}", ex);
        }

        if (rpcTask.IsCompleted)
        {
            try
            {
                FunctionResponse response = rpcTask.GetAwaiter().GetResult();
                if (response.Error is not null)
                {
                    if (cacheKey is not null)
                    {
                        this._state.RpcCache?.Settle(cacheKey, hasError: true, value: null);
                    }

                    if (callerRole != FunctionCallerRole.RendererAction)
                    {
                        this.ReportRendererError(
                            new RendererError
                            {
                                Code = A2UiErrorCodes.ExpressionError,
                                FunctionCallId = response.FunctionCallId,
                                Message = response.Error.Message,
                            }
                        );
                    }

                    throw new A2UiEvaluationException(
                        $"RPC agent function '{functionName}' failed: {response.Error.Message} ({response.Error.Code})",
                        response.FunctionCallId
                    )
                    {
                        ErrorCode = A2UiErrorCodes.ExpressionError,
                    };
                }

                string? valStr = ExtractResponseString(response);
                if (cacheKey is not null)
                {
                    this._state.RpcCache?.Settle(cacheKey, hasError: false, value: valStr);
                }

                return valStr;
            }
            catch (OperationCanceledException)
            {
                if (cacheKey is not null)
                {
                    this._state.RpcCache?.RemoveInFlight(cacheKey);
                }

                throw;
            }
            catch (A2UiEvaluationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (cacheKey is not null)
                {
                    this._state.RpcCache?.RemoveInFlight(cacheKey);
                }

                throw new A2UiEvaluationException($"RPC invocation of '{functionName}' failed: {ex.Message}", ex);
            }
        }

        hasPendingOrFailedRpc = true;
        _ = this.ObserveRpcTaskAsync(rpcTask, cacheKey, callerRole);
        return null;
    }

    private async Task ObserveRpcTaskAsync(
        Task<FunctionResponse> rpcTask,
        string? cacheKey,
        FunctionCallerRole callerRole
    )
    {
        try
        {
            FunctionResponse response = await rpcTask.ConfigureAwait(false);
            if (response.Error is not null)
            {
                if (cacheKey is not null)
                {
                    this._state.RpcCache?.Settle(cacheKey, hasError: true, value: null);
                }

                if (!this._state.SurfaceCancellation.IsCancellationRequested)
                {
                    RendererError rendererError = new()
                    {
                        Code = A2UiErrorCodes.ExpressionError,
                        FunctionCallId = response.FunctionCallId,
                        Message = response.Error.Message,
                    };

                    this.DispatchRpcCallback(() =>
                    {
                        this.ReportRendererError(rendererError);
                        if (callerRole != FunctionCallerRole.RendererAction)
                        {
                            this._state.OnRpcSettled?.Invoke(this.Surface);
                        }
                    });
                }

                return;
            }

            if (cacheKey is not null)
            {
                string? valStr = ExtractResponseString(response);
                this._state.RpcCache?.Settle(cacheKey, hasError: false, value: valStr);
            }

            if (
                !this._state.SurfaceCancellation.IsCancellationRequested
                && callerRole != FunctionCallerRole.RendererAction
                && this._state.OnRpcSettled is not null
            )
            {
                this.DispatchRpcCallback(() => this._state.OnRpcSettled(this.Surface));
            }
        }
        catch (OperationCanceledException)
        {
            if (cacheKey is not null)
            {
                this._state.RpcCache?.RemoveInFlight(cacheKey);
            }
        }
        catch (Exception ex)
        {
            if (cacheKey is not null)
            {
                this._state.RpcCache?.RemoveInFlight(cacheKey);
            }

            if (this._state.Logger is not null)
            {
                EvaluationLog.RpcObservationFailed(this._state.Logger, ex);
            }
        }
    }

    private void DispatchRpcCallback(Action callback)
    {
        if (this._state.UiDispatcher is { } dispatcher)
        {
            dispatcher.Post(() =>
            {
                if (!this._state.SurfaceCancellation.IsCancellationRequested)
                {
                    callback();
                }
            });
            return;
        }

        if (!this._state.SurfaceCancellation.IsCancellationRequested)
        {
            callback();
        }
    }

    private static string? ExtractResponseString(FunctionResponse response) =>
        response.Value is { } val
            ? val.ValueKind switch
            {
                JsonValueKind.String => val.GetString(),
                JsonValueKind.Null => null,
                _ => val.GetRawText(),
            }
            : null;

    private static string BuildRpcCacheKey(FunctionCallValue fc)
    {
        StringBuilder sb = new();
        sb.Append(fc.CatalogId ?? string.Empty).Append(':').Append(fc.Call);
        if (fc.Args is { Count: > 0 })
        {
            foreach (KeyValuePair<string, JsonElement> kv in fc.Args.OrderBy(static p => p.Key, StringComparer.Ordinal))
            {
                sb.Append('|').Append(kv.Key).Append('=').Append(kv.Value.GetRawText());
            }
        }

        return sb.ToString();
    }

    private string ResolveFormatString(FunctionCallValue fc, int depth) =>
        ResolveFormatStringTemplate(
            fc,
            this.VersionContext,
            fc.CatalogId,
            depth,
            catchErrors: true,
            (dv, _, d) => this.ResolveCore(dv, d, FunctionCallerRole.RendererPropertyBinding, out bool _),
            (token, _, d) => this.ResolveExpressionToken(token, d),
            this._state.Logger
        );

    private string? ResolveExpressionToken(ExpressionToken token, int depth) =>
        EvaluateExpressionTokenCore(
            token,
            enclosingCatalogId: null,
            depth,
            throwOnDepthExceeded: false,
            (path, d) => this.ResolveCore(DynamicValue.FromPath(path), d, FunctionCallerRole.RendererPropertyBinding, out _),
            (fct, _, d) => this.ResolveExpressionFunctionCall(fct, d),
            this._state.Logger
        );

    private string? ResolveExpressionFunctionCall(FunctionCallToken fc, int depth)
    {
        if (fc.Name == "@index")
        {
            if (this.CollectionIndex is null)
            {
                throw new A2UiEvaluationException(IndexOutOfScopeMessage);
            }

            int offset = 0;
            if (fc.Args.TryGetValue("offset", out ExpressionToken? offsetToken))
            {
                string? offsetStr = this.ResolveExpressionToken(offsetToken, depth + 1);
                if (
                    int.TryParse(
                        offsetStr,
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out int parsedOffset
                    )
                )
                {
                    offset = parsedOffset;
                }
            }

            return (this.CollectionIndex.Value + offset).ToString(CultureInfo.InvariantCulture);
        }

        if (fc.Name.StartsWith('@'))
        {
            throw new A2UiEvaluationException($"Unknown system function '{fc.Name}'.")
            {
                ErrorCode = A2UiErrorCodes.ExpressionError,
            };
        }

        FunctionDefinition? def = null;
        this._state.RpcHandler?.TryResolveFunction(fc.Name, fc.CatalogId, enclosingCatalogId: null, out def);

        if (def is not null)
        {
            if (def.AllowedCallers == AllowedCallers.AgentOnly)
            {
                throw new A2UiEvaluationException(
                    $"Function '{fc.Name}' cannot be called by renderer (allowedCallers is agentOnly)."
                )
                {
                    ErrorCode = A2UiErrorCodes.ExpressionError,
                };
            }

            if (def.RequiresUserActivation)
            {
                throw new A2UiEvaluationException(
                    $"Function '{fc.Name}' requires user activation and cannot be called in a non-action context."
                )
                {
                    ErrorCode = A2UiErrorCodes.ExpressionError,
                };
            }
        }

        Dictionary<string, string?> resolvedArgs = [];
        foreach ((string key, ExpressionToken argToken) in fc.Args)
        {
            resolvedArgs[key] = this.ResolveExpressionToken(argToken, depth + 1);
        }

        if (this._state.FunctionRegistry is not null)
        {
            FunctionEvaluationContext evalContext = this.CreateEvaluationContext(
                FunctionCallerRole.RendererPropertyBinding
            );

            if (this._state.FunctionRegistry.IsRegistered(fc.Name))
            {
                return this._state.FunctionRegistry.Evaluate(fc.Name, resolvedArgs, evalContext);
            }

            if (this._state.FunctionRegistry is not Functions.FunctionRegistry)
            {
                try
                {
                    string? localResult = this._state.FunctionRegistry.Evaluate(fc.Name, resolvedArgs, evalContext);
                    if (localResult is not null)
                    {
                        return localResult;
                    }
                }
                catch (A2UiEvaluationException)
                {
                    // Fall through to report unimplemented template expression.
                }
            }
        }

        if (def?.Implementation is not null)
        {
            return def.Implementation(resolvedArgs);
        }

        if (this._state.Logger is not null)
        {
            EvaluationLog.NoFunctionRegistryForExpression(this._state.Logger, fc.Name);
        }

        this.ReportRendererError(
            new RendererError
            {
                Code = A2UiErrorCodes.ExpressionError,
                SurfaceId = this.Surface.SurfaceId,
                Message = $"Unknown function '{fc.Name}' in expression template.",
            }
        );

        return null;
    }

    private sealed class SessionState(
        Surface surface,
        IFunctionRegistry? functionRegistry,
        RpcHandler? rpcHandler,
        SurfaceRpcCache? rpcCache,
        IUrlLauncher? urlLauncher,
        ILogger? logger,
        Action<UserActionEventArgs>? onUserAction,
        Action<DataModelChangedEventArgs>? onDataModelChanged,
        Action<RendererError>? onRendererError,
        Action<Surface>? onRpcSettled,
        CancellationToken surfaceCancellation
    )
    {
        private readonly Lock _trackingLock = new();
        private readonly List<ReadTrackingScope> _trackingScopes = [];
        private volatile Action<string>[] _readObservers = [];

        public Surface Surface { get; } = surface;
        public IFunctionRegistry? FunctionRegistry { get; } = functionRegistry;
        public RpcHandler? RpcHandler { get; } = rpcHandler;
        public SurfaceRpcCache? RpcCache { get; } = rpcCache;
        public IUrlLauncher? UrlLauncher { get; } = urlLauncher;
        public ILogger? Logger { get; } = logger;
        public Action<UserActionEventArgs>? OnUserAction { get; } = onUserAction;
        public Action<DataModelChangedEventArgs>? OnDataModelChanged { get; } = onDataModelChanged;
        public Action<RendererError>? OnRendererError { get; } = onRendererError;
        public Action<Surface>? OnRpcSettled { get; } = onRpcSettled;
        public CancellationToken SurfaceCancellation { get; } = surfaceCancellation;
        public Func<string, bool>? IsKnownCatalog { get; set; }
        public IUiDispatcher? UiDispatcher { get; set; }

        public ReadTrackingScope BeginReadTracking(Action<string> onPathRead)
        {
            ReadTrackingScope scope = new(this, onPathRead);
            lock (this._trackingLock)
            {
                this._trackingScopes.Add(scope);
                this._readObservers = [.. this._trackingScopes.Select(static s => s.Callback)];
            }

            return scope;
        }

        public void EndReadTracking(ReadTrackingScope scope)
        {
            lock (this._trackingLock)
            {
                if (this._trackingScopes.Remove(scope))
                {
                    this._readObservers = this._trackingScopes.Count == 0
                        ? []
                        : [.. this._trackingScopes.Select(static s => s.Callback)];
                }
            }
        }

        public void NotifyPathRead(string normalizedPath)
        {
            Action<string>[] observers = this._readObservers;
            for (int i = 0; i < observers.Length; i++)
            {
                observers[i](normalizedPath);
            }
        }
    }

    private sealed class ReadTrackingScope(SessionState state, Action<string> callback) : IDisposable
    {
        private int _disposed;

        public Action<string> Callback { get; } = callback;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref this._disposed, 1) == 0)
            {
                state.EndReadTracking(this);
            }
        }
    }

    private static partial class EvaluationLog
    {
        [LoggerMessage(
            EventId = 1,
            Level = LogLevel.Warning,
            Message = "Resolve exceeded max depth ({MaxDepth}), returning null"
        )]
        public static partial void ResolveExceededMaxDepth(ILogger logger, int maxDepth);

        [LoggerMessage(
            EventId = 2,
            Level = LogLevel.Warning,
            Message = "Failed to deserialize array element for function arg"
        )]
        public static partial void FailedToDeserializeArrayElement(ILogger logger, Exception exception);

        [LoggerMessage(
            EventId = 3,
            Level = LogLevel.Warning,
            Message = "FunctionCall '{FunctionName}' encountered but no function registry configured"
        )]
        public static partial void NoFunctionRegistryForCall(ILogger logger, string functionName);

        [LoggerMessage(
            EventId = 4,
            Level = LogLevel.Warning,
            Message = "Failed to deserialize arg '{ArgName}' for function '{FunctionName}'"
        )]
        public static partial void FailedToDeserializeFunctionArg(
            ILogger logger,
            string argName,
            string functionName,
            Exception exception
        );

        [LoggerMessage(
            EventId = 5,
            Level = LogLevel.Warning,
            Message = "Failed to deserialize formatString 'value' arg"
        )]
        public static partial void FailedToDeserializeFormatStringArg(ILogger logger, Exception exception);

        [LoggerMessage(
            EventId = 6,
            Level = LogLevel.Warning,
            Message = "Failed to parse formatString template"
        )]
        public static partial void FailedToParseFormatStringTemplate(ILogger logger, Exception exception);

        [LoggerMessage(
            EventId = 7,
            Level = LogLevel.Warning,
            Message = "ResolveExpressionToken exceeded max depth ({MaxDepth})"
        )]
        public static partial void ExpressionTokenExceededMaxDepth(ILogger logger, int maxDepth);

        [LoggerMessage(
            EventId = 8,
            Level = LogLevel.Warning,
            Message = "Expression function '{FunctionName}' encountered but no function registry configured"
        )]
        public static partial void NoFunctionRegistryForExpression(ILogger logger, string functionName);

        [LoggerMessage(
            EventId = 9,
            Level = LogLevel.Warning,
            Message = "Failed to update data model at path '{Path}'"
        )]
        public static partial void FailedToUpdateDataModel(ILogger logger, string path, Exception exception);

        [LoggerMessage(
            EventId = 10,
            Level = LogLevel.Warning,
            Message = "Unhandled exception while observing async RPC task"
        )]
        public static partial void RpcObservationFailed(ILogger logger, Exception exception);
    }
}
