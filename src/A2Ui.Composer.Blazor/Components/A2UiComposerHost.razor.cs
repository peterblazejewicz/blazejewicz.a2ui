using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Blazejewicz.A2Ui.Composer.Blazor;

/// <summary>
/// Blazor host component that binds a <see cref="ComposerBridgeSession"/> to one or more
/// <see cref="A2Ui.Blazor.Components.A2UiSurface"/> instances, handles <see cref="ComposerMessageTypes.HighlightComponent"/>,
/// and reports <see cref="ComposerMessageTypes.SurfaceResize"/> after each committed render pass.
/// </summary>
public sealed partial class A2UiComposerHost : ComponentBase, IAsyncDisposable
{
    private ElementReference _hostElement;
    private IJSObjectReference? _jsModule;
    private bool _pendingLayoutResize;
    private bool _highlightDirty;
    private Surface? _highlightedSurface;
    private string? _highlightSurfaceId;
    private string? _highlightComponentId;
    private string? _highlightLabel;
    private bool _disposed;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        this.Session.AutoReportResizeOnRender = false;
        this.Session.SurfacesChanged += this.OnSurfacesChanged;
        this.Session.RenderCompleted += this.OnRenderCompleted;
        this.Session.ThemeChanged += this.OnThemeChanged;
        this.Session.HighlightRequested += this.OnHighlightRequested;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (this._disposed)
        {
            return;
        }

        if (firstRender)
        {
            await this.Session.StartAsync();
        }

        if (this._highlightDirty)
        {
            this._highlightDirty = false;
            await this.ApplyHighlightAsync();
        }

        if (this._pendingLayoutResize)
        {
            this._pendingLayoutResize = false;
            await this.Session.ReportLayoutReadyAsync();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return;
        }

        this._disposed = true;
        this.Session.SurfacesChanged -= this.OnSurfacesChanged;
        this.Session.RenderCompleted -= this.OnRenderCompleted;
        this.Session.ThemeChanged -= this.OnThemeChanged;
        this.Session.HighlightRequested -= this.OnHighlightRequested;
        this.ClearHighlightState();

        if (this._jsModule is { } module)
        {
            this._jsModule = null;
            try
            {
                await module.DisposeAsync();
            }
            catch (Exception ex) when (BlazorComposerBridgeTransport.IsDisconnectedOrCanceled(ex))
            {
                // Ignore JS disconnects during teardown.
            }
        }
    }

    private void OnSurfacesChanged(object? sender, EventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        if (this._highlightedSurface is { } trackedSurface)
        {
            IReadOnlyList<Surface> active = this.Session.GetActiveSurfaces();
            bool stillSameInstance = false;
            foreach (Surface candidate in active)
            {
                if (ReferenceEquals(candidate, trackedSurface))
                {
                    stillSameInstance = true;
                    break;
                }
            }

            if (!stillSameInstance)
            {
                this.ClearHighlightState();
                this._highlightDirty = true;
            }
        }

        _ = this.InvokeAsync(this.StateHasChanged);
    }

    private void OnRenderCompleted(object? sender, ComposerRenderCompletedEventArgs e)
    {
        if (this._disposed || !e.Succeeded)
        {
            return;
        }

        this._pendingLayoutResize = true;
        _ = this.InvokeAsync(this.StateHasChanged);
    }

    private void OnThemeChanged(object? sender, ComposerThemeChangedEventArgs e)
    {
        if (!this._disposed)
        {
            _ = this.InvokeAsync(this.StateHasChanged);
        }
    }

    private void OnHighlightRequested(object? sender, ComposerHighlightEventArgs e)
    {
        if (this._disposed)
        {
            return;
        }

        bool wasActive = this._highlightedSurface is not null;
        if (string.IsNullOrEmpty(e.SurfaceId) || string.IsNullOrEmpty(e.ComponentId))
        {
            this.ClearHighlightState();
        }
        else
        {
            Surface? matchedSurface = this.FindMatchingSurface(e.SurfaceId, e.ComponentId);
            if (matchedSurface is null)
            {
                this.ClearHighlightState();
            }
            else
            {
                this._highlightedSurface = matchedSurface;
                this._highlightSurfaceId = e.SurfaceId;
                this._highlightComponentId = e.ComponentId;
                this._highlightLabel = string.IsNullOrEmpty(e.Label) ? null : e.Label;
            }
        }

        bool isActive = this._highlightedSurface is not null;
        if (!wasActive && !isActive)
        {
            return;
        }

        this._highlightDirty = true;
        _ = this.InvokeAsync(this.StateHasChanged);
    }

    private Surface? FindMatchingSurface(string surfaceId, string componentId)
    {
        foreach (Surface surface in this.Session.GetActiveSurfaces())
        {
            if (
                string.Equals(surface.SurfaceId, surfaceId, StringComparison.Ordinal)
                && surface.Components.ContainsKey(componentId)
            )
            {
                return surface;
            }
        }

        return null;
    }

    private void ClearHighlightState()
    {
        this._highlightedSurface = null;
        this._highlightSurfaceId = null;
        this._highlightComponentId = null;
        this._highlightLabel = null;
    }

    private async Task ApplyHighlightAsync()
    {
        try
        {
            if (this._jsModule is null)
            {
                IJSObjectReference imported = await this.JsRuntime.InvokeAsync<IJSObjectReference>(
                    "import",
                    BlazorComposerBridgeTransport.ModulePath
                );
                if (this._disposed)
                {
                    await imported.DisposeAsync();
                    return;
                }

                this._jsModule = imported;
            }

            if (this._disposed)
            {
                return;
            }

            await this._jsModule.InvokeVoidAsync(
                "setHighlight",
                this._hostElement,
                this._highlightSurfaceId,
                this._highlightComponentId,
                this._highlightLabel
            );
        }
        catch (Exception ex) when (BlazorComposerBridgeTransport.IsDisconnectedOrCanceled(ex))
        {
            // Ignore JS interop failures during prerender, navigation, or teardown.
        }
    }

    private Task HandleUserActionAsync(UserActionEventArgs args) =>
        this.Session.NotifyUserActionAsync(args).AsTask();

    private Task HandleDataModelChangedAsync(DataModelChangedEventArgs args) =>
        this.Session.NotifyDataModelChangedAsync(args).AsTask();
}
