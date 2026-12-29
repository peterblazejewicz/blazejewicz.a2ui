using System.Diagnostics;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.TestHelpers;

namespace Blazejewicz.A2Ui.Renderer.ContractTests.Contracts;

/// <summary>
/// Optional host configuration passed to <see cref="IA2UiRendererTestDriver.MountAsync"/>.
/// </summary>
public sealed class RendererDriverOptions
{
    /// <summary>Gets or sets optional <see cref="SurfaceManagerOptions"/> overrides.</summary>
    public SurfaceManagerOptions? SurfaceManagerOptions { get; init; }

    /// <summary>Gets or sets an optional <see cref="IFunctionRegistry"/> override.</summary>
    public IFunctionRegistry? FunctionRegistry { get; init; }

    /// <summary>Gets or sets an optional <see cref="RpcHandler"/> override.</summary>
    public RpcHandler? RpcHandler { get; init; }

    /// <summary>Gets or sets an optional <see cref="MediaUrlPolicy"/> override.</summary>
    public MediaUrlPolicy? MediaUrlPolicy { get; init; }

    /// <summary>Gets or sets an optional <see cref="IUrlLauncher"/> override.</summary>
    public IUrlLauncher? UrlLauncher { get; init; }

    /// <summary>Gets or sets whether structured logs should be captured via <see cref="TestLoggerProvider"/>.</summary>
    public bool CaptureLogs { get; init; } = true;

    /// <summary>Gets or sets whether OpenTelemetry spans should be captured via <see cref="TestActivityListener"/>.</summary>
    public bool CaptureActivities { get; init; } = true;

    /// <summary>Gets or sets the target surface ID to bind when multiple surfaces or deferred creation are exercised.</summary>
    public string? SurfaceId { get; init; }
}

/// <summary>
/// Shared contract abstraction implemented by Avalonia headless, Blazor <c>bUnit</c> v2,
/// and Blazor Playwright test drivers.
/// </summary>
public interface IA2UiRendererTestDriver
{
    /// <summary>Gets a human-readable identifier for the renderer under test.</summary>
    string RendererName { get; }

    /// <summary>Gets the OpenTelemetry <c>ActivitySource</c> name emitted by this renderer.</summary>
    string RendererActivitySourceName { get; }

    /// <summary>Gets whether the renderer emits native media elements (<c>&lt;video&gt;</c>/<c>&lt;audio&gt;</c>).</summary>
    bool SupportsNativeMediaElements { get; }

    /// <summary>Mounts a fresh surface host, processes initial JSON payloads, and returns a handle.</summary>
    /// <param name="messageJsonPayloads">Initial A2UI wire JSON envelopes to process in order.</param>
    /// <param name="options">Optional driver configuration overrides.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An <see cref="IRenderedSurfaceHandle"/> disposed at the end of the scenario.</returns>
    Task<IRenderedSurfaceHandle> MountAsync(
        IReadOnlyList<string> messageJsonPayloads,
        RendererDriverOptions? options = null,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// Handle to a mounted A2UI surface allowing renderer-agnostic inspection and user interaction.
/// </summary>
public interface IRenderedSurfaceHandle : IAsyncDisposable
{
    /// <summary>Gets the currently mounted <see cref="Core.Surfaces.Surface"/>, or <see langword="null"/> if none exists.</summary>
    Surface? Surface { get; }

    /// <summary>Gets the scoped <see cref="Core.Surfaces.SurfaceManager"/> backing this mounted surface.</summary>
    SurfaceManager SurfaceManager { get; }

    /// <summary>Gets all user actions emitted during the scenario.</summary>
    IReadOnlyList<UserActionEventArgs> Actions { get; }

    /// <summary>Gets all renderer-to-agent error envelopes emitted during the scenario.</summary>
    IReadOnlyList<RendererToAgentMessage> Errors { get; }

    /// <summary>Gets all structured log entries captured during the scenario.</summary>
    IReadOnlyList<TestLogEntry> Logs { get; }

    /// <summary>Gets all stopped OpenTelemetry activities captured during the scenario.</summary>
    IReadOnlyList<Activity> Activities { get; }

    /// <summary>Processes additional A2UI wire JSON envelopes on the mounted host and waits for UI settle.</summary>
    Task ProcessMessagesAsync(IReadOnlyList<string> messageJsonPayloads, CancellationToken cancellationToken = default);

    /// <summary>Flushes pending dispatcher/render jobs so snapshots reflect the latest surface state.</summary>
    Task RefreshAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns snapshots of all rendered nodes currently present on the surface.</summary>
    Task<IReadOnlyList<RenderedNodeSnapshot>> InspectTreeAsync(CancellationToken cancellationToken = default);

    /// <summary>Locates a rendered node by A2UI component ID and optional template index.</summary>
    Task<RenderedNodeSnapshot?> FindNodeAsync(
        string componentId,
        int? templateIndex = 0,
        CancellationToken cancellationToken = default
    );

    /// <summary>Returns visible text strings extracted from the rendered surface tree.</summary>
    Task<IReadOnlyList<string>> GetVisibleTextsAsync(CancellationToken cancellationToken = default);

    /// <summary>Enters text into a <c>TextField</c> component.</summary>
    Task SetTextAsync(string componentId, string text, int? templateIndex = 0, CancellationToken cancellationToken = default);

    /// <summary>Clicks a <c>Button</c> (or modal trigger) component.</summary>
    Task ClickAsync(string componentId, int? templateIndex = 0, CancellationToken cancellationToken = default);

    /// <summary>Sets the checked state of a <c>CheckBox</c> component.</summary>
    Task SetCheckedAsync(string componentId, bool isChecked, int? templateIndex = 0, CancellationToken cancellationToken = default);

    /// <summary>Enters filter text into a filterable <c>ChoicePicker</c> search input.</summary>
    Task FilterChoicesAsync(
        string componentId,
        string query,
        int? templateIndex = 0,
        CancellationToken cancellationToken = default
    );

    /// <summary>Selects the specified option values in a <c>ChoicePicker</c> component.</summary>
    Task SelectChoicesAsync(string componentId, IReadOnlyList<string> values, int? templateIndex = 0, CancellationToken cancellationToken = default);

    /// <summary>Updates the value of a <c>Slider</c> component.</summary>
    Task SetSliderAsync(string componentId, double value, int? templateIndex = 0, CancellationToken cancellationToken = default);

    /// <summary>Updates the ISO-8601 value of a <c>DateTimeInput</c> component.</summary>
    Task SetDateTimeAsync(string componentId, string isoValue, int? templateIndex = 0, CancellationToken cancellationToken = default);

    /// <summary>Selects the specified zero-based tab index on a <c>Tabs</c> component.</summary>
    Task SelectTabAsync(string componentId, int tabIndex, int? templateIndex = 0, CancellationToken cancellationToken = default);

    /// <summary>Returns whether the specified <c>Modal</c> dialog is currently open.</summary>
    Task<bool> IsModalOpenAsync(string componentId, CancellationToken cancellationToken = default);

    /// <summary>Closes the specified <c>Modal</c> dialog.</summary>
    Task CloseModalAsync(string componentId, CancellationToken cancellationToken = default);
}
