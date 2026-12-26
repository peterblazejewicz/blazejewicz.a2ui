using System.Collections.Concurrent;
using System.Text.Json;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Blazor.Gallery.Services;

/// <summary>
/// Optional in-process store allowing Playwright E2E tests to mount arbitrary A2UI payloads
/// inside the real InteractiveServer circuit without affecting standalone gallery behavior.
/// </summary>
public interface IE2eHarnessStore
{
    /// <summary>Looks up a harness session by identifier.</summary>
    E2eHarnessSession? GetSession(string sessionId);
}

/// <summary>
/// Optional hook registered by Playwright E2E tests to gate chunked <c>/agui/sse</c>
/// responses and capture outbound <c>/a2a</c> POST payloads.
/// </summary>
public interface IE2eStreamHook
{
    /// <summary>Awaited between SSE chunk 1 flush and SSE chunk 2 emission.</summary>
    Task WaitBeforeSecondChunkAsync(CancellationToken cancellationToken);

    /// <summary>Called when a client POSTs a request body to <c>/a2a</c>.</summary>
    Task RecordA2aPostAsync(string body, CancellationToken cancellationToken);
}

/// <summary>
/// Per-test state shared between <c>PlaywrightRendererTestDriver</c> and <c>TestHarness.razor</c>.
/// </summary>
public sealed class E2eHarnessSession
{
    private static readonly string[] s_surfaceOperationKeys =
    [
        "createSurface",
        "updateComponents",
        "updateDataModel",
        "deleteSurface",
    ];

    private readonly object _sync = new();
    private readonly List<UserActionEventArgs> _actions = [];
    private readonly List<RendererToAgentMessage> _errors = [];
    private Func<IReadOnlyList<string>, Task>? _processInvoker;
    private Func<Task>? _refreshInvoker;

    /// <summary>Initializes a new harness session bound to a dedicated <see cref="Core.Surfaces.SurfaceManager"/>.</summary>
    public E2eHarnessSession(
        string sessionId,
        SurfaceManager surfaceManager,
        string? targetSurfaceId
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(surfaceManager);

        this.SessionId = sessionId;
        this.SurfaceManager = surfaceManager;
        this.TargetSurfaceId = targetSurfaceId;
        this.SurfaceManager.ErrorReported += (_, message) => this.RecordError(message);
    }

    /// <summary>Gets the unique session identifier.</summary>
    public string SessionId { get; }

    /// <summary>Gets the dedicated <see cref="Core.Surfaces.SurfaceManager"/> for this session.</summary>
    public SurfaceManager SurfaceManager { get; }

    /// <summary>Gets or sets the target surface ID bound by the harness page.</summary>
    public string? TargetSurfaceId { get; set; }

    /// <summary>Gets the currently mounted <see cref="Surface"/>, if present.</summary>
    public Surface? CurrentSurface =>
        this.TargetSurfaceId is not null
            ? this.SurfaceManager.GetSurface(this.TargetSurfaceId)
            : this.SurfaceManager.GetSurfaces().FirstOrDefault();

    /// <summary>Gets a snapshot of all user actions emitted during this session.</summary>
    public IReadOnlyList<UserActionEventArgs> Actions
    {
        get
        {
            lock (this._sync)
            {
                return [.. this._actions];
            }
        }
    }

    /// <summary>Gets a snapshot of all renderer-to-agent error envelopes emitted during this session.</summary>
    public IReadOnlyList<RendererToAgentMessage> Errors
    {
        get
        {
            lock (this._sync)
            {
                return [.. this._errors];
            }
        }
    }

    /// <summary>Attaches component-thread invokers once the Blazor circuit initializes.</summary>
    public void AttachInvokers(Func<IReadOnlyList<string>, Task> processInvoker, Func<Task> refreshInvoker)
    {
        this._processInvoker = processInvoker;
        this._refreshInvoker = refreshInvoker;
    }

    /// <summary>Detaches component-thread invokers when the Blazor circuit disposes.</summary>
    public void DetachInvokers()
    {
        this._processInvoker = null;
        this._refreshInvoker = null;
    }

    /// <summary>Processes wire JSON envelopes synchronously on the current thread and updates <see cref="TargetSurfaceId"/>.</summary>
    public void ProcessPayloads(IReadOnlyList<string> payloads)
    {
        ArgumentNullException.ThrowIfNull(payloads);

        foreach (string json in payloads)
        {
            this.SurfaceManager.Process(json);
        }

        this.TargetSurfaceId ??= ExtractFirstSurfaceId(payloads)
            ?? this.SurfaceManager.GetSurfaces().FirstOrDefault()?.SurfaceId;
    }

    /// <summary>Processes additional envelopes inside the active Blazor circuit dispatcher.</summary>
    public Task ProcessPayloadsOnCircuitAsync(IReadOnlyList<string> payloads)
    {
        Func<IReadOnlyList<string>, Task>? invoker = this._processInvoker;
        if (invoker is not null)
        {
            return invoker(payloads);
        }

        this.ProcessPayloads(payloads);
        return Task.CompletedTask;
    }

    /// <summary>Triggers a component re-render on the active Blazor circuit dispatcher.</summary>
    public Task RefreshOnCircuitAsync()
    {
        Func<Task>? invoker = this._refreshInvoker;
        return invoker is not null ? invoker() : Task.CompletedTask;
    }

    /// <summary>Records an emitted user action.</summary>
    public void RecordAction(UserActionEventArgs args)
    {
        lock (this._sync)
        {
            this._actions.Add(args);
        }
    }

    /// <summary>Records an emitted renderer-to-agent error message.</summary>
    public void RecordError(RendererToAgentMessage message)
    {
        lock (this._sync)
        {
            this._errors.Add(message);
        }
    }

    /// <summary>Extracts the first <c>surfaceId</c> found across a sequence of A2UI wire JSON payloads.</summary>
    public static string? ExtractFirstSurfaceId(IReadOnlyList<string> payloads)
    {
        foreach (string rawJson in payloads)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(rawJson);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                foreach (string opKey in s_surfaceOperationKeys)
                {
                    if (
                        doc.RootElement.TryGetProperty(opKey, out JsonElement opEl)
                        && opEl.ValueKind == JsonValueKind.Object
                        && opEl.TryGetProperty("surfaceId", out JsonElement idEl)
                        && idEl.ValueKind == JsonValueKind.String
                    )
                    {
                        return idEl.GetString();
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed payloads; SurfaceManager reports structured errors.
            }
        }

        return null;
    }
}

/// <summary>
/// Thread-safe in-memory <see cref="IE2eHarnessStore"/> implementation registered by E2E test hosts.
/// </summary>
public sealed class InMemoryE2eHarnessStore : IE2eHarnessStore
{
    private readonly ConcurrentDictionary<string, E2eHarnessSession> _sessions = new(StringComparer.Ordinal);

    /// <summary>Adds or replaces a harness session.</summary>
    public void Register(E2eHarnessSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this._sessions[session.SessionId] = session;
    }

    /// <summary>Removes a harness session when disposed.</summary>
    public void Remove(string sessionId) => this._sessions.TryRemove(sessionId, out _);

    /// <inheritdoc />
    public E2eHarnessSession? GetSession(string sessionId) =>
        this._sessions.TryGetValue(sessionId, out E2eHarnessSession? session) ? session : null;
}
