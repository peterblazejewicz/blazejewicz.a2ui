using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.AspNetCore.Components;

namespace Blazejewicz.A2Ui.Composer.Blazor;

/// <summary>
/// Blazor host component that binds a <see cref="ComposerBridgeSession"/> to one or more
/// <see cref="A2Ui.Blazor.Components.A2UiSurface"/> instances and reports
/// <see cref="ComposerMessageTypes.SurfaceResize"/> after each committed render pass.
/// </summary>
public sealed partial class A2UiComposerHost : ComponentBase, IAsyncDisposable
{
    private bool _pendingLayoutResize;
    private bool _disposed;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        this.Session.AutoReportResizeOnRender = false;
        this.Session.SurfacesChanged += this.OnSurfacesChanged;
        this.Session.RenderCompleted += this.OnRenderCompleted;
        this.Session.ThemeChanged += this.OnThemeChanged;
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

        if (this._pendingLayoutResize)
        {
            this._pendingLayoutResize = false;
            await this.Session.ReportLayoutReadyAsync();
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        if (this._disposed)
        {
            return ValueTask.CompletedTask;
        }

        this._disposed = true;
        this.Session.SurfacesChanged -= this.OnSurfacesChanged;
        this.Session.RenderCompleted -= this.OnRenderCompleted;
        this.Session.ThemeChanged -= this.OnThemeChanged;
        return ValueTask.CompletedTask;
    }

    private void OnSurfacesChanged(object? sender, EventArgs e)
    {
        if (!this._disposed)
        {
            _ = this.InvokeAsync(this.StateHasChanged);
        }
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

    private Task HandleUserActionAsync(UserActionEventArgs args) =>
        this.Session.NotifyUserActionAsync(args).AsTask();

    private Task HandleDataModelChangedAsync(DataModelChangedEventArgs args) =>
        this.Session.NotifyDataModelChangedAsync(args).AsTask();
}
