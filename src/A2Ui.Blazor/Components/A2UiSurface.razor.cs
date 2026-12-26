using System.Diagnostics;
using Blazejewicz.A2Ui.Blazor.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace Blazejewicz.A2Ui.Blazor.Components;

/// <summary>
/// Top-level Blazor host component rendering an A2UI <see cref="Core.Surfaces.Surface"/>
/// with Static SSR safety, interactive path-tracked reactivity, and OpenTelemetry tracing.
/// </summary>
public sealed partial class A2UiSurface : ComponentBase, IAsyncDisposable
{
    private Surface? _activeSurface;
    private SurfaceEvaluationSession? _evaluationSession;
    private SurfaceRpcCache? _rpcCache;
    private SurfaceStateTracker? _stateTracker;
    private BlazorUiDispatcher? _dispatcher;
    private CancellationTokenSource? _surfaceCts;
    private ILogger? _logger;
    private ElementReference _surfaceElement;
    private IJSObjectReference? _interopModule;
    private bool _weightObserverAttached;
    private bool _disposed;

    /// <summary>Gets or sets the identifier of a surface managed by the scoped <see cref="SurfaceManager"/>.</summary>
    [Parameter]
    public string? SurfaceId { get; set; }

    /// <summary>Gets or sets a direct <see cref="Core.Surfaces.Surface"/> instance to render.</summary>
    [Parameter]
    public Surface? Surface { get; set; }

    /// <summary>Gets or sets the callback raised when a rendered component emits a user action.</summary>
    [Parameter]
    public EventCallback<UserActionEventArgs> OnUserAction { get; set; }

    /// <summary>Gets or sets the callback raised when a renderer error occurs.</summary>
    [Parameter]
    public EventCallback<RendererToAgentMessage> OnErrorReported { get; set; }

    /// <summary>Gets or sets the callback raised when a two-way bound control updates the surface data model.</summary>
    [Parameter]
    public EventCallback<string> OnDataModelChanged { get; set; }

