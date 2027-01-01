using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Tests.Rendering;

public sealed class SurfaceEvaluationSessionTests
{
    [Fact]
    public void Resolve_AllDynamicValueVariants_ReturnsExpectedStringsAndElements()
    {
        Surface surface = CreateV10Surface("""
            {
              "user": { "name": "Ada", "age": 36 },
              "enabled": true
            }
            """);
        FunctionRegistry registry = FunctionRegistry.CreateDefault();
        SurfaceEvaluationSession session = new(surface, registry);

        Assert.Equal("hello", session.Resolve(DynamicValue.FromString("hello")));
        Assert.Equal("42.5", session.Resolve(DynamicValue.FromNumber(42.5)));
        Assert.Equal("true", session.Resolve(DynamicValue.FromBool(true)));
        Assert.Equal("Ada", session.Resolve(DynamicValue.FromPath("/user/name")));

        using JsonDocument arrayDoc = JsonDocument.Parse("""[{"@path":"/user/name"},"literal",42]""");
        DynamicValue.ArrayValue arrayDv = new(arrayDoc.RootElement.Clone());
        Assert.Equal("""["Ada","literal","42"]""", session.Resolve(arrayDv));

        JsonElement? arrayEl = session.ResolveJsonElement(arrayDv);
        Assert.True(arrayEl.HasValue);
        Assert.Equal(JsonValueKind.Array, arrayEl.Value.ValueKind);
        Assert.Equal("Ada", arrayEl.Value[0].GetString());
        Assert.Equal("literal", arrayEl.Value[1].GetString());
        Assert.Equal(42, arrayEl.Value[2].GetInt32());

        DynamicValue.ObjectValue objectDv = new(
            new Dictionary<string, object?>
            {
                ["name"] = DynamicValue.FromPath("/user/name"),
                ["count"] = 7,
                ["nested"] = new Dictionary<string, object?>
                {
                    ["formatted"] = DynamicValue.FromFunctionCall(
                        new FunctionCallValue
                        {
                            Call = "formatString",
                            Args = new Dictionary<string, JsonElement>
                            {
                                ["value"] = JsonSerializer.SerializeToElement("Hi ${/user/name} (${/user/age})"),
                            },
                        }
                    ),
                },
            }
        );

        JsonElement? objectEl = session.ResolveJsonElement(objectDv);
        Assert.True(objectEl.HasValue);
        Assert.Equal("Ada", objectEl.Value.GetProperty("name").GetString());
        Assert.Equal(7, objectEl.Value.GetProperty("count").GetInt32());
        Assert.Equal("Hi Ada (36)", objectEl.Value.GetProperty("nested").GetProperty("formatted").GetString());

        string? objectStr = session.Resolve(objectDv);
        Assert.NotNull(objectStr);
        using JsonDocument parsedObject = JsonDocument.Parse(objectStr);
        Assert.Equal("Ada", parsedObject.RootElement.GetProperty("name").GetString());
        Assert.Equal("Hi Ada (36)", parsedObject.RootElement.GetProperty("nested").GetProperty("formatted").GetString());

        FunctionCallValue formatNumber = new()
        {
            Call = "formatNumber",
            Args = new Dictionary<string, JsonElement>
            {
                ["value"] = JsonSerializer.SerializeToElement(1234.5),
                ["decimals"] = JsonSerializer.SerializeToElement(1),
            },
        };
        Assert.Equal("1,234.5", session.Resolve(DynamicValue.FromFunctionCall(formatNumber)));

        FunctionCallValue andCall = new()
        {
            Call = "and",
            Args = new Dictionary<string, JsonElement>
            {
                ["values"] = ParseElement("""[{"@path":"/enabled"},true]"""),
            },
        };
        JsonElement? boolEl = session.ResolveJsonElement(DynamicValue.FromFunctionCall(andCall));
        Assert.True(boolEl.HasValue);
        Assert.Equal(JsonValueKind.True, boolEl.Value.ValueKind);
    }

