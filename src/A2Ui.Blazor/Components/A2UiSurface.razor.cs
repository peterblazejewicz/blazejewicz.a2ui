using System.Diagnostics;
using Blazejewicz.A2Ui.Blazor.Services;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Messages;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Blazejewicz.A2Ui.Blazor.Components;

/// <summary>
/// Top-level Blazor host component rendering an A2UI <see cref="Core.Surfaces.Surface"/>
/// with Static SSR safety, interactive surface lifecycle tracking, and OpenTelemetry tracing.
/// </summary>
public sealed partial class A2UiSurface : ComponentBase, IAsyncDisposable
{
    private SurfaceManager? _surfaceManager;
    private SurfaceManager? _subscribedManager;
    private IFunctionRegistry? _functionRegistry;
    private RpcHandler? _rpcHandler;
    private IUrlLauncher? _urlLauncher;
    private ILoggerFactory? _loggerFactory;
    private A2UiBlazorOptions? _options;
    private A2UiJsInterop? _jsInterop;
    private BlazorUiDispatcher? _boundScopedDispatcher;
    private bool _servicesResolved;

    private Surface? _activeSurface;
    private SurfaceEvaluationSession? _evaluationSession;
    private SurfaceRpcCache? _rpcCache;
    private SurfaceStateTracker? _stateTracker;
    private BlazorUiDispatcher? _dispatcher;
    private CancellationTokenSource? _surfaceCts;
    private ILogger? _logger;
    private ElementReference _surfaceElement;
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
    public EventCallback<DataModelChangedEventArgs> OnDataModelChanged { get; set; }

    private string? EffectiveSurfaceId => this._activeSurface?.SurfaceId ?? this.SurfaceId;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (this._disposed)
        {
            return;
        }

        this.EnsureOptionalServices();
        this._logger ??= (this._loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<A2UiSurface>();
        this.UpdateSurfaceCreatedSubscription();

        Surface? resolved = this.Surface
            ?? (this.SurfaceId is not null ? this._surfaceManager?.GetSurface(this.SurfaceId) : null);

        if (!ReferenceEquals(resolved, this._activeSurface))
        {
            this.ResetSurfaceState(resolved);
        }

        this._stateTracker?.BeginRenderPass();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (this._disposed || !this.RendererInfo.IsInteractive || this._jsInterop is null)
        {
            return;
        }

        // Preload interop module once on first interactive render so openUrl preserves transient user activation.
        if (firstRender)
        {
            await this._jsInterop.EnsureLoadedAsync();
        }

        if (this._disposed || this._weightObserverAttached || !this.HasWeightedComponents())
        {
            return;
        }

        bool attached = await this._jsInterop.ObserveWeightsAsync(this._surfaceElement);
        if (attached && this._disposed)
        {
            await this._jsInterop.UnobserveWeightsAsync(this._surfaceElement);
            return;
        }

        this._weightObserverAttached = attached;
    }

    private Activity? BeginRenderActivity()
    {
        if (this._activeSurface is null || this._evaluationSession is null || this._stateTracker?.IsDeleted == true)
        {
            return null;
        }

        Activity? activity = Diagnostics.RendererSource.StartActivity("Renderer.Render", ActivityKind.Internal);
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
            activity?.Dispose();
            throw ex;
        }