    private string? EffectiveSurfaceId => this._activeSurface?.SurfaceId ?? this.SurfaceId;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this._disposed)
        {
            return;
        }

        this._logger ??= (this.LoggerFactory ?? NullLoggerFactory.Instance).CreateLogger<A2UiSurface>();
        Surface? resolved = this.Surface
            ?? (this.SurfaceId is not null ? this.SurfaceManager?.GetSurface(this.SurfaceId) : null);

        if (!ReferenceEquals(resolved, this._activeSurface))
        {
            this.ResetSurfaceState(resolved);
        }

        if (this._activeSurface is not null && this._evaluationSession is not null)
        {
            using Activity? activity = Diagnostics.RendererSource.StartActivity("Renderer.Render", ActivityKind.Internal);
            activity?.SetTag("a2ui.surface_id", this._activeSurface.SurfaceId);
            activity?.SetTag("a2ui.catalog_id", this._activeSurface.CatalogId);

            if (
                this._activeSurface.Version == A2UiProtocolVersion.V10
                && !string.IsNullOrEmpty(this._activeSurface.CatalogId)
                && !this.Catalog.IsKnownCatalog(this._activeSurface.CatalogId)
            )
            {
                A2UiCatalogException ex = new(
                    $"Surface '{this._activeSurface.SurfaceId}' specifies unregistered catalog '{this._activeSurface.CatalogId}'."
                );
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                activity?.AddException(ex);
                throw ex;
            }
        }

        this._stateTracker?.BeginRenderPass();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (this._disposed || !this.RendererInfo.IsInteractive || this._weightObserverAttached || !this.HasWeightedComponents())
        {
            return;
        }

        try
        {
            IJSObjectReference module = await this.JS
                .InvokeAsync<IJSObjectReference>("import", BlazorUrlLauncher.ModulePath)
                .ConfigureAwait(false);

            if (this._disposed)
            {
                await module.DisposeAsync().ConfigureAwait(false);
                return;
            }

            this._interopModule = module;
            await module.InvokeVoidAsync("observeWeights", this._surfaceElement).ConfigureAwait(false);
            this._weightObserverAttached = true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException or TaskCanceledException)
        {
            // Safe no-op during Static SSR prerendering or Blazor Server circuit disconnect.
        }
    }

    private bool HasWeightedComponents() =>
        this._activeSurface?.Components.Values.Any(c => c.Weight is > 0) == true;

    private void ResetSurfaceState(Surface? nextSurface)
    {
        this.CleanupSurfaceResources();
        this._activeSurface = nextSurface;

        if (nextSurface is null)
        {
            return;
        }

        this._surfaceCts = new CancellationTokenSource();
        this._rpcCache = new SurfaceRpcCache();
        this._dispatcher = new BlazorUiDispatcher(this.InvokeAsync, this.InvokeAsync, this._logger);

        if (this.RendererInfo.IsInteractive)
        {
            this._stateTracker = new SurfaceStateTracker(
                nextSurface,
                this.ScheduleRenderAsync,
                this.Surface is null ? this.SurfaceManager : null
            );
        }

        this._evaluationSession = new SurfaceEvaluationSession(
            nextSurface,
            this.FunctionRegistry,
            rpcHandler: this.RpcHandler,
            rpcCache: this._rpcCache,
            urlLauncher: this.UrlLauncher,
            logger: this._logger,
            onUserAction: this.HandleUserActionAsync,
            onDataModelChanged: this.HandleDataModelChangedAsync,
            onRendererError: error => this.HandleRendererErrorAsync(nextSurface, error),
            onRpcSettled: settled =>
            {
                if (!this._disposed && ReferenceEquals(settled, this._activeSurface))
                {
                    this._stateTracker?.NotifyChanged(changedPath: null);
                }
            },
            surfaceCancellation: this._surfaceCts.Token
        )
        {
            IsKnownCatalog = this.Catalog.IsKnownCatalog,
            UiDispatcher = this._dispatcher,
        };
    }

    private A2UiComponentContext CreateRootContext(A2UiComponent root) =>
        new()
        {
            Surface = this._activeSurface!,
            Component = root,
            ScopedComponentId = root.Id,
            EvaluationSession = this._evaluationSession!,
            Catalog = this.Catalog,
            StateTracker = this._stateTracker,
            MediaUrlPolicy = this.Options?.MediaUrlPolicy ?? MediaUrlPolicy.Default,
            IsInteractive = this.RendererInfo.IsInteractive,
        };

    private async void ScheduleRenderAsync()
    {
        if (this._disposed)
        {
            return;
        }

        try
        {
            await this.InvokeAsync(() =>
            {
                if (this._disposed)
                {
                    return;
                }

                this._stateTracker?.BeginRenderPass();
                this.StateHasChanged();
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Component torn down during render scheduling.
        }
        catch (ObjectDisposedException)
        {
            // Circuit or renderer already disposed.
        }
        catch (Exception ex)
        {
            await this.DispatchExceptionAsync(ex).ConfigureAwait(false);
        }
    }

    private async void HandleUserActionAsync(UserActionEventArgs args)
    {
        if (this._disposed || !this.OnUserAction.HasDelegate)
        {
            return;
        }

        try
        {
            await this.InvokeAsync(() => this.OnUserAction.InvokeAsync(args)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await this.DispatchExceptionAsync(ex).ConfigureAwait(false);
        }
    }

    private async void HandleDataModelChangedAsync(string path, System.Text.Json.JsonElement? _)
    {
        if (this._disposed || !this.OnDataModelChanged.HasDelegate)
        {
            return;
        }

        try
        {
            await this.InvokeAsync(() => this.OnDataModelChanged.InvokeAsync(path)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await this.DispatchExceptionAsync(ex).ConfigureAwait(false);
        }
    }

    private async void HandleRendererErrorAsync(Surface surface, RendererError error)
    {
        if (this._disposed || !this.OnErrorReported.HasDelegate)
        {
            return;
        }

        try
        {
            RendererToAgentMessage message = new()
            {
                Version = surface.Version.ToWireString(),
                Error = error,
            };
            await this.InvokeAsync(() => this.OnErrorReported.InvokeAsync(message)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await this.DispatchExceptionAsync(ex).ConfigureAwait(false);
        }
    }

    private void CleanupSurfaceResources()
    {
        this._stateTracker?.Dispose();
        this._stateTracker = null;

        if (this._surfaceCts is not null)
        {
            this._surfaceCts.Cancel();
            this._surfaceCts.Dispose();
            this._surfaceCts = null;
        }

        this._rpcCache = null;
        this._evaluationSession = null;
        this._dispatcher = null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        this.CleanupSurfaceResources();

        IJSObjectReference? module = this._interopModule;
        this._interopModule = null;
        bool wasAttached = this._weightObserverAttached;
        this._weightObserverAttached = false;

        if (module is null)
        {
            return;
        }

        try
        {
            if (wasAttached)
            {
                await module.InvokeVoidAsync("unobserveWeights", this._surfaceElement).ConfigureAwait(false);
            }

            await module.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSDisconnectedException or TaskCanceledException)
        {
            // Safe no-op when the circuit disconnected or runtime is already torn down.
        }
    }
}
