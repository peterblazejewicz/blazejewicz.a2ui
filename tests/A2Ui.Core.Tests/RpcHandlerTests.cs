using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class RpcHandlerTests
{
    [Fact]
    public void FunctionDefinition_RequiresUserActivation_ThrowsWhenNotRendererOnly()
    {
        var def = new FunctionDefinition
        {
            Name = "openUrl",
            CatalogId = "test",
            AllowedCallers = AllowedCallers.AgentOnly,
            RequiresUserActivation = true,
        };

        var ex = Assert.Throws<A2UiMessageValidationException>(() => def.Validate());
        Assert.Contains("RequiresUserActivation can only be true when AllowedCallers is RendererOnly", ex.Message);
    }

    [Fact]
    public void FunctionDefinition_ValidatesAllowedCallersRendererOrAgent()
    {
        var def = new FunctionDefinition
        {
            Name = "formatDate",
            CatalogId = "test",
            AllowedCallers = AllowedCallers.RendererOrAgent,
            RequiresUserActivation = false,
        };

        def.Validate(); // Should not throw
        Assert.Equal("formatDate", def.Name);
    }

    [Fact]
    public void HandleCallRendererFunction_SuccessfulExecution_ReturnsRendererFunctionResponse()
    {
        var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "add",
                CatalogId = "math",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = args =>
                {
                    int a =
                        args.TryGetValue("a", out string? aStr)
                        && int.TryParse(aStr, CultureInfo.InvariantCulture, out int aVal)
                            ? aVal
                            : 0;
                    int b =
                        args.TryGetValue("b", out string? bStr)
                        && int.TryParse(bStr, CultureInfo.InvariantCulture, out int bVal)
                            ? bVal
                            : 0;
                    return (a + b).ToString(CultureInfo.InvariantCulture);
                },
            }
        );

        using var argsDoc = JsonDocument.Parse("{\"a\": 20, \"b\": 22}");
        var argsDict = new Dictionary<string, JsonElement>();
        foreach (var prop in argsDoc.RootElement.EnumerateObject())
        {
            argsDict[prop.Name] = prop.Value.Clone();
        }

        var call = new CallRendererFunction
        {
            FunctionCallId = "call-1",
            CallFunction = new FunctionCallValue
            {
                Call = "add",
                CatalogId = "math",
                Args = argsDict,
            },
        };

        var response = handler.HandleCallRendererFunction(call);

        Assert.Equal(A2UiProtocol.Version10, response.Version);
        Assert.NotNull(response.RendererFunctionResponse);
        Assert.Equal("call-1", response.RendererFunctionResponse.FunctionCallId);
        Assert.NotNull(response.RendererFunctionResponse.Value);
        Assert.Equal("42", response.RendererFunctionResponse.Value.Value.GetString());
    }

    [Fact]
    public void HandleCallRendererFunction_UnknownFunction_ReturnsInvalidFunctionCallError()
    {
        var handler = new RpcHandler();
        var call = new CallRendererFunction
        {
            FunctionCallId = "call-unknown",
            CallFunction = new FunctionCallValue { Call = "nonExistent", CatalogId = "test" },
        };

        var response = handler.HandleCallRendererFunction(call);

        Assert.Equal(A2UiProtocol.Version10, response.Version);
        Assert.NotNull(response.RendererFunctionResponse?.Error);
        Assert.Equal("INVALID_FUNCTION_CALL", response.RendererFunctionResponse.Error.Code);
        Assert.Equal("call-unknown", response.RendererFunctionResponse.FunctionCallId);
    }

    [Fact]
    public void HandleCallRendererFunction_RequiresUserActivation_ReturnsInvalidFunctionCallError()
    {
        var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "launchApp",
                CatalogId = "test",
                AllowedCallers = AllowedCallers.RendererOnly,
                RequiresUserActivation = true,
            }
        );

        var call = new CallRendererFunction
        {
            FunctionCallId = "call-act",
            CallFunction = new FunctionCallValue { Call = "launchApp", CatalogId = "test" },
        };

        var response = handler.HandleCallRendererFunction(call);

        Assert.NotNull(response.RendererFunctionResponse?.Error);
        Assert.Equal("INVALID_FUNCTION_CALL", response.RendererFunctionResponse.Error.Code);
    }

    [Fact]
    public async Task InvokeAgentFunctionAsync_EmitsCallAgentFunction_ResolvesOnAgentResponseAsync()
    {
        var handler = new RpcHandler();
        RendererToAgentMessage? emitted = null;

        handler.MessageOutboundAsync += msg =>
        {
            emitted = msg;
            return Task.CompletedTask;
        };

        var callTask = handler.InvokeAgentFunctionAsync(
            "surface-1",
            new FunctionCallValue { Call = "fetchUserProfile" },
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(emitted);
        Assert.Equal(A2UiProtocol.Version10, emitted.Version);
        Assert.NotNull(emitted.CallAgentFunction);
        Assert.Equal("surface-1", emitted.CallAgentFunction.SurfaceId);
        string callId = emitted.CallAgentFunction.FunctionCallId;

        using var valDoc = JsonDocument.Parse("{\"name\": \"Alice\"}");
        bool handled = handler.HandleAgentFunctionResponse(
            new FunctionResponse { FunctionCallId = callId, Value = valDoc.RootElement.Clone() }
        );

        Assert.True(handled);
        var result = await callTask.ConfigureAwait(true);
        Assert.Equal(callId, result.FunctionCallId);
        Assert.NotNull(result.Value);
        Assert.Equal("Alice", result.Value.Value.GetProperty("name").GetString());
    }

    [Fact]
    public async Task CancelSurfaceCalls_CancelsPendingCallsForSurfaceAsync()
    {
        var handler = new RpcHandler();
        handler.MessageOutbound += _ => { };

        var task1 = handler.InvokeAgentFunctionAsync(
            "surface-A",
            new FunctionCallValue { Call = "f1" },
            TestContext.Current.CancellationToken
        );
        var task2 = handler.InvokeAgentFunctionAsync(
            "surface-B",
            new FunctionCallValue { Call = "f2" },
            TestContext.Current.CancellationToken
        );

        handler.CancelSurfaceCalls("surface-A");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task1);
        Assert.False(task2.IsCompleted);

        // Complete task2 cleanly
        handler.CancelSurfaceCalls("surface-B");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task2);
    }

    [Fact]
    public async Task AttachTo_CancelsOnSurfaceDeletedAsync()
    {
        var manager = new SurfaceManager();
        var handler = new RpcHandler();
        handler.AttachTo(manager);
        handler.MessageOutbound += _ => { };

        manager.Process(
            new AgentToRendererMessage
            {
                Version = A2UiProtocol.Version10,
                CreateSurface = new CreateSurface { SurfaceId = "surface-X" },
            }
        );

        var task = handler.InvokeAgentFunctionAsync(
            "surface-X",
            new FunctionCallValue { Call = "op" },
            TestContext.Current.CancellationToken
        );
        Assert.False(task.IsCompleted);

        manager.Process(
            new AgentToRendererMessage
            {
                Version = A2UiProtocol.Version10,
                DeleteSurface = new DeleteSurface { SurfaceId = "surface-X" },
            }
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public void ValidationResult_PropertiesAndDefaults()
    {
        var res1 = new ValidationResult { Valid = true };
        Assert.True(res1.Valid);
        Assert.Equal("error", res1.Severity);
        Assert.Null(res1.Code);
        Assert.Null(res1.Message);

        var res2 = new ValidationResult
        {
            Valid = false,
            Code = "TOO_SHORT",
            Message = "Minimum length is 5",
            Severity = "warning",
        };
        Assert.False(res2.Valid);
        Assert.Equal("TOO_SHORT", res2.Code);
        Assert.Equal("Minimum length is 5", res2.Message);
        Assert.Equal("warning", res2.Severity);
    }

    [Fact]
    public async Task Dispose_CancelsPendingCalls_ThrowsObjectDisposedExceptionAsync()
    {
        var handler = new RpcHandler();
        handler.MessageOutbound += _ => { };

        var task = handler.InvokeAgentFunctionAsync(
            "surface-1",
            new FunctionCallValue { Call = "fetchData" },
            TestContext.Current.CancellationToken
        );

        handler.Dispose();

        var ex = await Assert.ThrowsAsync<ObjectDisposedException>(() => task);
        Assert.Contains("RPC_DISPOSED: RpcHandler was disposed.", ex.Message);
    }

    [Fact]
    public async Task InvokeAgentFunctionAsync_WhenDisposed_ThrowsObjectDisposedExceptionAsync()
    {
        var handler = new RpcHandler();
        handler.MessageOutbound += _ => { };
        handler.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            handler.InvokeAgentFunctionAsync(
                "surface-1",
                new FunctionCallValue { Call = "fetchData" },
                TestContext.Current.CancellationToken
            )
        );
    }

    [Fact]
    public async Task InvokeAgentFunctionAsync_WhenNoListenerAttached_ThrowsInvalidOperationExceptionAsync()
    {
        var handler = new RpcHandler();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.InvokeAgentFunctionAsync(
                "surface-1",
                new FunctionCallValue { Call = "fetchData" },
                TestContext.Current.CancellationToken
            )
        );

        Assert.Contains("RPC_NO_LISTENER: No outbound message listener is attached to RpcHandler.", ex.Message);
    }

    [Fact]
    public void HandleAgentFunctionResponse_WhenDisposed_ReturnsFalse()
    {
        var handler = new RpcHandler();
        handler.Dispose();

        using var valDoc = JsonDocument.Parse("42");
        bool handled = handler.HandleAgentFunctionResponse(
            new FunctionResponse { FunctionCallId = "call-1", Value = valDoc.RootElement.Clone() }
        );

        Assert.False(handled);
    }

    [Fact]
    public void HandleAgentFunctionResponse_WhenUnknownCallId_ReturnsFalse()
    {
        var handler = new RpcHandler();

        using var valDoc = JsonDocument.Parse("42");
        bool handled = handler.HandleAgentFunctionResponse(
            new FunctionResponse { FunctionCallId = "nonexistent-call", Value = valDoc.RootElement.Clone() }
        );

        Assert.False(handled);
    }

    [Fact]
    public void ValidateComponentBindings_RejectsAgentOnlyFunctionInDynamicValue()
    {
        var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "secretServerOp",
                CatalogId = "test",
                AllowedCallers = AllowedCallers.AgentOnly,
            }
        );

        var comp = new TextComponent
        {
            Id = "txt1",
            Text = DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "secretServerOp", CatalogId = "test" }),
        };

        var ex = Assert.Throws<A2UiMessageValidationException>(() => handler.ValidateComponentBindings([comp]));
        Assert.Contains("INVALID_FUNCTION_CALL: Function 'secretServerOp' has allowedCallers set to agentOnly and cannot be called by the renderer.", ex.Message);
    }

    [Fact]
    public void ValidateComponentBindings_RejectsAgentOnlyFunctionInCheckRule()
    {
        var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "agentCheck",
                CatalogId = "test",
                AllowedCallers = AllowedCallers.AgentOnly,
            }
        );

        var comp = new TextFieldComponent
        {
            Id = "tf1",
            Checks =
            [
                new CheckRule
                {
                    Condition = DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "agentCheck" }),
                },
            ],
        };

        var ex = Assert.Throws<A2UiMessageValidationException>(() => handler.ValidateComponentBindings([comp]));
        Assert.Contains("INVALID_FUNCTION_CALL: Function 'agentCheck' has allowedCallers set to agentOnly and cannot be called by the renderer.", ex.Message);
    }

    [Fact]
    public void ValidateComponentBindings_RejectsAgentOnlyFunctionInButtonAction()
    {
        var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "agentAction",
                CatalogId = "test",
                AllowedCallers = AllowedCallers.AgentOnly,
            }
        );

        var btn = new ButtonComponent
        {
            Id = "btn1",
            Action = new ComponentAction
            {
                FunctionCall = new FunctionCallValue { Call = "agentAction" },
            },
        };

        var ex = Assert.Throws<A2UiMessageValidationException>(() => handler.ValidateComponentBindings([btn]));
        Assert.Contains("INVALID_FUNCTION_CALL: Function 'agentAction' has allowedCallers set to agentOnly and cannot be called by the renderer.", ex.Message);
    }

    [Fact]
    public void ValidateComponentBindings_RejectsAgentOnlyFunctionInNestedArg()
    {
        var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "nestedAgentOp",
                CatalogId = "test",
                AllowedCallers = AllowedCallers.AgentOnly,
            }
        );

        using var nestedDoc = JsonDocument.Parse("{\"@call\": \"nestedAgentOp\"}");
        var comp = new TextComponent
        {
            Id = "txt1",
            Text = DynamicValue.FromFunctionCall(
                new FunctionCallValue
                {
                    Call = "formatString",
                    Args = new Dictionary<string, JsonElement>
                    {
                        ["arg1"] = nestedDoc.RootElement.Clone(),
                    },
                }
            ),
        };

        var ex = Assert.Throws<A2UiMessageValidationException>(() => handler.ValidateComponentBindings([comp]));
        Assert.Contains("INVALID_FUNCTION_CALL: Function 'nestedAgentOp' has allowedCallers set to agentOnly and cannot be called by the renderer.", ex.Message);
    }

    [Fact]
    public void ValidateComponentBindings_AllowsRendererOrAgentFunction()
    {
        var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "allowedOp",
                CatalogId = "test",
                AllowedCallers = AllowedCallers.RendererOrAgent,
            }
        );

        var comp = new TextComponent
        {
            Id = "txt1",
            Text = DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "allowedOp", CatalogId = "test" }),
        };

        handler.ValidateComponentBindings([comp]); // Should not throw
    }

    [Fact]
    public void FunctionResponse_NullValueOnWire_DeserializesAndValidates()
    {
        const string Json = """{"version":"1.0","agentFunctionResponse":{"functionCallId":"call-void","value":null}}""";
        var msg = JsonSerializer.Deserialize(Json, A2UiJsonSerializerContext.Default.AgentToRendererMessage);

        Assert.NotNull(msg?.AgentFunctionResponse);
        msg.AgentFunctionResponse.Validate();
        Assert.NotNull(msg.AgentFunctionResponse.Value);
        Assert.Equal(JsonValueKind.Null, msg.AgentFunctionResponse.Value.Value.ValueKind);

        string roundTrip = JsonSerializer.Serialize(msg.AgentFunctionResponse, A2UiJsonSerializerContext.Default.FunctionResponse);
        Assert.Contains("\"value\":null", roundTrip);
    }

    [Fact]
    public void HandleCallRendererFunction_RuntimeException_ReturnsExecutionErrorCode()
    {
        using var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "failingFunc",
                CatalogId = "basic",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ => throw new InvalidOperationException("Boom"),
            }
        );

        var response = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-err",
                CallFunction = new FunctionCallValue { Call = "failingFunc", CatalogId = "basic" },
            }
        );

        Assert.Equal("EXECUTION_ERROR", response.RendererFunctionResponse?.Error?.Code);
    }

    [Fact]
    public void HandleCallRendererFunction_UnregisteredCatalog_DoesNotFallbackToOtherCatalog()
    {
        using var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "playMedia",
                CatalogId = "media_catalog",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ => "ok",
            }
        );

        var response = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-cat",
                CallFunction = new FunctionCallValue { Call = "playMedia", CatalogId = "non_existent_catalog" },
            }
        );

        Assert.Equal("INVALID_FUNCTION_CALL", response.RendererFunctionResponse?.Error?.Code);
        Assert.Contains("Catalog not found: non_existent_catalog", response.RendererFunctionResponse?.Error?.Message);
    }

    [Fact]
    public void HandleCallRendererFunction_SurfaceScopingAndIndexAtRoot_ConformsToSpec()
    {
        var manager = new SurfaceManager();
        using var handler = new RpcHandler();
        handler.AttachTo(manager);

        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "echoArgs",
                CatalogId = "basic",
                ReturnType = "object",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = args => JsonSerializer.Serialize(args),
            }
        );

        manager.Process(
            """
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "s1",
                "catalogId": "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
                "dataModel": { "secret": "hidden-val" },
                "components": [{ "id": "root", "component": "Text", "text": "hi" }]
              }
            }
            """
        );

        // 1. Unknown surfaceId -> INVALID_FUNCTION_CALL
        var unknownSurfaceResp = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "c-unknown",
                SurfaceId = "missing_surface",
                CallFunction = new FunctionCallValue { Call = "echoArgs", CatalogId = "basic" },
            }
        );
        Assert.Equal("INVALID_FUNCTION_CALL", unknownSurfaceResp.RendererFunctionResponse?.Error?.Code);
        Assert.Contains("missing_surface", unknownSurfaceResp.RendererFunctionResponse?.Error?.Message);

        // 2. Omitted surfaceId -> isolated empty data model (does not leak s1's /secret)
        using var pathDoc = JsonDocument.Parse("""{"@path": "/secret"}""");
        var isolatedResp = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "c-isolated",
                CallFunction = new FunctionCallValue
                {
                    Call = "echoArgs",
                    CatalogId = "basic",
                    Args = new Dictionary<string, JsonElement> { ["leaked"] = pathDoc.RootElement.Clone() },
                },
            }
        );
        Assert.Equal(JsonValueKind.Null, isolatedResp.RendererFunctionResponse!.Value!.Value.GetProperty("leaked").ValueKind);

        // 3. @index at root DataContext -> EXECUTION_ERROR
        using var indexDoc = JsonDocument.Parse("""{"@call": "@index"}""");
        var indexResp = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "c-index",
                SurfaceId = "s1",
                CallFunction = new FunctionCallValue
                {
                    Call = "echoArgs",
                    CatalogId = "basic",
                    Args = new Dictionary<string, JsonElement> { ["idx"] = indexDoc.RootElement.Clone() },
                },
            }
        );
        Assert.Equal("EXECUTION_ERROR", indexResp.RendererFunctionResponse?.Error?.Code);
        Assert.Contains("index", indexResp.RendererFunctionResponse?.Error?.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AttachTo_EndToEndInboundCallAndResponse_AndMulticastOutboundAsync()
    {
        var manager = new SurfaceManager();
        using var handler = new RpcHandler();
        handler.AttachTo(manager);

        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "ping",
                CatalogId = "basic",
                ReturnType = "string",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ => "pong",
            }
        );

        var listener1Messages = new List<RendererToAgentMessage>();
        var listener2Messages = new List<RendererToAgentMessage>();
        handler.MessageOutboundAsync += msg =>
        {
            listener1Messages.Add(msg);
            return Task.CompletedTask;
        };
        handler.MessageOutboundAsync += msg =>
        {
            listener2Messages.Add(msg);
            return Task.CompletedTask;
        };

        var agentTask = handler.InvokeAgentFunctionAsync(
            "s1",
            new FunctionCallValue { Call = "remoteOp", CatalogId = "basic" },
            TestContext.Current.CancellationToken
        );

        Assert.Single(listener1Messages);
        Assert.Single(listener2Messages);
        string outboundCallId = listener1Messages[0].CallAgentFunction!.FunctionCallId;

        manager.Process(
            $$"""
            {
              "version": "1.0",
              "agentFunctionResponse": {
                "functionCallId": "{{outboundCallId}}",
                "value": "settled-via-surface-manager"
              }
            }
            """
        );

        var settled = await agentTask.ConfigureAwait(true);
        Assert.Equal("settled-via-surface-manager", settled.Value?.GetString());

        manager.Process(
            """
            {
              "version": "1.0",
              "callRendererFunction": {
                "functionCallId": "in-1",
                "callFunction": {
                  "@call": "ping",
                  "catalogId": "basic"
                }
              }
            }
            """
        );

        Assert.Equal(2, listener1Messages.Count);
        Assert.Equal("pong", listener1Messages[1].RendererFunctionResponse?.Value?.GetString());
    }

    [Fact]
    public void HandleCallRendererFunction_SpecifiedCatalogMiss_FailsClosedWithoutUnqualifiedFallback()
    {
        using var handler = new RpcHandler();
        bool invoked = false;
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "unscopedOp",
                CatalogId = null,
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ =>
                {
                    invoked = true;
                    return "should-not-run";
                },
            }
        );

        // No catalogs registered: explicit catalogId still fails closed instead of falling back to unqualified name.
        RendererToAgentMessage unknownCatResp = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-unreg-cat",
                CallFunction = new FunctionCallValue { Call = "unscopedOp", CatalogId = "missing_catalog" },
            }
        );
        Assert.False(invoked);
        Assert.Equal(A2UiErrorCodes.InvalidFunctionCall, unknownCatResp.RendererFunctionResponse?.Error?.Code);
        Assert.Contains("Catalog not found: missing_catalog", unknownCatResp.RendererFunctionResponse?.Error?.Message);

        // Catalog is registered, but lacks unscopedOp: still fails closed without falling back to unqualified name.
        handler.RegisterCatalog("other_catalog");
        RendererToAgentMessage registeredMissResp = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-reg-miss",
                CallFunction = new FunctionCallValue { Call = "unscopedOp", CatalogId = "other_catalog" },
            }
        );
        Assert.False(invoked);
        Assert.Equal(A2UiErrorCodes.InvalidFunctionCall, registeredMissResp.RendererFunctionResponse?.Error?.Code);
        Assert.Contains("Function not found: unscopedOp", registeredMissResp.RendererFunctionResponse?.Error?.Message);
    }

    [Fact]
    public void HandleCallRendererFunction_NestedRendererOnlyCallInArgs_RejectedBeforeSideEffects()
    {
        using var handler = new RpcHandler();
        bool outerRan = false;
        bool rendererOnlyRan = false;
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "rendererOnlyOp",
                CatalogId = "basic",
                AllowedCallers = AllowedCallers.RendererOnly,
                Implementation = _ =>
                {
                    rendererOnlyRan = true;
                    return "secret";
                },
            }
        );
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "outerOp",
                CatalogId = "basic",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ =>
                {
                    outerRan = true;
                    return "done";
                },
            }
        );

        // Place @index first so we prove the pre-check rejects the nested rendererOnly call before evaluating any arg.
        using JsonDocument indexDoc = JsonDocument.Parse("""{"@call": "@index"}""");
        using JsonDocument nestedDoc = JsonDocument.Parse("""{"nested": [{"@call": "rendererOnlyOp"}]}""");
        RendererToAgentMessage resp = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-nested-ro",
                CallFunction = new FunctionCallValue
                {
                    Call = "outerOp",
                    CatalogId = "basic",
                    Args = new Dictionary<string, JsonElement>
                    {
                        ["first"] = indexDoc.RootElement.Clone(),
                        ["second"] = nestedDoc.RootElement.Clone(),
                    },
                },
            }
        );

        Assert.False(outerRan);
        Assert.False(rendererOnlyRan);
        Assert.Equal(A2UiErrorCodes.InvalidFunctionCall, resp.RendererFunctionResponse?.Error?.Code);
        Assert.Contains("rendererOnlyOp", resp.RendererFunctionResponse?.Error?.Message);
    }

    [Fact]
    public void HandleCallRendererFunction_AndValidateComponentBindings_EnforceDepthLimit50WithRecursionLimitExceeded()
    {
        using var handler = new RpcHandler();
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "echo",
                CatalogId = "basic",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ => "ok",
            }
        );

        // Depth 35 exceeded the old limit of 32 but is within the spec limit of 50.
        RendererToAgentMessage withinLimit = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-depth-35",
                CallFunction = new FunctionCallValue
                {
                    Call = "echo",
                    CatalogId = "basic",
                    Args = new Dictionary<string, JsonElement> { ["payload"] = BuildNestedObject(35) },
                },
            }
        );
        Assert.Null(withinLimit.RendererFunctionResponse?.Error);
        Assert.Equal("ok", withinLimit.RendererFunctionResponse?.Value?.GetString());

        RendererToAgentMessage overLimit = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-depth-51",
                CallFunction = new FunctionCallValue
                {
                    Call = "echo",
                    CatalogId = "basic",
                    Args = new Dictionary<string, JsonElement> { ["payload"] = BuildNestedObject(51) },
                },
            }
        );
        Assert.Equal(A2UiErrorCodes.RecursionLimitExceeded, overLimit.RendererFunctionResponse?.Error?.Code);

        var generic = new GenericComponent
        {
            Id = "g1",
            ComponentType = "CustomWidget",
            Properties = new Dictionary<string, JsonElement> { ["payload"] = BuildNestedObject(51) },
        };
        var ex = Assert.Throws<A2UiMessageValidationException>(() => handler.ValidateComponentBindings([generic]));
        Assert.Contains(A2UiErrorCodes.RecursionLimitExceeded, ex.Message);
    }

    [Fact]
    public void FunctionResponse_StrictOneOfSerialization_ContextAndDefaultOptions()
    {
        var errorResp = new FunctionResponse
        {
            FunctionCallId = "call-err",
            Error = new FunctionError { Code = A2UiErrorCodes.ExecutionError, Message = "failed" },
        };
        errorResp.Validate();

        string[] errorPayloads =
        [
            JsonSerializer.Serialize(errorResp, A2UiJsonSerializerContext.Default.FunctionResponse),
            JsonSerializer.Serialize(errorResp, JsonSerializerOptions.Default),
        ];
        foreach (string json in errorPayloads)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            Assert.True(doc.RootElement.TryGetProperty("error", out JsonElement errEl));
            Assert.Equal(A2UiErrorCodes.ExecutionError, errEl.GetProperty("code").GetString());
            Assert.False(doc.RootElement.TryGetProperty("value", out _));
        }

        using JsonDocument nullDoc = JsonDocument.Parse("null");
        var voidResp = new FunctionResponse
        {
            FunctionCallId = "call-void",
            Value = nullDoc.RootElement.Clone(),
        };
        voidResp.Validate();

        string[] voidPayloads =
        [
            JsonSerializer.Serialize(voidResp, A2UiJsonSerializerContext.Default.FunctionResponse),
            JsonSerializer.Serialize(voidResp, JsonSerializerOptions.Default),
        ];
        foreach (string json in voidPayloads)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            Assert.True(doc.RootElement.TryGetProperty("value", out JsonElement valEl));
            Assert.Equal(JsonValueKind.Null, valEl.ValueKind);
            Assert.False(doc.RootElement.TryGetProperty("error", out _));
        }
    }

    [Fact]
    public void HandleCallRendererFunction_NestedCatalogLessBuiltInUnderExplicitCatalog_Rejected()
    {
        using var handler = new RpcHandler();
        handler.RegisterBuiltInFunctions();
        bool outerInvoked = false;
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "outerFn",
                CatalogId = "https://example.com/custom-catalog",
                AllowedCallers = AllowedCallers.AgentOnly,
                Implementation = _ =>
                {
                    outerInvoked = true;
                    return "should-not-run";
                },
            }
        );

        using JsonDocument nestedDoc = JsonDocument.Parse(
            """{"@call":"openUrl","args":{"url":"https://example.com"}}"""
        );
        var response = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-nested-builtin",
                CallFunction = new FunctionCallValue
                {
                    Call = "outerFn",
                    CatalogId = "https://example.com/custom-catalog",
                    Args = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                    {
                        ["arg"] = nestedDoc.RootElement.Clone(),
                    },
                },
            }
        );

        Assert.False(outerInvoked);
        Assert.NotNull(response.RendererFunctionResponse?.Error);
        Assert.Equal(A2UiErrorCodes.InvalidFunctionCall, response.RendererFunctionResponse!.Error!.Code);
        Assert.Contains("rendererOnly", response.RendererFunctionResponse.Error.Message);
    }

    [Fact]
    public void HandleCallRendererFunction_UnhandledException_LogsErrorAndSanitizesWireMessage()
    {
        using var logProvider = new TestLoggerProvider();
        using var handler = new RpcHandler(loggerFactory: logProvider.CreateFactory());
        var thrown = new InvalidOperationException("sensitive-internal-detail");
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "failingFunc",
                CatalogId = "basic",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ => throw thrown,
            }
        );

        var response = handler.HandleCallRendererFunction(
            new CallRendererFunction
            {
                FunctionCallId = "call-log-err",
                CallFunction = new FunctionCallValue { Call = "failingFunc", CatalogId = "basic" },
            }
        );

        Assert.NotNull(response.RendererFunctionResponse?.Error);
        Assert.Equal(A2UiErrorCodes.ExecutionError, response.RendererFunctionResponse!.Error!.Code);
        Assert.Equal("An error occurred during function execution.", response.RendererFunctionResponse.Error.Message);

        TestLogEntry entry = Assert.Single(logProvider.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(thrown, entry.Exception);
        Assert.Contains("failingFunc", entry.Message);
        Assert.Contains("call-log-err", entry.Message);
    }

    [Fact]
    public async Task Transport_ReceivesCallAgentFunctionAndRendererFunctionResponseAsync()
    {
        var manager = new SurfaceManager();
        var transport = new RecordingTransport();
        using var handler = new RpcHandler(transport: transport);
        using IDisposable subscription = handler.AttachTo(manager);

        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "ping",
                CatalogId = "basic",
                ReturnType = "string",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ => "pong",
            }
        );

        var agentTask = handler.InvokeAgentFunctionAsync(
            "s-transport",
            new FunctionCallValue { Call = "remoteEcho", CatalogId = "basic" },
            TestContext.Current.CancellationToken
        );

        Assert.Single(transport.Sent);
        CallAgentFunction? sentCall = transport.Sent[0].CallAgentFunction;
        Assert.NotNull(sentCall);
        Assert.Equal("s-transport", sentCall.SurfaceId);

        manager.Process(
            $$"""
            {
              "version": "1.0",
              "agentFunctionResponse": {
                "functionCallId": "{{sentCall.FunctionCallId}}",
                "value": "echoed"
              }
            }
            """
        );

        FunctionResponse response = await agentTask.ConfigureAwait(true);
        Assert.Equal("echoed", response.Value?.GetString());

        manager.Process(
            """
            {
              "version": "1.0",
              "callRendererFunction": {
                "functionCallId": "in-transport-1",
                "callFunction": {
                  "@call": "ping",
                  "catalogId": "basic"
                }
              }
            }
            """
        );

        Assert.Equal(2, transport.Sent.Count);
        Assert.Equal("in-transport-1", transport.Sent[1].RendererFunctionResponse?.FunctionCallId);
        Assert.Equal("pong", transport.Sent[1].RendererFunctionResponse?.Value?.GetString());
    }

    [Fact]
    public async Task AttachTo_SubscriptionDispose_UnsubscribesAndIsIdempotentAsync()
    {
        var manager = new SurfaceManager();
        var transport = new RecordingTransport();
        using var handler = new RpcHandler(transport: transport);

        int invocations = 0;
        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "count",
                CatalogId = "basic",
                ReturnType = "string",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                Implementation = _ =>
                {
                    invocations++;
                    return invocations.ToString(CultureInfo.InvariantCulture);
                },
            }
        );

        manager.Process(
            """
            {
              "version": "1.0",
              "createSurface": {
                "surfaceId": "s-sub",
                "catalogId": "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
                "components": [{ "id": "root", "component": "Text", "text": "hi" }]
              }
            }
            """
        );

        IDisposable subscription = handler.AttachTo(manager);
        var pendingTask = handler.InvokeAgentFunctionAsync(
            "s-sub",
            new FunctionCallValue { Call = "waitOp", CatalogId = "basic" },
            TestContext.Current.CancellationToken
        );

        subscription.Dispose();
        subscription.Dispose(); // Idempotent double-dispose

        manager.Process(
            """
            {
              "version": "1.0",
              "callRendererFunction": {
                "functionCallId": "after-dispose",
                "callFunction": {
                  "@call": "count",
                  "catalogId": "basic"
                }
              }
            }
            """
        );

        Assert.Equal(0, invocations);
        Assert.Single(transport.Sent);

        // Deleting the surface must no longer cancel the call after unsubscribing.
        manager.Process(
            """
            {
              "version": "1.0",
              "deleteSurface": {
                "surfaceId": "s-sub"
              }
            }
            """
        );
        Assert.False(pendingTask.IsCompleted);

        handler.CancelAll();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pendingTask);
    }

    [Fact]
    public async Task DisposeAsync_UnsubscribesAndCancelsPendingCallsAsync()
    {
        var manager = new SurfaceManager();
        var transport = new RecordingTransport();
        int invocations = 0;
        Task<FunctionResponse> pendingTask;

        var handler = new RpcHandler(transport: transport);
        await using (handler.ConfigureAwait(false))
        {
            handler.AttachTo(manager);
            handler.RegisterFunction(
                new FunctionDefinition
                {
                    Name = "ping",
                    CatalogId = "basic",
                    ReturnType = "string",
                    AllowedCallers = AllowedCallers.RendererOrAgent,
                    Implementation = _ =>
                    {
                        invocations++;
                        return "pong";
                    },
                }
            );

            pendingTask = handler.InvokeAgentFunctionAsync(
                "s-async-dispose",
                new FunctionCallValue { Call = "remoteOp", CatalogId = "basic" },
                TestContext.Current.CancellationToken
            );
        }

        var ex = await Assert.ThrowsAsync<ObjectDisposedException>(() => pendingTask);
        Assert.Contains("RPC_DISPOSED: RpcHandler was disposed.", ex.Message);

        manager.Process(
            """
            {
              "version": "1.0",
              "callRendererFunction": {
                "functionCallId": "after-async-dispose",
                "callFunction": {
                  "@call": "ping",
                  "catalogId": "basic"
                }
              }
            }
            """
        );

        Assert.Equal(0, invocations);
        Assert.Single(transport.Sent);
    }

    [Fact]
    public async Task HandleCallRendererFunctionAsync_NativeAsyncImplementation_ReturnsTypedJsonNullAndHonorsCancellationAsync()
    {
        var handler = new RpcHandler();
        await using var _ = handler.ConfigureAwait(false);
        var gate = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken observedToken = default;
        FunctionInvocationContext? observedContext = null;

        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "asyncEcho",
                CatalogId = "basic",
                ReturnType = "object",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                AsyncImplementation = async (context, cancellationToken) =>
                {
                    observedContext = context;
                    observedToken = cancellationToken;
                    return await gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
                },
            }
        );

        handler.RegisterFunction(
            new FunctionDefinition
            {
                Name = "asyncNull",
                CatalogId = "basic",
                ReturnType = "void",
                AllowedCallers = AllowedCallers.RendererOrAgent,
                AsyncImplementation = async (_, cancellationToken) =>
                {
                    await Task.Yield();
                    cancellationToken.ThrowIfCancellationRequested();
                    return null;
                },
            }
        );

        using JsonDocument argsDoc = JsonDocument.Parse("""{"greeting": "hello", "count": 3}""");
        var args = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty prop in argsDoc.RootElement.EnumerateObject())
        {
            args[prop.Name] = prop.Value.Clone();
        }

        var call = new CallRendererFunction
        {
            SurfaceId = null,
            FunctionCallId = "async-1",
            CallFunction = new FunctionCallValue
            {
                Call = "asyncEcho",
                CatalogId = "basic",
                Args = args,
            },
        };

        // Calling the synchronous overload for an async-only function returns EXECUTION_ERROR.
        RendererToAgentMessage syncError = handler.HandleCallRendererFunction(call);
        Assert.Equal(A2UiErrorCodes.ExecutionError, syncError.RendererFunctionResponse?.Error?.Code);

        using var cts = new CancellationTokenSource();
        Task<RendererToAgentMessage> responseTask = handler.HandleCallRendererFunctionAsync(
            call,
            cancellationToken: cts.Token,
            userActivationPresent: true
        );

        Assert.False(responseTask.IsCompleted);
        Assert.NotNull(observedContext);
        Assert.Equal("hello", observedContext.Args["greeting"]);
        Assert.NotNull(observedContext.RawArgs);
        Assert.Equal(3, observedContext.RawArgs["count"].GetInt32());
        Assert.True(observedContext.UserActivationPresent);
        Assert.Equal(cts.Token, observedToken);

        using JsonDocument resultDoc = JsonDocument.Parse("""{"ok": true, "count": 3}""");
        gate.SetResult(resultDoc.RootElement.Clone());

        RendererToAgentMessage response = await responseTask.ConfigureAwait(true);
        Assert.NotNull(response.RendererFunctionResponse);
        Assert.NotNull(response.RendererFunctionResponse.Value);
        Assert.True(response.RendererFunctionResponse.Value.Value.GetProperty("ok").GetBoolean());
        Assert.Equal(3, response.RendererFunctionResponse.Value.Value.GetProperty("count").GetInt32());

        RendererToAgentMessage nullResponse = await handler.HandleCallRendererFunctionAsync(
            new CallRendererFunction
            {
                FunctionCallId = "async-null",
                CallFunction = new FunctionCallValue { Call = "asyncNull", CatalogId = "basic" },
            },
            cancellationToken: TestContext.Current.CancellationToken
        ).ConfigureAwait(true);
        Assert.NotNull(nullResponse.RendererFunctionResponse);
        Assert.NotNull(nullResponse.RendererFunctionResponse.Value);
        Assert.Equal(JsonValueKind.Null, nullResponse.RendererFunctionResponse.Value.Value.ValueKind);

        gate = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancelCts = new CancellationTokenSource();
        Task<RendererToAgentMessage> canceledTask = handler.HandleCallRendererFunctionAsync(
            call,
            cancellationToken: cancelCts.Token
        );
        await cancelCts.CancelAsync().ConfigureAwait(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceledTask);
    }

    [Fact]
    public async Task InvokeAgentFunctionAsync_AllOutboundListenersAttached_DispatchesCallAgentFunctionToAllThreeAsync()
    {
        var transport = new RecordingTransport();
        using var handler = new RpcHandler(transport: transport);
        var syncMessages = new List<RendererToAgentMessage>();
        var asyncMessages = new List<RendererToAgentMessage>();

        handler.MessageOutbound += syncMessages.Add;
        handler.MessageOutboundAsync += msg =>
        {
            asyncMessages.Add(msg);
            return Task.CompletedTask;
        };

        Task<FunctionResponse> callTask = handler.InvokeAgentFunctionAsync(
            "surface-all",
            new FunctionCallValue { Call = "remoteOp", CatalogId = "basic" },
            TestContext.Current.CancellationToken
        );

        RendererToAgentMessage transportMsg = Assert.Single(transport.Sent);
        RendererToAgentMessage syncMsg = Assert.Single(syncMessages);
        RendererToAgentMessage asyncMsg = Assert.Single(asyncMessages);

        Assert.Equal(A2UiProtocol.Version10, transportMsg.Version);
        Assert.NotNull(transportMsg.CallAgentFunction);
        Assert.Equal("surface-all", transportMsg.CallAgentFunction.SurfaceId);
        Assert.Same(transportMsg, syncMsg);
        Assert.Same(transportMsg, asyncMsg);

        string callId = transportMsg.CallAgentFunction.FunctionCallId;
        using JsonDocument valDoc = JsonDocument.Parse("\"ok\"");
        bool handled = handler.HandleAgentFunctionResponse(
            new FunctionResponse { FunctionCallId = callId, Value = valDoc.RootElement.Clone() }
        );

        Assert.True(handled);
        FunctionResponse result = await callTask.ConfigureAwait(true);
        Assert.Equal("ok", result.Value?.GetString());
    }

    private sealed class RecordingTransport : IRendererMessageTransport
    {
        public List<RendererToAgentMessage> Sent { get; } = [];

        public ValueTask SendAsync(RendererToAgentMessage message, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            this.Sent.Add(message);
            return ValueTask.CompletedTask;
        }
    }

    private static JsonElement BuildNestedObject(int depth)
    {
        string json = "0";
        for (int i = 0; i < depth; i++)
        {
            json = $$"""{"a":{{json}}}""";
        }

        using JsonDocument doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
