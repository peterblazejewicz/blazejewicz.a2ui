using AGUI.Abstractions;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;
using Blazejewicz.AgUi.Protocol;
using Microsoft.Extensions.Logging;
using Xunit;
using CoreUserActionEventArgs = Blazejewicz.A2Ui.Core.Actions.UserActionEventArgs;

namespace Blazejewicz.A2Ui.Avalonia.Tests;

public sealed class AgentEventBridgeTests
{
    /// <summary>
    /// Deterministically flushes the background processing channel and pumps the
    /// Avalonia UI dispatcher so posted lambdas execute on the test thread.
    /// </summary>
    private static async Task DrainAndPumpAsync(AgentEventBridge bridge)
    {
        await bridge.FlushAsync().ConfigureAwait(true);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void OnUserAction_ForwardsToUserActionReceived()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        CoreUserActionEventArgs? received = null;
        bridge.UserActionReceived += (_, e) => received = e;

        var args = new CoreUserActionEventArgs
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

    [AvaloniaFact]
    public void OnUserAction_SubscriberThrows_DoesNotPropagate()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        bridge.UserActionReceived += (_, _) => throw new InvalidOperationException("boom");

        var args = new CoreUserActionEventArgs
        {
            SurfaceId = "surface-1",
            ActionName = "click",
            ComponentId = "btn-1",
        };

        // Should not throw despite subscriber throwing
        bridge.OnUserAction(this, args);
    }

