using Avalonia;
using Avalonia.Markup.Xaml;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels;
using Blazejewicz.A2Ui.Avalonia.Gallery.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Blazejewicz.A2Ui.Avalonia.Gallery;

public sealed partial class App : Application
{
    public static IServiceProvider Services { get; set; } = null!;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (
            this.ApplicationLifetime
            is global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
        )
        {
            var window = Services.GetRequiredService<GalleryWindow>();
            A2UiSurface.SetHostServices(window, Services);
            window.DataContext = Services.GetRequiredService<GalleryViewModel>();
            desktop.MainWindow = window;

            desktop.ShutdownRequested += (_, _) => (Services as IDisposable)?.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