    [Fact]
    public void Resolve_V10FormatStringAndCollectionIndex_EvaluatesRelativeScopeAndOffset()
    {
        Surface surface = CreateV10Surface("""
            {
              "prefix": "Item",
              "items": [
                { "title": "Alpha", "qty": 2 },
                { "title": "Beta", "qty": 5 }
              ]
            }
            """);
        SurfaceEvaluationSession root = new(surface, FunctionRegistry.CreateDefault());

        FunctionCallValue indexOutsideScope = new() { Call = "@index" };
        Assert.Throws<A2UiEvaluationException>(() => root.Resolve(DynamicValue.FromFunctionCall(indexOutsideScope)));

        SurfaceEvaluationSession scoped = root.WithScope("/items/1", index: 1);
        Assert.Equal("/items/1", scoped.BasePath);
        Assert.Equal(1, scoped.CollectionIndex);
        Assert.Equal("Beta", scoped.Resolve(DynamicValue.FromPath("title")));
        Assert.Equal("Alpha", scoped.Resolve(DynamicValue.FromPath("/items/0/title")));

        FunctionCallValue indexWithOffset = new()
        {
            Call = "@index",
            Args = new Dictionary<string, JsonElement>
            {
                ["offset"] = JsonSerializer.SerializeToElement(1),
            },
        };
        Assert.Equal("2", scoped.Resolve(DynamicValue.FromFunctionCall(indexWithOffset)));
        Assert.Equal(2, scoped.ResolveJsonElement(DynamicValue.FromFunctionCall(indexWithOffset))!.Value.GetInt32());

        FunctionCallValue template = new()
        {
            Call = "formatString",
            Args = new Dictionary<string, JsonElement>
            {
                ["value"] = JsonSerializer.SerializeToElement(
                    "${/prefix} #${@index(offset: 1)}: ${title} x${formatNumber(value: qty, decimals: 0)}"
                ),
            },
        };
        Assert.Equal("Item #2: Beta x5", scoped.Resolve(DynamicValue.FromFunctionCall(template)));

        SurfaceEvaluationSession reindexed = scoped.WithIndex(3);
        Assert.Equal("/items/1", reindexed.BasePath);
        Assert.Equal(3, reindexed.CollectionIndex);
        Assert.Equal("Item #4: Beta x5", reindexed.Resolve(DynamicValue.FromFunctionCall(template)));

        Assert.Throws<ArgumentException>(() => root.WithScope("relative/path"));
    }

    [Fact]
    public void BeginReadTracking_RecordsNormalizedPointersAcrossRootScopedAndNestedReads()
    {
        Surface surface = CreateV10Surface("""
            {
              "header": "Catalog",
              "items": [
                { "title": "Widget", "price": 9.99 }
              ],
              "meta": { "flag": true }
            }
            """);
        SurfaceEvaluationSession session = new(surface, FunctionRegistry.CreateDefault());
        List<string> recorded = [];

        using (session.BeginReadTracking(recorded.Add))
        {
            _ = session.Resolve(DynamicValue.FromPath("/header/"));
            _ = session.Resolve(DynamicValue.FromPath("meta//flag"));

            SurfaceEvaluationSession itemScope = session.WithScope("/items/0/", index: 0);
            _ = itemScope.Resolve(DynamicValue.FromPath("title"));
            _ = itemScope.Resolve(DynamicValue.FromPath("."));
            _ = itemScope.Resolve(DynamicValue.FromPath("/header"));

            DynamicValue.ObjectValue nestedObj = new(
                new Dictionary<string, object?>
                {
                    ["price"] = DynamicValue.FromPath("price"),
                }
            );
            _ = itemScope.ResolveJsonElement(nestedObj);

            using JsonDocument arrayDoc = JsonDocument.Parse("""[{"@path":"title"}]""");
            _ = itemScope.Resolve(new DynamicValue.ArrayValue(arrayDoc.RootElement.Clone()));
        }

        // Reads after disposal must not be recorded.
        _ = session.Resolve(DynamicValue.FromPath("/header"));

        Assert.Equal(
            [
                "/header",
                "/meta/flag",
                "/items/0/title",
                "/items/0",
                "/header",
                "/items/0/price",
                "/items/0/title",
            ],
            recorded
        );
    }