    [AvaloniaFact]
    public async Task ProcessLoop_NonA2UiToolCall_IgnoredAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);
        bool surfaceCreated = false;
        sm.SurfaceCreated += (_, _) => surfaceCreated = true;

        bridge.Start();

        // Tool call with a non-A2UI name ("search") should be ignored
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-1", ToolCallName = "search" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-1", Delta = """{"query":"hello"}""" })
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-1" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        Assert.False(surfaceCreated);
    }

    [AvaloniaFact]
    public async Task ProcessLoop_RunStartedAndFinished_FiresEventsAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        bool started = false;
        bool finished = false;
        bridge.RunStarted += (_, _) => started = true;
        bridge.RunFinished += (_, _) => finished = true;

        bridge.Start();

        await bridge.WriteEventAsync(new RunStartedEvent { ThreadId = "t-1", RunId = "r-1" }).ConfigureAwait(true);
        await bridge.WriteEventAsync(new RunFinishedEvent { ThreadId = "t-1", RunId = "r-1" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        Assert.True(started);
        Assert.True(finished);
    }

    [AvaloniaFact]
    public async Task ProcessLoop_RunError_FiresErrorEventAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        string? errorMessage = null;
        bridge.RunError += (_, msg) => errorMessage = msg;

        bridge.Start();

        await bridge.WriteEventAsync(new RunErrorEvent { Message = "something went wrong" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        Assert.Equal("something went wrong", errorMessage);
    }

    [AvaloniaFact]
    public async Task ProcessLoop_TextMessageContent_FiresAgentTextDeltaAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        string? delta = null;
        bridge.AgentTextDelta += (_, d) => delta = d;

        bridge.Start();

        await bridge
            .WriteEventAsync(new TextMessageContentEvent { MessageId = "msg-1", Delta = "Hello, world!" })
            .ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        Assert.Equal("Hello, world!", delta);
    }

    // ── End-to-end tool call → surface processing tests ──

    [AvaloniaFact]
    public async Task ProcessLoop_ValidRenderUiToolCall_CreatesSurfaceAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        bool surfaceCreated = false;
        sm.SurfaceCreated += (_, _) => surfaceCreated = true;

        bridge.Start();

        // Simulate a complete render_ui tool call with a createSurface JSONL payload
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-e2e", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-e2e",
                    Delta = """{"version":"v0.9","createSurface":{"surfaceId":"e2e-test","catalogId":"basic"}}""",
                }
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-e2e" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        // the bridge should process valid render_ui tool calls
        Assert.True(surfaceCreated);
        Assert.NotNull(sm.GetSurface("e2e-test"));
        Assert.Equal("basic", sm.GetSurface("e2e-test")!.CatalogId);
    }

    [AvaloniaFact]
    public async Task ProcessLoop_ValidRenderUiToolCall_ProcessesUpdateComponentsAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        bridge.Start();

        // First tool call: createSurface
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-create", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-create",
                    Delta = """{"version":"v0.9","createSurface":{"surfaceId":"e2e-uc","catalogId":"basic"}}""",
                }
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-create" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);

        // Second tool call: updateComponents (multi-line JSONL)
        const string UpdateJsonl =
            """{"version":"v0.9","updateComponents":{"surfaceId":"e2e-uc","components":[{"id":"root","component":"Column"},{"id":"t1","component":"Text"}]}}""";

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-update", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-update", Delta = UpdateJsonl })
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-update" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        var surface = sm.GetSurface("e2e-uc");
        Assert.NotNull(surface);
        Assert.Equal(2, surface.Components.Count);
        Assert.Contains("root", surface.Components);
        Assert.Contains("t1", surface.Components);
    }

    [AvaloniaFact]
    public async Task ProcessLoop_InvalidToolCallPayload_SkipsAndContinuesAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        bridge.Start();

        // First tool call: invalid JSON payload
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-bad", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-bad", Delta = "not valid json {{{" })
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-bad" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);

        // Second tool call: valid payload — bridge should have recovered
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-good", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-good",
                    Delta = """{"version":"v0.9","createSurface":{"surfaceId":"recovered","catalogId":"basic"}}""",
                }
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-good" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        // bridge should recover from invalid payloads
        Assert.NotNull(sm.GetSurface("recovered"));
    }

    [AvaloniaFact]
    public async Task ProcessLoop_ValidV10RenderUiToolCall_CreatesSurfaceAndComponentsAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        bridge.Start();

        const string V10Jsonl =
            """{"version":"1.0","createSurface":{"surfaceId":"v10-bridge","catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json","dataModel":{"greeting":"Hello v1.0"},"components":[{"id":"root","component":"Text","text":{"@path":"/greeting"}}]}}""";

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-v10", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = "tc-v10", Delta = V10Jsonl })
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-v10" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        bridge.Stop();

        var surface = sm.GetSurface("v10-bridge");
        Assert.NotNull(surface);
        Assert.Equal(A2UiProtocolVersion.V10, surface.Version);
        Assert.Single(surface.Components);
        Assert.Equal("Hello v1.0", surface.DataModel.Resolve(DynamicValue.FromPath("/greeting")));
    }

    [AvaloniaFact]
    public async Task FlushAsync_WhenNotStartedOrAfterDispose_ThrowsInvalidOperationExceptionAsync()
    {
        var sm = new SurfaceManager();
        var bridge = new AgentEventBridge(sm);

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.FlushAsync()).ConfigureAwait(true);

        bridge.Start();
        bridge.Dispose();

        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.FlushAsync()).ConfigureAwait(true);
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

    [AvaloniaFact]
    public async Task DisposeAsync_CancelsAndAwaitsLoopCompletionAsync()
    {
        var sm = new SurfaceManager();
        var bridge = new AgentEventBridge(sm);
        await using var bridgeScope = bridge.ConfigureAwait(true);

        Assert.True(bridge.Completion.IsCompletedSuccessfully);

        bridge.Start();
        Task completion = bridge.Completion;

        await bridge
            .WriteEventAsync(new RunStartedEvent { ThreadId = "t-1", RunId = "r-1" })
            .ConfigureAwait(true);
        await DrainAndPumpAsync(bridge).ConfigureAwait(true);

        await bridge.DisposeAsync().ConfigureAwait(true);

        Assert.True(completion.IsCompletedSuccessfully);
        Assert.True(bridge.Completion.IsCompletedSuccessfully);
        await Assert.ThrowsAsync<InvalidOperationException>(() => bridge.FlushAsync()).ConfigureAwait(true);

        // Second dispose should be a safe no-op.
        await bridge.DisposeAsync().ConfigureAwait(true);
    }

    [AvaloniaFact]
    public async Task Completion_BeforeStartIsCompleted_AndSurfacesLoopFaultAsync()
    {
        var sm = new SurfaceManager();
        using var bridge = new AgentEventBridge(sm);

        Assert.True(bridge.Completion.IsCompletedSuccessfully);

        bridge.Start();
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-overflow",
                    Delta = new string('a', ToolCallArgsAccumulator.DefaultMaxBufferBytes + 1),
                }
            )
            .ConfigureAwait(true);

        InvalidOperationException ex = await Assert
            .ThrowsAsync<InvalidOperationException>(() => bridge.Completion.WaitAsync(TimeSpan.FromSeconds(5)))
            .ConfigureAwait(true);
        Assert.Contains("maximum buffer size", ex.Message, StringComparison.Ordinal);
        Assert.True(bridge.Completion.IsFaulted);
    }

    [AvaloniaFact]
    public async Task ProcessLoop_CustomA2UiToolNames_RecognizesCustomAndIgnoresRemovedDefaultAsync()
    {
        var options = new AgentEventBridgeOptions();
        options.A2UiToolNames.Remove("render_ui");
        options.A2UiToolNames.Add("custom_render");

        var sm = new SurfaceManager();
        var bridge = new AgentEventBridge(sm, options: options);
        await using var bridgeScope = bridge.ConfigureAwait(true);

        bridge.Start();

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-default", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-default",
                    Delta =
                        """{"version":"v0.9","createSurface":{"surfaceId":"ignored-default","catalogId":"basic"}}""",
                }
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-default" }).ConfigureAwait(true);

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-custom", ToolCallName = "custom_render" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-custom",
                    Delta =
                        """{"version":"v0.9","createSurface":{"surfaceId":"custom-created","catalogId":"basic"}}""",
                }
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-custom" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        await bridge.DisposeAsync().ConfigureAwait(true);

        Assert.Null(sm.GetSurface("ignored-default"));
        Assert.NotNull(sm.GetSurface("custom-created"));
    }

    [AvaloniaFact]
    public async Task ProcessLoop_ToolCallEventsWithNullOrEmptyToolCallId_LogsWarningAndContinuesAsync()
    {
        var sm = new SurfaceManager();
        using var logProvider = new TestLoggerProvider();
        using var loggerFactory = logProvider.CreateFactory();
        var bridge = new AgentEventBridge(sm, logger: loggerFactory.CreateLogger<AgentEventBridge>());
        await using var bridgeScope = bridge.ConfigureAwait(true);

        bridge.Start();

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = null!, ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = string.Empty, ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = null!, Delta = "{}" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(new ToolCallArgsEvent { ToolCallId = string.Empty, Delta = "{}" })
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = null! }).ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = string.Empty }).ConfigureAwait(true);

        await bridge
            .WriteEventAsync(new ToolCallStartEvent { ToolCallId = "tc-after", ToolCallName = "render_ui" })
            .ConfigureAwait(true);
        await bridge
            .WriteEventAsync(
                new ToolCallArgsEvent
                {
                    ToolCallId = "tc-after",
                    Delta =
                        """{"version":"v0.9","createSurface":{"surfaceId":"after-missing-id","catalogId":"basic"}}""",
                }
            )
            .ConfigureAwait(true);
        await bridge.WriteEventAsync(new ToolCallEndEvent { ToolCallId = "tc-after" }).ConfigureAwait(true);

        await DrainAndPumpAsync(bridge).ConfigureAwait(true);
        await bridge.DisposeAsync().ConfigureAwait(true);

        Assert.True(bridge.Completion.IsCompletedSuccessfully);
        Assert.NotNull(sm.GetSurface("after-missing-id"));
        Assert.Equal(6, logProvider.Entries.Count(e => e.Level == LogLevel.Warning && e.EventId.Id == 10));
    }
}
