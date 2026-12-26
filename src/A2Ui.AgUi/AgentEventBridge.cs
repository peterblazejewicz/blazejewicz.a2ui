using System.Diagnostics;
using System.Text.Json;
using System.Threading.Channels;
using AGUI.Abstractions;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Blazejewicz.AgUi.Protocol;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Blazejewicz.A2Ui.AgUi;

/// <summary>
/// In-process bridge between an AG-UI agent and the A2UI <see cref="SurfaceManager"/>.
/// Uses <see cref="Channel{T}"/> for zero-serialization event passing and dispatches UI callbacks
/// exclusively through the injected <see cref="IUiDispatcher"/>.
/// Only processes tool calls named in <see cref="AgentEventBridgeOptions.A2UiToolNames"/> as A2UI messages.
/// </summary>
public sealed class AgentEventBridge : IDisposable, IAsyncDisposable
{
    private readonly Channel<BaseEvent> _channel;
    private readonly SurfaceManager _surfaceManager;
    private readonly IUiDispatcher _dispatcher;
    private readonly ILogger<AgentEventBridge> _logger;
    private readonly AgentEventBridgeOptions _options;
    private readonly ToolCallArgsAccumulator _accumulator = new();
    private readonly Dictionary<string, string> _toolNames = [];
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentEventBridge"/> class.
    /// </summary>
    /// <param name="surfaceManager">Surface manager to dispatch A2UI messages to.</param>
    /// <param name="dispatcher">UI thread dispatcher used to marshal callbacks and surface mutations.</param>
    /// <param name="logger">Optional logger for diagnostics.</param>
    /// <param name="options">Optional bridge configuration options.</param>
    [ActivatorUtilitiesConstructor]
    public AgentEventBridge(
        SurfaceManager surfaceManager,
        IUiDispatcher dispatcher,
        ILogger<AgentEventBridge>? logger = null,
        AgentEventBridgeOptions? options = null
    )
    {
        ArgumentNullException.ThrowIfNull(surfaceManager);
        ArgumentNullException.ThrowIfNull(dispatcher);
        this._surfaceManager = surfaceManager;
        this._dispatcher = dispatcher;
        this._logger = logger ?? NullLogger<AgentEventBridge>.Instance;
        this._options = options ?? new AgentEventBridgeOptions();
        this._channel = Channel.CreateBounded<BaseEvent>(
            new BoundedChannelOptions(this._options.ChannelCapacity) { FullMode = BoundedChannelFullMode.Wait }
        );
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentEventBridge"/> class using an <see cref="ILoggerFactory"/>.
    /// </summary>
    /// <param name="surfaceManager">Surface manager to dispatch A2UI messages to.</param>
    /// <param name="dispatcher">UI thread dispatcher used to marshal callbacks and surface mutations.</param>
    /// <param name="loggerFactory">Optional logger factory for diagnostics.</param>
    /// <param name="capacity">Bounded channel capacity for event buffering.</param>
    public AgentEventBridge(
        SurfaceManager surfaceManager,
        IUiDispatcher dispatcher,
        ILoggerFactory? loggerFactory,
        int capacity = 1024
    )
        : this(
            surfaceManager,
            dispatcher,
            loggerFactory?.CreateLogger<AgentEventBridge>(),
            new AgentEventBridgeOptions { ChannelCapacity = capacity }
        )
    { }

    /// <summary>
    /// Gets the task representing the background processing loop,
    /// or <see cref="Task.CompletedTask"/> if the bridge has not been started.
    /// </summary>
    public Task Completion => this._loopTask ?? Task.CompletedTask;

    /// <summary>Write an event from the agent (call from agent thread).</summary>
    public ValueTask WriteEventAsync(BaseEvent evt, CancellationToken ct = default) =>
        this._channel.Writer.WriteAsync(evt, ct);

    /// <summary>Start processing events on a background task.</summary>
    public void Start()
    {
        var nextCts = new CancellationTokenSource();
        CancellationTokenSource? previous = Interlocked.Exchange(ref this._cts, nextCts);
        previous?.Cancel();
        previous?.Dispose();
        CancellationToken token = nextCts.Token;
        this._loopTask = Task.Run(() => this.ProcessLoopAsync(token));
    }

    /// <summary>Stops the background processing loop by cancelling its token.</summary>
    public void Stop() => this._cts?.Cancel();

    /// <summary>Stops the bridge by cancelling the processing loop and disposing its token source.</summary>
    public void Dispose()
    {
        CancellationTokenSource? cts = Interlocked.Exchange(ref this._cts, null);
        try
        {
            cts?.Cancel();
            this._channel.Writer.TryComplete();
        }
        finally
        {
            cts?.Dispose();
        }
    }

    /// <summary>
    /// Stops the bridge by cancelling the processing loop, completing the channel writer,
    /// awaiting loop shutdown, and disposing its token source.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        CancellationTokenSource? cts = Interlocked.Exchange(ref this._cts, null);
        try
        {
            if (cts is not null)
            {
                await cts.CancelAsync().ConfigureAwait(false);
            }

            this._channel.Writer.TryComplete();

            Task? loopTask = this._loopTask;
            if (loopTask is not null)
            {
                try
                {
                    await loopTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Normal shutdown cancellation.
                }
            }
        }
        finally
        {
            cts?.Dispose();
        }
    }