    [Fact]
    public void Resolve_ExceedsMaxRecursionDepth_LogsWarningAndReturnsNull()
    {
        TestLoggerProvider loggerProvider = new();
        using ILoggerFactory loggerFactory = loggerProvider.CreateFactory();
        ILogger logger = loggerFactory.CreateLogger("SessionTests");
        Surface surface = CreateV10Surface("{}");
        // Outer formatString enters expression evaluation at depth 1, so 100 nested calls reach depth 101 (> MaxResolveDepth of 100).
        string expr = "leaf";
        for (int i = 0; i < 100; i++)
        {
            expr = $"wrap(v: {expr})";
        }

        FunctionRegistry registry = new FunctionRegistryBuilder()
            .Register("wrap", static args => args.TryGetValue("v", out string? v) ? v : null)
            .Build();
        SurfaceEvaluationSession session = new(surface, registry, logger: logger);

        FunctionCallValue deepCall = new()
        {
            Call = "formatString",
            Args = new Dictionary<string, JsonElement>
            {
                ["value"] = JsonSerializer.SerializeToElement($"${{{expr}}}"),
            },
        };

        string? result = session.Resolve(DynamicValue.FromFunctionCall(deepCall));

        Assert.Equal(string.Empty, result);
        Assert.Contains(
            loggerProvider.Entries,
            static entry => entry.Level == LogLevel.Warning && entry.Message.Contains("max depth", StringComparison.OrdinalIgnoreCase)
        );
    }

