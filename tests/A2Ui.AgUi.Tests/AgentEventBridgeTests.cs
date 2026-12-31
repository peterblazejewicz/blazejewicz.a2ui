using System.Collections.Concurrent;
using System.Diagnostics;
using AGUI.Abstractions;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Blazejewicz.AgUi.Protocol;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Blazejewicz.A2Ui.AgUi.Tests;

public sealed class AgentEventBridgeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task DrainAndPumpAsync(AgentEventBridge bridge, TestUiDispatcher dispatcher)
    {
        await bridge.FlushAsync(Ct).ConfigureAwait(true);
        dispatcher.Drain();
    }

    [Fact]
    public void OnUserAction_ForwardsToUserActionReceived()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        UserActionEventArgs? received = null;
        bridge.UserActionReceived += (_, e) => received = e;

        var args = new UserActionEventArgs
        {
            SurfaceId = "surface-1",
            ActionName = "click",
            ComponentId = "btn-1",
        };
        bridge.OnUserAction(this, args);

        Assert.NotNull(received);
        Assert.Equal("surface-1", received.SurfaceId);
        Assert.Equal("click", received.ActionName);
        Assert.Equal("btn-1", received.ComponentId);
    }

    [Fact]
    public void OnUserAction_SubscriberThrows_DoesNotPropagate()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        bridge.UserActionReceived += (_, _) => throw new InvalidOperationException("boom");

        var args = new UserActionEventArgs
        {
            SurfaceId = "surface-1",
            ActionName = "click",
            ComponentId = "btn-1",
        };

        // Should not throw despite subscriber throwing
        bridge.OnUserAction(this, args);
    }

    [Fact]
    public async Task ProcessLoop_NonA2UiToolCall_IgnoredAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);
        bool surfaceCreated = false;
        sm.SurfaceCreated += (_, _) => surfaceCreated = true;

        bridge.Start();

        // Tool call with a non-A2UI name ("search") should be ignored
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-1", ToolCallName = "search" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-1", Delta = """{"query":"hello"}""" }, Ct)
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-1" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        Assert.False(surfaceCreated);
    }

    [Fact]
    public async Task ProcessLoop_RunStartedAndFinished_FiresEventsAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        bool started = false;
        bool finished = false;
        bridge.RunStarted += (_, _) => started = true;
        bridge.RunFinished += (_, _) => finished = true;

        bridge.Start();

        await bridge.WriteEventAsync(new RunStartedEvent { ThreadId = "t-1", RunId = "r-1" }, Ct).ConfigureAwait(true);
        await bridge.WriteEventAsync(new RunFinishedEvent { ThreadId = "t-1", RunId = "r-1" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        Assert.True(started);
        Assert.True(finished);
    }

    [Fact]
    public async Task ProcessLoop_RunError_FiresErrorEventAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        string? errorMessage = null;
        bridge.RunError += (_, msg) => errorMessage = msg;

        bridge.Start();

        await bridge.WriteEventAsync(new RunErrorEvent { Message = "something went wrong" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        Assert.Equal("something went wrong", errorMessage);
    }

    [Fact]
    public async Task ProcessLoop_TextMessageContent_FiresAgentTextDeltaAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        string? delta = null;
        bridge.AgentTextDelta += (_, d) => delta = d;

        bridge.Start();

        await bridge
            .WriteEventAsync(new TextMessageContentEvent { MessageId = "msg-1", Delta = "Hello, world!" }, Ct)
            .ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        Assert.Equal("Hello, world!", delta);
    }

    [Fact]
    public async Task ProcessLoop_ValidRenderUiToolCall_CreatesSurfaceAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        bool surfaceCreated = false;
        sm.SurfaceCreated += (_, _) => surfaceCreated = true;

        bridge.Start();

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-e2e", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-e2e",
                    Delta = """{"version":"v0.9","createSurface":{"surfaceId":"e2e-test","catalogId":"basic"}}""",
                },
                Ct
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-e2e" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        Assert.True(surfaceCreated);
        Assert.NotNull(sm.GetSurface("e2e-test"));
        Assert.Equal("basic", sm.GetSurface("e2e-test")!.CatalogId);
    }

    [Fact]
    public async Task ProcessLoop_ValidRenderUiToolCall_ProcessesUpdateComponentsAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        bridge.Start();

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-create", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-create",
                    Delta = """{"version":"v0.9","createSurface":{"surfaceId":"e2e-uc","catalogId":"basic"}}""",
                },
                Ct
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-create" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);

        const string UpdateJsonl =
            """{"version":"v0.9","updateComponents":{"surfaceId":"e2e-uc","components":[{"id":"root","component":"Column"},{"id":"t1","component":"Text"}]}}""";

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-update", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-update", Delta = UpdateJsonl }, Ct)
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-update" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        var surface = sm.GetSurface("e2e-uc");
        Assert.NotNull(surface);
        Assert.Equal(2, surface.Components.Count);
        Assert.Contains("root", surface.Components);
        Assert.Contains("t1", surface.Components);
    }

    [Fact]
    public async Task ProcessLoop_InvalidToolCallPayload_SkipsAndContinuesAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        bridge.Start();

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-bad", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-bad", Delta = "not valid json {{{" }, Ct)
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-bad" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-good", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-good",
                    Delta = """{"version":"v0.9","createSurface":{"surfaceId":"recovered","catalogId":"basic"}}""",
                },
                Ct
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-good" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        Assert.NotNull(sm.GetSurface("recovered"));
    }

    [Fact]
    public async Task ProcessLoop_ValidV10RenderUiToolCall_CreatesSurfaceAndComponentsAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        bridge.Start();

        const string V10Jsonl =
            """{"version":"1.0","createSurface":{"surfaceId":"v10-bridge","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json","dataModel":{"greeting":"Hello v1.0"},"components":[{"id":"root","component":"Text","text":{"@path":"/greeting"}}]}}""";

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-v10", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-v10", Delta = V10Jsonl }, Ct)
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-v10" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        bridge.Stop();

        var surface = sm.GetSurface("v10-bridge");
        Assert.NotNull(surface);
        Assert.Equal(A2UiProtocolVersion.V10, surface.Version);
        Assert.Single(surface.Components);
        Assert.Equal("Hello v1.0", surface.DataModel.Resolve(DynamicValue.FromPath("/greeting")));
    }

    [Fact]
    public async Task FlushAsync_WhenNotStartedOrAfterDispose_ThrowsInvalidOperationExceptionAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        var bridge = new AgentEventBridge(sm, dispatcher);

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.FlushAsync(Ct)).ConfigureAwait(true);

        bridge.Start();
        bridge.Dispose();

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.FlushAsync(Ct)).ConfigureAwait(true);
    }

    [Fact]
    public void AgentEventBridgeOptions_DefaultsAndValidation()
    {
        var options = new AgentEventBridgeOptions();

        Assert.Equal(1024, options.ChannelCapacity);
        Assert.Equal(StringComparer.Ordinal, options.A2UiToolNames.Comparer);
        Assert.True(options.A2UiToolNames.SetEquals(["render_ui", "update_surface"]));

        Assert.Throws<ArgumentOutOfRangeException>(() => options.ChannelCapacity = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => options.ChannelCapacity = -1);

        options.ChannelCapacity = 64;
        Assert.Equal(64, options.ChannelCapacity);
    }

    [Fact]
    public async Task DisposeAsync_CancelsAndAwaitsLoopCompletionAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        var bridge = new AgentEventBridge(sm, dispatcher);
        await using var bridgeScope = bridge.ConfigureAwait(true);

        Assert.True(bridge.Completion.IsCompletedSuccessfully);

        bridge.Start();
        Task completion = bridge.Completion;

        await bridge
            .WriteEventAsync(new RunStartedEvent { ThreadId = "t-1", RunId = "r-1" }, Ct)
            .ConfigureAwait(true);
        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);

        await bridge.DisposeAsync().ConfigureAwait(true);

        Assert.True(completion.IsCompletedSuccessfully);
        Assert.True(bridge.Completion.IsCompletedSuccessfully);
        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.FlushAsync(Ct)).ConfigureAwait(true);

        // Second dispose should be a safe no-op.
        await bridge.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Completion_BeforeStartIsCompleted_AndSurfacesLoopFaultAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var bridge = new AgentEventBridge(sm, dispatcher);

        Assert.True(bridge.Completion.IsCompletedSuccessfully);

        bridge.Start();
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-overflow",
                    Delta = new string('a', ToolCallArgsAccumulator.DefaultMaxBufferBytes + 1),
                },
                Ct
            )
            .ConfigureAwait(true);

        InvalidOperationException ex = await Assert
            .ThrowsAsync<InvalidOperationException>(() => bridge.Completion.WaitAsync(TimeSpan.FromSeconds(5), Ct))
            .ConfigureAwait(true);
        Assert.Contains("maximum buffer size", ex.Message, StringComparison.Ordinal);
        Assert.True(bridge.Completion.IsFaulted);
    }

    [Fact]
    public async Task ProcessLoop_CustomA2UiToolNames_RecognizesCustomAndIgnoresRemovedDefaultAsync()
    {
        var options = new AgentEventBridgeOptions();
        options.A2UiToolNames.Remove("render_ui");
        options.A2UiToolNames.Add("custom_render");

        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        var bridge = new AgentEventBridge(sm, dispatcher, options: options);
        await using var bridgeScope = bridge.ConfigureAwait(true);

        bridge.Start();

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-default", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-default",
                    Delta =
                        """{"version":"v0.9","createSurface":{"surfaceId":"ignored-default","catalogId":"basic"}}""",
                },
                Ct
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-default" }, Ct).ConfigureAwait(true);

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-custom", ToolCallName = "custom_render" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-custom",
                    Delta =
                        """{"version":"v0.9","createSurface":{"surfaceId":"custom-created","catalogId":"basic"}}""",
                },
                Ct
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-custom" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        await bridge.DisposeAsync().ConfigureAwait(true);

        Assert.Null(sm.GetSurface("ignored-default"));
        Assert.NotNull(sm.GetSurface("custom-created"));
    }

    [Fact]
    public async Task ProcessLoop_ToolCallEventsWithNullOrEmptyToolCallId_LogsWarningAndContinuesAsync()
    {
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        using var logProvider = new TestLoggerProvider();
        using var loggerFactory = logProvider.CreateFactory();
        var bridge = new AgentEventBridge(sm, dispatcher, logger: loggerFactory.CreateLogger<AgentEventBridge>());
        await using var bridgeScope = bridge.ConfigureAwait(true);

        bridge.Start();

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = null!, ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = string.Empty, ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = null!, Delta = "{}" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = string.Empty, Delta = "{}" }, Ct)
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = null! }, Ct).ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = string.Empty }, Ct).ConfigureAwait(true);

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-after", ToolCallName = "render_ui" }, Ct)
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-after",
                    Delta =
                        """{"version":"v0.9","createSurface":{"surfaceId":"after-missing-id","catalogId":"basic"}}""",
                },
                Ct
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-after" }, Ct).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        await bridge.DisposeAsync().ConfigureAwait(true);

        Assert.True(bridge.Completion.IsCompletedSuccessfully);
        Assert.NotNull(sm.GetSurface("after-missing-id"));
        Assert.Equal(6, logProvider.Entries.Count(e => e.Level == LogLevel.Warning && e.EventId.Id == 10));
    }

    [Fact]
    public async Task ProcessLoop_EmitsA2UiAgUiTelemetrySpansAsync()
    {
        using var listener = new TestActivityListener(A2UiAgUiTelemetry.ActivitySourceName);
        // The listener records the spans of the whole process, and a bridge that another test did not wait for
        // can still start its loop now. The spans of this bridge have the trace id of this activity.
        using Activity testActivity = new Activity("test").Start();
        var sm = new SurfaceManager();
        var dispatcher = new TestUiDispatcher();
        var bridge = new AgentEventBridge(sm, dispatcher);
        await using var bridgeScope = bridge.ConfigureAwait(true);

        bridge.Start();
        await bridge.WriteEventAsync(new RunStartedEvent { ThreadId = "t-1", RunId = "r-1" }, Ct).ConfigureAwait(true);
        await DrainAndPumpAsync(bridge, dispatcher).ConfigureAwait(true);
        await bridge.DisposeAsync().ConfigureAwait(true);

        Activity dispatchSpan = Assert.Single(
            listener.StoppedActivities,
            a => a.TraceId == testActivity.TraceId && a.OperationName == "EventBridge.DispatchEvent"
        );
        Assert.Equal(ActivityKind.Internal, dispatchSpan.Kind);
        Assert.Equal(nameof(RunStartedEvent), dispatchSpan.GetTagItem("a2ui.event_type"));
        Assert.Equal(1, dispatchSpan.GetTagItem("a2ui.event_index"));

        Activity loopSpan = Assert.Single(
            listener.StoppedActivities,
            a => a.TraceId == testActivity.TraceId && a.OperationName == "EventBridge.ProcessLoop"
        );
        Assert.Equal(ActivityKind.Consumer, loopSpan.Kind);
        Assert.Equal(ActivityStatusCode.Unset, loopSpan.Status);
    }

    [Fact]
    public void AddA2UiAgUi_SupportsSingletonAndScopedLifetimes()
    {
        var singletonServices = new ServiceCollection();
        singletonServices.AddA2UiCore();
        singletonServices.AddSingleton<IUiDispatcher, TestUiDispatcher>();
        singletonServices.AddA2UiAgUi(opts => opts.ChannelCapacity = 128);

        using ServiceProvider singletonProvider = singletonServices.BuildServiceProvider();
        AgentEventBridge firstSingleton = singletonProvider.GetRequiredService<AgentEventBridge>();
        AgentEventBridge secondSingleton = singletonProvider.GetRequiredService<AgentEventBridge>();
        Assert.Same(firstSingleton, secondSingleton);

        var scopedServices = new ServiceCollection();
        scopedServices.AddA2UiCore(ServiceLifetime.Scoped);
        scopedServices.AddScoped<IUiDispatcher, TestUiDispatcher>();
        scopedServices.AddA2UiAgUi(lifetime: ServiceLifetime.Scoped);

        using ServiceProvider scopedProvider = scopedServices.BuildServiceProvider();
        using IServiceScope scopeA = scopedProvider.CreateScope();
        using IServiceScope scopeB = scopedProvider.CreateScope();
        AgentEventBridge bridgeA1 = scopeA.ServiceProvider.GetRequiredService<AgentEventBridge>();
        AgentEventBridge bridgeA2 = scopeA.ServiceProvider.GetRequiredService<AgentEventBridge>();
        AgentEventBridge bridgeB = scopeB.ServiceProvider.GetRequiredService<AgentEventBridge>();
        Assert.Same(bridgeA1, bridgeA2);
        Assert.NotSame(bridgeA1, bridgeB);
    }

    private sealed class TestUiDispatcher : IUiDispatcher
    {
        private readonly ConcurrentQueue<Action> _pending = new();

        public bool CheckAccess() => true;

        public void Post(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            this._pending.Enqueue(action);
        }

        public async Task InvokeAsync(Func<Task> action)
        {
            ArgumentNullException.ThrowIfNull(action);
            await action().ConfigureAwait(false);
        }

        public void Drain()
        {
            while (this._pending.TryDequeue(out Action? action))
            {
                action();
            }
        }
    }
}
