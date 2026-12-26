using System;
using System.Collections.Generic;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Validation;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.Core.Tests.Rendering;

public sealed class CheckAndAccessibilityTests
{
    private static Surface CreateSurface(A2UiProtocolVersion version, string surfaceId = "s1", string? catalogId = "basic") =>
        new(surfaceId, catalogId) { Version = version };

    private sealed class FakeEvaluationContext(Surface surface) : IA2UiEvaluationContext
    {
        public Surface Surface { get; } = surface;

        public ILogger? Logger { get; init; }

        public Func<DynamicValue?, string?>? OnResolve { get; init; }

        public Func<DynamicValue?, string?>? OnResolveCheck { get; init; }

        public Func<DynamicValue?, FunctionCallerRole, JsonElement?>? OnResolveJsonElement { get; init; }

        public Action<FunctionCallValue>? OnInvokeActionFunction { get; init; }

        public List<UserActionEventArgs> FiredActions { get; } = [];

        public List<FunctionCallValue> InvokedFunctions { get; } = [];

        public List<RendererError> ReportedErrors { get; } = [];

        public List<(string Path, JsonElement? Value)> DataUpdates { get; } = [];

        public string? Resolve(DynamicValue? value) => this.OnResolve?.Invoke(value);

        public string? ResolveCheck(DynamicValue? value) =>
            this.OnResolveCheck is not null ? this.OnResolveCheck(value) : this.Resolve(value);

        public JsonElement? ResolveJsonElement(
            DynamicValue? value,
            FunctionCallerRole callerRole = FunctionCallerRole.RendererPropertyBinding
        ) => this.OnResolveJsonElement?.Invoke(value, callerRole);

        public void InvokeActionFunction(FunctionCallValue functionCall)
        {
            this.InvokedFunctions.Add(functionCall);
            this.OnInvokeActionFunction?.Invoke(functionCall);
        }

        public void FireUserAction(UserActionEventArgs action) => this.FiredActions.Add(action);

        public void UpdateDataModel(string path, JsonElement? value) => this.DataUpdates.Add((path, value));

        public void ReportRendererError(RendererError error) => this.ReportedErrors.Add(error);
    }

    private sealed class DefaultInterfaceMemberContext(Surface surface) : IA2UiEvaluationContext
    {
        public Surface Surface { get; } = surface;

        public string? Resolve(DynamicValue? value) => value is DynamicValue.StringValue s ? s.Value : null;

        public JsonElement? ResolveJsonElement(
            DynamicValue? value,
            FunctionCallerRole callerRole = FunctionCallerRole.RendererPropertyBinding
        ) => null;

        public void InvokeActionFunction(FunctionCallValue functionCall) => Assert.NotNull(functionCall);

        public void FireUserAction(UserActionEventArgs action) => Assert.NotNull(action);

        public void UpdateDataModel(string path, JsonElement? value)
        {
            Assert.NotNull(path);
            _ = value;
        }

        public void ReportRendererError(RendererError error) => Assert.NotNull(error);
    }

    // ── IA2UiEvaluationContext default members ────────────────────────

    [Fact]
    public void EvaluationContext_DefaultMembers_HaveExpectedBehavior()
    {
        Surface surface = CreateSurface(A2UiProtocolVersion.V10);
        IA2UiEvaluationContext context = new DefaultInterfaceMemberContext(surface);

        Assert.Null(context.CollectionIndex);
        Assert.Null(context.Logger);
        Assert.Equal("ok", context.ResolveCheck(DynamicValue.FromString("ok")));
        Assert.Same(context, context.WithIndex(3));
    }

    // ── CheckEvaluator ────────────────────────────────────────────────