    /// <summary>
    /// Deterministically waits until all previously written events in the channel have been processed
    /// by the background loop and posted to the UI dispatcher.
    /// </summary>
    /// <param name="ct">Optional cancellation token.</param>
    public async Task FlushAsync(CancellationToken ct = default)
    {
        var loopCts = this._cts;
        if (loopCts?.IsCancellationRequested != false)
        {
            throw new InvalidOperationException("AgentEventBridge is not running.");
        }

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, loopCts.Token);
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await this._channel.Writer.WriteAsync(new FlushSentinelEvent(tcs), linkedCts.Token).ConfigureAwait(false);
        await tcs.Task.WaitAsync(linkedCts.Token).ConfigureAwait(false);
    }

    private sealed class FlushSentinelEvent(TaskCompletionSource tcs) : BaseEvent
    {
        public override string Type => "__a2ui_flush_sentinel__";
        public TaskCompletionSource Tcs => tcs;
    }

    // Events surfaced to the app layer

    /// <summary>Raised when the agent emits a text message content delta.</summary>
    public event EventHandler<string>? AgentTextDelta;

    /// <summary>Raised when the agent run starts.</summary>
    public event EventHandler? RunStarted;

    /// <summary>Raised when the agent run finishes successfully.</summary>
    public event EventHandler? RunFinished;

    /// <summary>Raised when the agent run encounters an error.</summary>
    public event EventHandler<string>? RunError;

    /// <summary>
    /// Fired when the user interacts with a rendered A2UI component (e.g., button click).
    /// The app must subscribe to this and serialize the action as a
    /// <see cref="ClientToServerMessage"/> or <see cref="RendererToAgentMessage"/> to send back to the agent.
    /// </summary>
    public event EventHandler<UserActionEventArgs>? UserActionReceived;

    /// <summary>
    /// Event handler for forwarding a <see cref="UserActionEventArgs"/>
    /// to <see cref="UserActionReceived"/> subscribers.
    /// </summary>
    public void OnUserAction(object? sender, UserActionEventArgs e)
    {
        _ = sender;
        try
        {
            UserActionReceived?.Invoke(this, e);
        }
        catch (Exception ex)
        {
            BridgeLog.UserActionSubscriberThrew(this._logger, ex);
        }
    }

    private async Task ProcessLoopAsync(CancellationToken ct)
    {
        BridgeLog.ProcessLoopStarted(this._logger, this._options.ChannelCapacity);
        var stopwatch = Stopwatch.StartNew();
        int eventCount = 0;

        using var activity = Diagnostics.BridgeSource.StartActivity("EventBridge.ProcessLoop", ActivityKind.Consumer);

        try
        {
            await foreach (var evt in this._channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                if (evt is FlushSentinelEvent flush)
                {
                    flush.Tcs.TrySetResult();
                    continue;
                }

                eventCount++;
                string eventType = evt.GetType().Name;
                BridgeLog.EventDispatched(this._logger, eventType, eventCount);

                using var dispatchActivity = Diagnostics.BridgeSource.StartActivity(
                    "EventBridge.DispatchEvent",
                    ActivityKind.Internal
                );
                dispatchActivity?.SetTag("a2ui.event_type", eventType);
                dispatchActivity?.SetTag("a2ui.event_index", eventCount);

                switch (evt)
                {
                    case RunStartedEvent:
                        this.PostSafe(() => RunStarted?.Invoke(this, EventArgs.Empty));
                        break;

                    case RunFinishedEvent:
                        this.PostSafe(() => RunFinished?.Invoke(this, EventArgs.Empty));
                        break;

                    case RunErrorEvent err:
                        this.PostSafe(() => RunError?.Invoke(this, err.Message ?? string.Empty));
                        break;

                    case TextMessageContentEvent tc:
                        this.PostSafe(() => AgentTextDelta?.Invoke(this, tc.Delta ?? string.Empty));
                        break;

                    case ToolCallStartEvent start:
                        if (string.IsNullOrEmpty(start.ToolCallId))
                        {
                            BridgeLog.MissingToolCallId(this._logger, eventType);
                            break;
                        }

                        this._toolNames[start.ToolCallId] = start.ToolCallName ?? string.Empty;
                        break;

                    case ToolCallArgsEvent args:
                        if (string.IsNullOrEmpty(args.ToolCallId))
                        {
                            BridgeLog.MissingToolCallId(this._logger, eventType);
                            break;
                        }

                        this._accumulator.OnArgs(args);
                        break;

                    case ToolCallEndEvent end:
                        if (string.IsNullOrEmpty(end.ToolCallId))
                        {
                            BridgeLog.MissingToolCallId(this._logger, eventType);
                            break;
                        }

                        string endId = end.ToolCallId;
                        string json = this._accumulator.Complete(endId);
                        bool isA2Ui =
                            this._toolNames.TryGetValue(endId, out var toolName)
                            && this._options.A2UiToolNames.Contains(toolName);
                        this._toolNames.Remove(endId);
                        if (isA2Ui && !string.IsNullOrWhiteSpace(json))
                        {
                            this.ProcessA2UiPayload(json, endId);
                        }

                        break;
                }
            }

            stopwatch.Stop();
            BridgeLog.ProcessLoopCompleted(this._logger, eventCount, stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown via Stop()/Dispose() — log at Information as completed.
            stopwatch.Stop();
            BridgeLog.ProcessLoopCompleted(this._logger, eventCount, stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.AddException(ex);
            BridgeLog.ProcessLoopFailed(this._logger, eventCount, stopwatch.ElapsedMilliseconds, ex);
            throw;
        }
    }

    /// <summary>
    /// Post an action to the UI dispatcher, catching any exceptions to prevent
    /// unhandled exceptions from crashing the dispatcher thread.
    /// </summary>
    private void PostSafe(Action action)
    {
        this._dispatcher.Post(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                BridgeLog.UiThreadActionFailed(this._logger, ex);
            }
        });
    }

    private void ProcessA2UiPayload(string json, string toolCallId)
    {
        // A2UI payload is JSONL — one message per line (supports v0.9, v0.9.1, and v1.0)
        int messageCount = 0;
        foreach (var line in json.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            try
            {
                // Parse and validate on the background worker thread before posting to the UI thread
                A2UiOperation op = SurfaceManager.Parse(trimmed);
                this.PostSafe(() => this._surfaceManager.Process(op));
                messageCount++;
            }
            catch (JsonException ex)
            {
                BridgeLog.MalformedA2UiLine(this._logger, line[..Math.Min(line.Length, 200)], ex);
            }
            catch (A2UiMessageValidationException ex)
            {
                BridgeLog.InvalidA2UiMessage(this._logger, line[..Math.Min(line.Length, 200)], ex);
            }
        }
        BridgeLog.A2UiMessageReceived(this._logger, toolCallId, messageCount);
    }
}

