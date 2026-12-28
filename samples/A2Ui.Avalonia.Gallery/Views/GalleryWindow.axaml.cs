using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels;
using Blazejewicz.A2Ui.Avalonia.Themes;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using CoreUserActionEventArgs = Blazejewicz.A2Ui.Core.Actions.UserActionEventArgs;

namespace Blazejewicz.A2Ui.Avalonia.Gallery.Views;

public partial class GalleryWindow : Window
{
    private readonly ILogger<GalleryWindow> _logger;
    private GalleryViewModel? _vm;
    private A2UiSurface? _surfaceHost;
    private A2UiComposerStyles? _composerStyles;

    // Parameterless constructor required by Avalonia XAML loader (AVLN3001).
    public GalleryWindow()
        : this(NullLogger<GalleryWindow>.Instance) { }

    public GalleryWindow(ILogger<GalleryWindow> logger)
    {
        this._logger = logger;
        this.InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        this.UnwireViewModel();

        if (this.DataContext is GalleryViewModel vm)
        {
            this._vm = vm;
            this._vm.PropertyChanged += this.OnViewModelPropertyChanged;
            this.ApplyThemeVariant(vm);
            this.ApplyPresetOverlay(vm);

            this._surfaceHost = this.FindControl<A2UiSurface>("SurfaceHost");

            if (this._surfaceHost is null)
            {
                GalleryWindowLog.SurfaceHostNotFound(this._logger);
                return;
            }

            this._surfaceHost.UserAction += this.OnUserAction;
            this._surfaceHost.DataModelChanged += this.OnDataModelChanged;
        }
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        if (this.DataContext is GalleryViewModel vm)
        {
            try
            {
                await vm.InitializeAsync().ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                // Window closed during initialization — nothing to do
            }
            catch (Exception ex)
            {
                GalleryWindowLog.GalleryInitializationFailed(this._logger, ex);
                this.Title = $"A2UI Gallery — Error: {ex.Message}";
            }
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        GalleryViewModel? vm = this._vm;
        this.UnwireViewModel();
        vm?.Dispose();
        base.OnClosed(e);
    }

    private async void OnCopyShareLinkClickAsync(object? sender, RoutedEventArgs e)
    {
        if (this._vm is null)
        {
            return;
        }

        try
        {
            string url = this._vm.BuildShareablePlaygroundUrl();
            if (this.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(url).ConfigureAwait(true);
            }
        }
        catch (ArgumentException ex)
        {
            this._vm.PayloadErrorMessage = ex.Message;
        }
    }

    private void OnUserAction(object? sender, CoreUserActionEventArgs args) => this._vm?.LogAction(args);

    private void OnDataModelChanged(object? sender, DataModelChangedEventArgs e) =>
        this._vm?.RefreshDataModelJson(e);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (this._vm is null)
        {
            return;
        }

        if (e.PropertyName == nameof(GalleryViewModel.ActiveThemeVariant))
        {
            this.ApplyThemeVariant(this._vm);
        }
        else if (e.PropertyName == nameof(GalleryViewModel.UseComposerPreset))
        {
            this.ApplyPresetOverlay(this._vm);
        }
        else if (e.PropertyName == nameof(GalleryViewModel.UseClassicFluentTheme) && Application.Current is App app)
        {
            app.SetClassicFluentTheme(this._vm.UseClassicFluentTheme);
        }
    }

    private void ApplyThemeVariant(GalleryViewModel vm)
    {
        this.RequestedThemeVariant = vm.ActiveThemeVariant;
        if (Application.Current is App app)
        {
            app.RequestedThemeVariant = vm.ActiveThemeVariant;
        }
    }

    private void ApplyPresetOverlay(GalleryViewModel vm)
    {
        if (vm.UseComposerPreset)
        {
            this._composerStyles ??= new A2UiComposerStyles();
            if (!this.Styles.Contains(this._composerStyles))
            {
                this.Styles.Add(this._composerStyles);
            }
        }
        else if (this._composerStyles is not null)
        {
            this.Styles.Remove(this._composerStyles);
        }
    }

    private void UnwireViewModel()
    {
        if (this._vm is not null)
        {
            this._vm.PropertyChanged -= this.OnViewModelPropertyChanged;
            this._vm = null;
        }

        if (this._surfaceHost is not null)
        {
            this._surfaceHost.UserAction -= this.OnUserAction;
            this._surfaceHost.DataModelChanged -= this.OnDataModelChanged;
            this._surfaceHost = null;
        }
    }
}

internal static partial class GalleryWindowLog
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "SurfaceHost control not found in visual tree"
    )]
    public static partial void SurfaceHostNotFound(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Error, Message = "Failed to initialize gallery")]
    public static partial void GalleryInitializationFailed(ILogger logger, Exception ex);
}