    [Fact]
    public void CheckEvaluator_NoChecks_PassesAndReturnsEmpty()
    {
        ButtonComponent component = new() { Id = "btn1" };
        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10));

        Assert.True(CheckEvaluator.AllChecksPassing(component, context));
        Assert.Null(CheckEvaluator.FirstFailingCheck(component, context));
        Assert.Null(CheckEvaluator.FirstFailingMessage(component, context));
        Assert.Empty(CheckEvaluator.EvaluateAll(component, context));
    }

    [Fact]
    public void CheckEvaluator_AllPassing_ReturnsValidResults()
    {
        ButtonComponent component = new()
        {
            Id = "btn1",
            Checks =
            [
                new CheckRule { Condition = DynamicValue.FromString("c1"), Message = "err1" },
                new CheckRule { Condition = DynamicValue.FromString("c2"), Message = "err2" },
                new CheckRule { Condition = DynamicValue.FromString("c3"), Message = "err3" },
            ],
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolveCheck = value => ((DynamicValue.StringValue)value!).Value switch
            {
                "c1" => "true",
                "c2" => "TRUE",
                _ => "{\"valid\":true,\"message\":\"looks good\"}",
            },
        };

        Assert.True(CheckEvaluator.AllChecksPassing(component, context));
        Assert.Null(CheckEvaluator.FirstFailingCheck(component, context));
        Assert.Null(CheckEvaluator.FirstFailingMessage(component, context));

        IReadOnlyList<CheckEvaluationResult> all = CheckEvaluator.EvaluateAll(component, context);
        Assert.Equal(3, all.Count);
        Assert.All(all, r => Assert.True(r.IsValid));
        Assert.Equal("err3", all[2].Message);
    }

    [Theory]
    [InlineData("warning")]
    [InlineData("info")]
    public void CheckEvaluator_WarningOrInfoFailure_IsNonBlocking(string severity)
    {
        ButtonComponent component = new()
        {
            Id = "btn1",
            Checks =
            [
                new CheckRule { Condition = DynamicValue.FromPath("/checks/note") },
            ],
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolveCheck = _ => $"{{\"valid\":false,\"message\":\"heads up\",\"severity\":\"{severity}\"}}",
        };

        Assert.True(CheckEvaluator.AllChecksPassing(component, context));
        CheckEvaluationResult? first = CheckEvaluator.FirstFailingCheck(component, context);
        Assert.NotNull(first);
        Assert.False(first.Value.IsValid);
        Assert.Equal("heads up", first.Value.Message);
        Assert.Equal(severity, first.Value.Severity);
        Assert.Equal("heads up", CheckEvaluator.FirstFailingMessage(component, context));
    }

    [Fact]
    public void CheckEvaluator_ErrorFailure_BlocksValidityAndDefaultsSeverity()
    {
        ButtonComponent component = new()
        {
            Id = "btn1",
            Checks =
            [
                new CheckRule { Condition = DynamicValue.FromPath("/checks/warn") },
                new CheckRule { Condition = DynamicValue.FromPath("/checks/err"), Message = "fallback" },
            ],
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolveCheck = value => ((DynamicValue.PathValue)value!).DataPath == "/checks/warn"
                ? "{\"valid\":false,\"message\":\"warn msg\",\"severity\":\"warning\"}"
                : "{\"valid\":false}",
        };

        Assert.False(CheckEvaluator.AllChecksPassing(component, context));

        IReadOnlyList<CheckEvaluationResult> all = CheckEvaluator.EvaluateAll(component, context);
        Assert.Equal(2, all.Count);
        Assert.Equal(new CheckEvaluationResult(false, "warn msg", "warning"), all[0]);
        Assert.Equal(new CheckEvaluationResult(false, "fallback", "error"), all[1]);
    }

    [Fact]
    public void CheckEvaluator_FirstFailingCheck_ShortCircuits()
    {
        int calls = 0;
        ButtonComponent component = new()
        {
            Id = "btn1",
            Checks =
            [
                new CheckRule { Condition = DynamicValue.FromString("first"), Message = "first failed" },
                new CheckRule { Condition = DynamicValue.FromString("second"), Message = "second failed" },
            ],
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolveCheck = _ =>
            {
                calls++;
                return "false";
            },
        };

        CheckEvaluationResult? first = CheckEvaluator.FirstFailingCheck(component, context);

        Assert.NotNull(first);
        Assert.Equal("first failed", first.Value.Message);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void CheckEvaluator_MessagePrecedence_DiffersBetweenPathAndNonPath()
    {
        DynamicValue pathCond = DynamicValue.FromPath("/validation/email");
        DynamicValue fnCond = DynamicValue.FromFunctionCall(new FunctionCallValue { Call = "email" });

        ButtonComponent component = new()
        {
            Id = "btn1",
            Checks =
            [
                new CheckRule { Condition = pathCond, Message = "rule path msg" },
                new CheckRule { Condition = fnCond, Message = "rule fn msg" },
                new CheckRule { Condition = fnCond, Message = "" },
            ],
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolveCheck = _ => "{\"valid\":false,\"message\":\"json msg\"}",
        };

        IReadOnlyList<CheckEvaluationResult> all = CheckEvaluator.EvaluateAll(component, context);
        Assert.Equal("json msg", all[0].Message);
        Assert.Equal("rule fn msg", all[1].Message);
        Assert.Equal("json msg", all[2].Message);
    }

    [Fact]
    public void CheckEvaluator_InvalidOrUnexpectedJson_FallsBackToRuleMessage()
    {
        ButtonComponent component = new()
        {
            Id = "btn1",
            Checks =
            [
                new CheckRule { Condition = DynamicValue.FromString("bad1"), Message = "bad json" },
                new CheckRule { Condition = DynamicValue.FromString("bad2"), Message = "non-string msg" },
            ],
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolveCheck = value => ((DynamicValue.StringValue)value!).Value == "bad1"
                ? "{not-json}"
                : "{\"valid\":false,\"message\":123}",
        };

        IReadOnlyList<CheckEvaluationResult> all = CheckEvaluator.EvaluateAll(component, context);
        Assert.Equal(new CheckEvaluationResult(false, "bad json", "error"), all[0]);
        Assert.Equal(new CheckEvaluationResult(false, "non-string msg", "error"), all[1]);
    }

    [Fact]
    public void CheckEvaluator_ConditionThrows_LogsEventId1AndTreatsAsFailed()
    {
        using TestLoggerProvider loggerProvider = new();
        ILogger logger = loggerProvider.CreateLogger("CheckTests");
        InvalidOperationException boom = new("boom");

        ButtonComponent component = new()
        {
            Id = "btn1",
            Checks =
            [
                new CheckRule { Condition = DynamicValue.FromString("explode"), Message = "check error" },
            ],
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            Logger = logger,
            OnResolveCheck = _ => throw boom,
        };

        CheckEvaluationResult? first = CheckEvaluator.FirstFailingCheck(component, context);
        Assert.Equal(new CheckEvaluationResult(false, "check error", "error"), first);
        TestLogEntry entry = Assert.Single(loggerProvider.Entries);
        Assert.Equal(1, entry.EventId.Id);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Same(boom, entry.Exception);

        Assert.False(CheckEvaluator.AllChecksPassing(component, context));
        Assert.Equal(2, loggerProvider.Entries.Count);
    }

    // ── AccessibilityProjection ───────────────────────────────────────

    [Theory]
    [InlineData("polite", "true", "polite", true)]
    [InlineData("assertive", "TRUE", "assertive", true)]
    [InlineData("off", "false", "off", false)]
    [InlineData("invalid", "1", "off", true)]
    [InlineData(null, "0", "off", false)]
    [InlineData("polite", "nope", "polite", false)]
    public void AccessibilityProjection_V10_ProjectsAllFields(
        string? live,
        string hidden,
        string expectedLive,
        bool expectedHidden
    )
    {
        ButtonComponent component = new()
        {
            Id = "btn1",
            Accessibility = new AccessibilityAttributes
            {
                Label = DynamicValue.FromString("Submit"),
                Description = DynamicValue.FromString("Submits the form"),
                Live = live,
                Hidden = DynamicValue.FromString(hidden),
            },
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolve = value => value is DynamicValue.StringValue s ? s.Value : null,
        };

        AccessibilityProjectionResult result = AccessibilityProjection.Project(component, context);

        Assert.Equal("Submit", result.Label);
        Assert.Equal("Submits the form", result.Description);
        Assert.Equal(expectedLive, result.Live);
        Assert.Equal(expectedHidden, result.IsHidden);
    }

    [Theory]
    [InlineData(A2UiProtocolVersion.V09)]
    [InlineData(A2UiProtocolVersion.V091)]
    public void AccessibilityProjection_V09Family_IgnoresLiveAndHidden(A2UiProtocolVersion version)
    {
        ButtonComponent component = new()
        {
            Id = "btn1",
            Accessibility = new AccessibilityAttributes
            {
                Label = DynamicValue.FromString("Save"),
                Description = DynamicValue.FromString("Saves changes"),
                Live = "assertive",
                Hidden = DynamicValue.FromString("true"),
            },
        };

        FakeEvaluationContext context = new(CreateSurface(version))
        {
            OnResolve = value => value is DynamicValue.StringValue s ? s.Value : null,
        };

        AccessibilityProjectionResult result = AccessibilityProjection.Project(component, context);

        Assert.Equal("Save", result.Label);
        Assert.Equal("Saves changes", result.Description);
        Assert.Equal("off", result.Live);
        Assert.False(result.IsHidden);
    }

    [Fact]
    public void AccessibilityProjection_NullAccessibility_AndImageFallback()
    {
        ButtonComponent button = new() { Id = "btn1" };
        ImageComponent image = new()
        {
            Id = "img1",
            Description = DynamicValue.FromString("Company logo"),
            Accessibility = new AccessibilityAttributes
            {
                Label = DynamicValue.FromString(""),
                Description = DynamicValue.FromString(""),
            },
        };

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            OnResolve = value => value is DynamicValue.StringValue s ? s.Value : null,
        };

        AccessibilityProjectionResult buttonResult = AccessibilityProjection.Project(button, context);
        Assert.Equal(new AccessibilityProjectionResult(null, null, "off", false), buttonResult);

        AccessibilityProjectionResult imageResult = AccessibilityProjection.Project(image, context);
        Assert.Equal(new AccessibilityProjectionResult("Company logo", null, "off", false), imageResult);
    }

    // ── ActionDispatcher ──────────────────────────────────────────────

    [Fact]
    public void ActionDispatcher_ValidEvent_ResolvesTypedContextAndUserMessage()
    {
        Surface surface = CreateSurface(A2UiProtocolVersion.V10, surfaceId: "surface-1", catalogId: "basic-v1");
        ButtonComponent button = new() { Id = "submitBtn" };
        ComponentAction action = ComponentAction.FromEvent(
            new ActionEvent
            {
                Name = "submit",
                UserMessage = DynamicValue.FromString("Submitting order"),
                Context = new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
                {
                    ["name"] = DynamicValue.FromString("Alice"),
                    ["count"] = DynamicValue.FromNumber(3),
                    ["confirmed"] = DynamicValue.FromBool(true),
                    ["missing"] = DynamicValue.FromPath("/missing"),
                },
            }
        );

        List<FunctionCallerRole> roles = [];
        FakeEvaluationContext context = new(surface)
        {
            OnResolveJsonElement = (value, role) =>
            {
                roles.Add(role);
                return value switch
                {
                    DynamicValue.StringValue s => JsonSerializer.SerializeToElement(s.Value),
                    DynamicValue.NumberValue n => JsonSerializer.SerializeToElement(n.Value),
                    DynamicValue.BoolValue b => JsonSerializer.SerializeToElement(b.Value),
                    _ => null,
                };
            },
        };

        ActionDispatcher.Dispatch(button, action, context);

        Assert.Empty(context.ReportedErrors);
        Assert.All(roles, r => Assert.Equal(FunctionCallerRole.RendererAction, r));

        UserActionEventArgs fired = Assert.Single(context.FiredActions);
        Assert.Equal("surface-1", fired.SurfaceId);
        Assert.Equal("submitBtn", fired.ComponentId);
        Assert.Equal("submit", fired.ActionName);
        Assert.Equal("basic-v1", fired.CatalogId);
        Assert.Equal("Submitting order", fired.UserMessage);
        Assert.Equal("Alice", fired.Context["name"].GetString());
        Assert.Equal(3, fired.Context["count"].GetDouble());
        Assert.True(fired.Context["confirmed"].GetBoolean());
        Assert.Equal(JsonValueKind.Null, fired.Context["missing"].ValueKind);
    }

    [Fact]
    public void ActionDispatcher_EmptyEventName_ReportsInvalidAction()
    {
        ButtonComponent button = new() { Id = "btn1" };
        ComponentAction action = ComponentAction.FromEvent(new ActionEvent { Name = "" });
        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10, surfaceId: "s-err"));

        ActionDispatcher.Dispatch(button, action, context);

        Assert.Empty(context.FiredActions);
        RendererError error = Assert.Single(context.ReportedErrors);
        Assert.Equal(A2UiErrorCodes.InvalidAction, error.Code);
        Assert.Equal("s-err", error.SurfaceId);
    }

    [Fact]
    public void ActionDispatcher_NonStringUserMessage_ReportsInvalidActionAndAborts()
    {
        ButtonComponent button = new() { Id = "btn1" };
        ComponentAction action = ComponentAction.FromEvent(
            new ActionEvent
            {
                Name = "submit",
                UserMessage = DynamicValue.FromNumber(42),
            }
        );

        FakeEvaluationContext context = new(CreateSurface(A2UiProtocolVersion.V10, surfaceId: "s-msg"))
        {
            OnResolveJsonElement = (_, _) => JsonSerializer.SerializeToElement(42),
        };

        ActionDispatcher.Dispatch(button, action, context);

        Assert.Empty(context.FiredActions);
        RendererError error = Assert.Single(context.ReportedErrors);
        Assert.Equal(A2UiErrorCodes.InvalidAction, error.Code);
        Assert.Equal("s-msg", error.SurfaceId);
    }

    [Fact]
    public void ActionDispatcher_FunctionCall_DispatchesAndReportsErrors()
    {
        using TestLoggerProvider loggerProvider = new();
        ButtonComponent button = new() { Id = "btnFn" };
        FunctionCallValue fnCall = new() { Call = "openUrl" };
        ComponentAction action = ComponentAction.FromFunctionCall(fnCall);

        FakeEvaluationContext okContext = new(CreateSurface(A2UiProtocolVersion.V10));
        ActionDispatcher.Dispatch(button, action, okContext);
        Assert.Same(fnCall, Assert.Single(okContext.InvokedFunctions));
        Assert.Empty(okContext.ReportedErrors);

        FakeEvaluationContext fnIdErrorContext = new(CreateSurface(A2UiProtocolVersion.V10))
        {
            Logger = loggerProvider.CreateLogger("ActionTests"),
            OnInvokeActionFunction = _ => throw new A2UiEvaluationException("bad arg", "fc-123"),
        };
        ActionDispatcher.Dispatch(button, action, fnIdErrorContext);
        RendererError fnIdError = Assert.Single(fnIdErrorContext.ReportedErrors);
        Assert.Equal(A2UiErrorCodes.ExpressionError, fnIdError.Code);
        Assert.Equal("fc-123", fnIdError.FunctionCallId);
        Assert.Null(fnIdError.SurfaceId);

        FakeEvaluationContext evalCodeContext = new(CreateSurface(A2UiProtocolVersion.V10, surfaceId: "s-eval"))
        {
            OnInvokeActionFunction = _ => throw new A2UiEvaluationException("data bad")
            {
                ErrorCode = A2UiErrorCodes.DataError,
            },
        };
        ActionDispatcher.Dispatch(button, action, evalCodeContext);
        RendererError evalError = Assert.Single(evalCodeContext.ReportedErrors);
        Assert.Equal(A2UiErrorCodes.DataError, evalError.Code);
        Assert.Equal("s-eval", evalError.SurfaceId);

        FakeEvaluationContext catalogErrorContext = new(CreateSurface(A2UiProtocolVersion.V10, surfaceId: "s-cat"))
        {
            OnInvokeActionFunction = _ => throw new A2UiCatalogException("missing fn"),
        };
        ActionDispatcher.Dispatch(button, action, catalogErrorContext);
        RendererError catalogError = Assert.Single(catalogErrorContext.ReportedErrors);
        Assert.Equal(A2UiErrorCodes.ExecutionError, catalogError.Code);
        Assert.Equal("s-cat", catalogError.SurfaceId);

        TestLogEntry logEntry = Assert.Single(loggerProvider.Entries);
        Assert.Equal(15, logEntry.EventId.Id);
        Assert.Equal(LogLevel.Warning, logEntry.Level);
    }

    [Fact]
    public void ActionDispatcher_EventContextError_AndEmptyAction_ReportErrors()
    {
        ButtonComponent button = new() { Id = "btnCtx", CatalogId = "custom-cat" };
        ComponentAction contextAction = ComponentAction.FromEvent(
            new ActionEvent
            {
                Name = "save",
                Context = new Dictionary<string, DynamicValue>(StringComparer.Ordinal)
                {
                    ["bad"] = DynamicValue.FromPath("/bad"),
                },
            }
        );

        FakeEvaluationContext ctxErrContext = new(CreateSurface(A2UiProtocolVersion.V10, surfaceId: "s-ctx"))
        {
            OnResolveJsonElement = (_, _) => throw new A2UiEvaluationException("bad value", "fc-ctx"),
        };

        ActionDispatcher.Dispatch(button, contextAction, ctxErrContext);

        Assert.Empty(ctxErrContext.FiredActions);
        RendererError ctxError = Assert.Single(ctxErrContext.ReportedErrors);
        Assert.Equal(A2UiErrorCodes.ExpressionError, ctxError.Code);
        Assert.Equal("fc-ctx", ctxError.FunctionCallId);
        Assert.Null(ctxError.SurfaceId);
        Assert.Contains("bad", ctxError.Message, StringComparison.Ordinal);

        FakeEvaluationContext emptyActionContext = new(CreateSurface(A2UiProtocolVersion.V10, surfaceId: "s-empty"));
        ActionDispatcher.Dispatch(button, new ComponentAction(), emptyActionContext);

        RendererError emptyError = Assert.Single(emptyActionContext.ReportedErrors);
        Assert.Equal(A2UiErrorCodes.InvalidAction, emptyError.Code);
        Assert.Equal("s-empty", emptyError.SurfaceId);

        ComponentAction overrideCatalogAction = ComponentAction.FromEvent(new ActionEvent { Name = "ping" });
        FakeEvaluationContext overrideContext = new(CreateSurface(A2UiProtocolVersion.V10, catalogId: "basic-v1"));
        ActionDispatcher.Dispatch(button, overrideCatalogAction, overrideContext);

        UserActionEventArgs fired = Assert.Single(overrideContext.FiredActions);
        Assert.Equal("custom-cat", fired.CatalogId);
    }
}