        return activity;
    }

    private void EnsureOptionalServices()
    {
        if (this._servicesResolved)
        {
            return;
        }

        this._servicesResolved = true;
        this._surfaceManager = this.Services.GetService<SurfaceManager>();
        this._functionRegistry = this.Services.GetService<IFunctionRegistry>();
        this._rpcHandler = this.Services.GetService<RpcHandler>();
        this._urlLauncher = this.Services.GetService<IUrlLauncher>();
        this._loggerFactory = this.Services.GetService<ILoggerFactory>();
        this._options = this.Services.GetService<IOptions<A2UiBlazorOptions>>()?.Value
            ?? this.Services.GetService<A2UiBlazorOptions>();
        this._jsInterop = this.Services.GetService<A2UiJsInterop>();

        if (this.RendererInfo.IsInteractive && this.Services.GetService<IUiDispatcher>() is BlazorUiDispatcher scopedDispatcher)
        {
            this._boundScopedDispatcher = scopedDispatcher;
            scopedDispatcher.Bind(this, this.InvokeAsync, this.InvokeAsync);
        }
    }

    private void UpdateSurfaceCreatedSubscription()
    {
        SurfaceManager? target = this.Surface is null && !string.IsNullOrEmpty(this.SurfaceId) && this.RendererInfo.IsInteractive
            ? this._surfaceManager
            : null;

        if (ReferenceEquals(this._subscribedManager, target))
        {
            return;
        }

        if (this._subscribedManager is not null)
        {
            this._subscribedManager.SurfaceCreated -= this.OnSurfaceCreated;
        }

        this._subscribedManager = target;
        if (this._subscribedManager is not null)
        {
            this._subscribedManager.SurfaceCreated += this.OnSurfaceCreated;
        }
    }

    private void OnSurfaceCreated(object? sender, SurfaceCreatedEventArgs e)
    {
        if (this._disposed || this.Surface is not null || !string.Equals(e.Surface.SurfaceId, this.SurfaceId, StringComparison.Ordinal))
        {
            return;
        }

        _ = this.InvokeSafeAsync(() => this.InvokeAsync(() =>
        {
            if (this._disposed || this.Surface is not null || string.IsNullOrEmpty(this.SurfaceId))
            {
                return;
            }

            Surface? current = this._surfaceManager?.GetSurface(this.SurfaceId);
            if (!ReferenceEquals(current, this._activeSurface))
            {
                this.ResetSurfaceState(current);
                this.StateHasChanged();
            }
        }));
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
                this.ScheduleRender,
                this.Surface is null ? this._surfaceManager : null
            );
        }

        this._evaluationSession = new SurfaceEvaluationSession(
            nextSurface,
            this._functionRegistry,
            rpcHandler: this._rpcHandler,
            rpcCache: this._rpcCache,
            urlLauncher: this._urlLauncher,
            logger: this._logger,
            onUserAction: this.HandleUserAction,
            onDataModelChanged: this.HandleDataModelChanged,
            onRendererError: error => this.HandleRendererError(nextSurface, error),
            onRpcSettled: settled =>
            {
                if (!this._disposed && ReferenceEquals(settled, this._activeSurface))
                {
                    this._stateTracker?.NotifyChanged();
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
            MediaUrlPolicy = this._options?.MediaUrlPolicy ?? MediaUrlPolicy.Default,
            IconPathProvider = this._options?.IconPathProvider,
            IsInteractive = this.RendererInfo.IsInteractive,
        };

    private void ScheduleRender() =>
        _ = this.InvokeSafeAsync(() => this.InvokeAsync(() =>
        {
            if (this._disposed)
            {
                return;
            }

            if (this._stateTracker?.IsDeleted == true)
            {
                this.ResetSurfaceState(null);
                this.StateHasChanged();
                return;
            }

            this._stateTracker?.BeginRenderPass();
            this.StateHasChanged();
        }));

    private void HandleUserAction(UserActionEventArgs args)
    {
        if (this._disposed || !this.OnUserAction.HasDelegate)
        {
            return;
        }

        _ = this.InvokeSafeAsync(() => this.InvokeAsync(() => this.OnUserAction.InvokeAsync(args)));
    }

    private void HandleDataModelChanged(DataModelChangedEventArgs args)
    {
        if (this._disposed || !this.OnDataModelChanged.HasDelegate)
        {
            return;
        }

        _ = this.InvokeSafeAsync(() => this.InvokeAsync(() => this.OnDataModelChanged.InvokeAsync(args)));
    }

    private void HandleRendererError(Surface surface, RendererError error)
    {
        if (this._disposed || !this.OnErrorReported.HasDelegate)
        {
            return;
        }

        RendererToAgentMessage message = new()
        {
            Version = surface.Version.ToWireString(),
            Error = error,
        };
        _ = this.InvokeSafeAsync(() => this.InvokeAsync(() => this.OnErrorReported.InvokeAsync(message)));
    }

    private async Task InvokeSafeAsync(Func<Task> action)
    {
        if (this._disposed)
        {
            return;
        }

        try
        {
            await action();
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            // Normal teardown or circuit disconnect.
        }
        catch (Exception ex)
        {
            if (this._disposed)
            {
                return;
            }

            try
            {
                await this.DispatchExceptionAsync(ex);
            }
            catch (Exception dispatchEx) when (dispatchEx is InvalidOperationException or ObjectDisposedException or OperationCanceledException)
            {
                if (this._logger is not null)
                {
                    BlazorRendererLog.DispatcherActionFailed(this._logger, ex);
                }
            }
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
        this._boundScopedDispatcher?.Unbind(this);
        this._boundScopedDispatcher = null;
        if (this._subscribedManager is not null)
        {
            this._subscribedManager.SurfaceCreated -= this.OnSurfaceCreated;
            this._subscribedManager = null;
        }

        this.CleanupSurfaceResources();

        bool wasAttached = this._weightObserverAttached;
        this._weightObserverAttached = false;
        if (wasAttached && this._jsInterop is not null)
        {
            await this._jsInterop.UnobserveWeightsAsync(this._surfaceElement);
        }
    }
}