    [Fact]
    public async Task RpcEvaluation_CacheMissThenAsyncSettlement_InvokesOnRpcSettledAndHitsCacheAsync()
    {
        Surface surface = CreateV10Surface("""{ "city": "Warsaw" }""");
        SurfaceRpcCache cache = new();
        using RpcHandler rpcHandler = new();
        RecordingDispatcher dispatcher = new();
        TaskCompletionSource<bool> settledTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<CallAgentFunction> outboundCalls = [];
        Surface? settledSurface = null;

        rpcHandler.MessageOutbound += msg =>
        {
            if (msg.CallAgentFunction is { } call)
            {
                outboundCalls.Add(call);
            }
        };

        SurfaceEvaluationSession session = new(
            surface,
            FunctionRegistry.CreateDefault(),
            rpcHandler: rpcHandler,
            rpcCache: cache,
            onRpcSettled: s =>
            {
                settledSurface = s;
                settledTcs.TrySetResult(true);
            }
        )
        {
            UiDispatcher = dispatcher,
        };

        DynamicValue.FunctionValue remoteCall = new(
            new FunctionCallValue
            {
                Call = "getWeather",
                Args = new Dictionary<string, JsonElement>
                {
                    ["city"] = ParseElement("""{"@path":"/city"}"""),
                },
            }
        );

        // First evaluation misses cache, emits one outbound RPC call, and returns null while pending.
        Assert.Null(session.Resolve(remoteCall));
        CallAgentFunction outbound = Assert.Single(outboundCalls);
        Assert.Equal("getWeather", outbound.CallFunction.Call);
        Assert.Equal(A2UiProtocol.BasicCatalogIdV10, outbound.CallFunction.CatalogId);
        Assert.Equal("Warsaw", outbound.CallFunction.Args!["city"].GetString());

        // Second evaluation while in flight deduplicates against SurfaceRpcCache.
        Assert.Null(session.Resolve(remoteCall));
        Assert.Single(outboundCalls);

        // Complete the RPC call and wait for settlement notification via IUiDispatcher.
        bool matched = rpcHandler.HandleAgentFunctionResponse(
            new FunctionResponse
            {
                FunctionCallId = outbound.FunctionCallId,
                Value = JsonSerializer.SerializeToElement("Sunny 22C"),
            }
        );
        Assert.True(matched);
        Assert.True(await settledTcs.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Same(surface, settledSurface);
        Assert.Equal(1, dispatcher.PostCount);

        // Third evaluation hits settled cache without sending another outbound RPC call.
        Assert.Equal("Sunny 22C", session.Resolve(remoteCall));
        Assert.Single(outboundCalls);
    }

    [Fact]
    public void SurfaceRpcCache_FifoEvictionAndInFlightLifecycle_BehavesDeterministically()
    {
        SurfaceRpcCache cache = new();

        Assert.True(cache.TryMarkInFlight("k0"));
        Assert.False(cache.TryMarkInFlight("k0"));
        cache.RemoveInFlight("k0");
        Assert.True(cache.TryMarkInFlight("k0"));

        for (int i = 0; i < 257; i++)
        {
            cache.Settle($"k{i}", hasError: i % 2 == 1, value: $"v{i}");
        }

        Assert.False(cache.TryGetSettled("k0", out _, out _));
        Assert.True(cache.TryGetSettled("k1", out bool hasError1, out string? val1));
        Assert.True(hasError1);
        Assert.Equal("v1", val1);
        Assert.True(cache.TryGetSettled("k256", out bool hasError256, out string? val256));
        Assert.False(hasError256);
        Assert.Equal("v256", val256);
    }

    [Fact]
    public void SessionCallbacksAndRoles_ForwardCallerRoleActionErrorAndDataModelUpdates()
    {
        Surface surface = CreateV10Surface("{}");
        List<FunctionCallerRole> observedRoles = [];
        List<(string Path, JsonElement? Value)> updates = [];
        List<UserActionEventArgs> actions = [];
        List<RendererError> errors = [];
        RecordingUrlLauncher urlLauncher = new();

        FunctionRegistry registry = new FunctionRegistryBuilder()
            .Register("probeRole", (_, ctx) =>
            {
                observedRoles.Add(ctx!.CallerRole);
                return ctx.UrlLauncher is not null ? "has-launcher" : "no-launcher";
            })
            .Build();

        SurfaceEvaluationSession session = new(
            surface,
            registry,
            urlLauncher: urlLauncher,
            onUserAction: actions.Add,
            onDataModelChanged: args => updates.Add((args.Path, args.Value)),
            onRendererError: errors.Add
        );

        Assert.Equal("has-launcher", session.Resolve(DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "probeRole" })));
        Assert.Equal("has-launcher", session.ResolveCheck(DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "probeRole" })));
        session.InvokeActionFunction(new FunctionCallValue { Call = "probeRole" });
        Assert.Equal(
            [
                FunctionCallerRole.RendererPropertyBinding,
                FunctionCallerRole.RendererCheck,
                FunctionCallerRole.RendererAction,
            ],
            observedRoles
        );

        session.UpdateDataModel("/greeting", "hi");
        Assert.Equal("hi", surface.DataModel.Resolve(DynamicValue.FromPath("/greeting")));
        (string updatedPath, JsonElement? updatedVal) = Assert.Single(updates);
        Assert.Equal("/greeting", updatedPath);
        Assert.Equal("hi", updatedVal!.Value.GetString());

        UserActionEventArgs action = new()
        {
            SurfaceId = surface.SurfaceId,
            ComponentId = "btn-1",
            ActionName = "submit",
        };
        session.FireUserAction(action);
        Assert.Same(action, Assert.Single(actions));

        session.ReportRendererError(new RendererError { Code = A2UiErrorCodes.ExpressionError, Message = "boom" });
        RendererError error = Assert.Single(errors);
        Assert.Equal(surface.SurfaceId, error.SurfaceId);
    }

    [Fact]
    public void UpdateDataModel_OnInvalidPointer_LogsWarningAndReportsDataError()
    {
        using TestLoggerProvider logProvider = new();
        using ILoggerFactory loggerFactory = logProvider.CreateFactory();
        Surface surface = CreateV10Surface("{}");
        List<RendererError> errors = [];
        int changedCount = 0;

        SurfaceEvaluationSession session = new(
            surface,
            FunctionRegistry.CreateDefault(),
            logger: loggerFactory.CreateLogger<SurfaceEvaluationSession>(),
            onDataModelChanged: _ => changedCount++,
            onRendererError: errors.Add
        );

        session.UpdateDataModel("/__proto__/polluted", "value");

        Assert.Equal(0, changedCount);
        RendererError error = Assert.Single(errors);
        error.Validate();
        Assert.Equal(A2UiErrorCodes.DataError, error.Code);
        Assert.Equal(surface.SurfaceId, error.SurfaceId);
        Assert.Equal("/__proto__/polluted", error.Path);
        Assert.False(string.IsNullOrEmpty(error.Message));
        Assert.Contains(logProvider.Entries, e => e.EventId.Id == 9 && e.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task ObserveRpcTaskAsync_LogsWarningOnFaultAndClearsInFlightSilentlyOnCancelAsync()
    {
        using TestLoggerProvider logProvider = new();
        using ILoggerFactory loggerFactory = logProvider.CreateFactory();
        ILogger logger = loggerFactory.CreateLogger<SurfaceEvaluationSession>();

        // Case 1: Unexpected exception during async RPC observation logs EventId 10 Warning.
        using (RpcHandler rpcHandler = new())
        {
            List<CallAgentFunction> calls = [];
            rpcHandler.MessageOutbound += msg =>
            {
                if (msg.CallAgentFunction is { } call)
                {
                    calls.Add(call);
                }
            };

            TaskCompletionSource loggedTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Surface surface = CreateV10Surface("{}");
            SurfaceRpcCache cache = new();
            SurfaceEvaluationSession session = new(
                surface,
                FunctionRegistry.CreateDefault(),
                rpcHandler: rpcHandler,
                rpcCache: cache,
                logger: new CallbackLogger(logger, entry =>
                {
                    if (entry.EventId == 10)
                    {
                        loggedTcs.TrySetResult();
                    }
                }),
                onRpcSettled: _ => throw new InvalidOperationException("settlement exploded")
            )
            {
                UiDispatcher = new RecordingDispatcher(),
            };

            DynamicValue callDv = DynamicValue.FromFunctionCall(
                new FunctionCallValue { Call = "remoteEcho", CatalogId = A2UiProtocol.BasicCatalogIdV10 }
            );
            Assert.Null(session.Resolve(callDv));
            CallAgentFunction call = Assert.Single(calls);

            rpcHandler.HandleAgentFunctionResponse(new FunctionResponse
            {
                FunctionCallId = call.FunctionCallId,
                Value = ParseElement("\"ok\""),
            });

            await loggedTcs.Task
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)
                .ConfigureAwait(true);
            Assert.Contains(logProvider.Entries, e => e.EventId.Id == 10 && e.Level == LogLevel.Warning);
        }

        // Case 2: Cancellation clears in-flight key without logging EventId 10.
        int warningCountBeforeCancel = logProvider.Entries.Count;
        using CancellationTokenSource cancelCts = new();
        using RpcHandler cancelHandler = new();
        List<CallAgentFunction> cancelCalls = [];
        cancelHandler.MessageOutbound += msg =>
        {
            if (msg.CallAgentFunction is { } call)
            {
                cancelCalls.Add(call);
            }
        };

        Surface cancelSurface = CreateV10Surface("{}");
        SurfaceRpcCache cancelCache = new();
        SurfaceEvaluationSession cancelSession = new(
            cancelSurface,
            FunctionRegistry.CreateDefault(),
            rpcHandler: cancelHandler,
            rpcCache: cancelCache,
            logger: logger,
            surfaceCancellation: cancelCts.Token
        );

        DynamicValue cancelCallDv = DynamicValue.FromFunctionCall(
            new FunctionCallValue { Call = "remoteCancel", CatalogId = A2UiProtocol.BasicCatalogIdV10 }
        );
        Assert.Null(cancelSession.Resolve(cancelCallDv));
        Assert.Single(cancelCalls);

        // Cancelling surfaceCancellation triggers OperationCanceledException inside ObserveRpcTaskAsync;
        // verify zero new EventId 10 warnings and that a retry dispatches a fresh RPC call.
        await cancelCts.CancelAsync().ConfigureAwait(true);

        SurfaceEvaluationSession retrySession = new(
            cancelSurface,
            FunctionRegistry.CreateDefault(),
            rpcHandler: cancelHandler,
            rpcCache: cancelCache,
            logger: logger
        );

        // The in-flight key is cleared on another thread after CancelAsync returns, and a wrong warning
        // would be logged after that, so retry until a call is sent and wait once more after it.
        for (int i = 0; i < 500 && cancelCalls.Count < 2; i++)
        {
            Assert.Null(retrySession.Resolve(cancelCallDv));
            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        Assert.Equal(2, cancelCalls.Count);
        Assert.Equal(warningCountBeforeCancel, logProvider.Entries.Count);
    }

    private sealed class CallbackLogger(ILogger inner, Action<(EventId EventId, LogLevel Level)> onLog) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            inner.Log(logLevel, eventId, state, exception, formatter);
            onLog((eventId, logLevel));
        }
    }

    private static Surface CreateV10Surface(string json)
    {
        Surface surface = new("surface-1", A2UiProtocol.BasicCatalogIdV10)
        {
            Version = A2UiProtocolVersion.V10,
        };
        using JsonDocument doc = JsonDocument.Parse(json);
        surface.DataModel.SetSnapshot(doc.RootElement);
        return surface;
    }

    private static JsonElement ParseElement(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private sealed class RecordingDispatcher : IUiDispatcher
    {
        public int PostCount { get; private set; }

        public bool CheckAccess() => true;

        public void Post(Action action)
        {
            this.PostCount++;
            action();
        }

        public Task InvokeAsync(Func<Task> action) => action();
    }

    private sealed class RecordingUrlLauncher : IUrlLauncher
    {
        public ValueTask OpenAsync(Uri url, bool hasUserActivation, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }
}