internal static partial class BridgeLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "UserActionReceived subscriber threw")]
    public static partial void UserActionSubscriberThrew(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Skipping malformed A2UI line: {LinePreview}")]
    public static partial void MalformedA2UiLine(ILogger logger, string linePreview, Exception exception);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Skipping invalid A2UI message: {LinePreview}")]
    public static partial void InvalidA2UiMessage(ILogger logger, string linePreview, Exception exception);

    [LoggerMessage(
        EventId = 4,
        Level = LogLevel.Error,
        Message = "Exception in UI thread action dispatched by AgentEventBridge"
    )]
    public static partial void UiThreadActionFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = 5,
        Level = LogLevel.Information,
        Message = "Event processing loop started (channel capacity={ChannelCapacity})"
    )]
    public static partial void ProcessLoopStarted(ILogger logger, int channelCapacity);

    [LoggerMessage(
        EventId = 6,
        Level = LogLevel.Information,
        Message = "Event processing loop completed: eventCount={EventCount}, durationMs={DurationMs}"
    )]
    public static partial void ProcessLoopCompleted(ILogger logger, int eventCount, long durationMs);

    [LoggerMessage(
        EventId = 7,
        Level = LogLevel.Error,
        Message = "Event processing loop failed after {EventCount} events in {DurationMs}ms"
    )]
    public static partial void ProcessLoopFailed(ILogger logger, int eventCount, long durationMs, Exception exception);

    [LoggerMessage(
        EventId = 8,
        Level = LogLevel.Debug,
        Message = "AG-UI event dispatched: eventType={EventType}, eventIndex={EventIndex}"
    )]
    public static partial void EventDispatched(ILogger logger, string eventType, int eventIndex);

    [LoggerMessage(
        EventId = 9,
        Level = LogLevel.Debug,
        Message = "A2UI message received from tool call: toolCallId={ToolCallId}, messageCount={MessageCount}"
    )]
    public static partial void A2UiMessageReceived(ILogger logger, string toolCallId, int messageCount);

    [LoggerMessage(
        EventId = 10,
        Level = LogLevel.Warning,
        Message = "Skipping {EventType} with null or empty ToolCallId"
    )]
    public static partial void MissingToolCallId(ILogger logger, string eventType);
}
