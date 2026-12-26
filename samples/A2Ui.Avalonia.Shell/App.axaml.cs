using Avalonia;
using Avalonia.Markup.Xaml;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Shell.ViewModels;
using Blazejewicz.A2Ui.Avalonia.Shell.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Blazejewicz.A2Ui.Avalonia.Shell;

public sealed partial class App : Application
{
    // Set by Program.BuildAvaloniaApp() before OnFrameworkInitializationCompleted runs.
    public static IServiceProvider Services { get; set; } = null!;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (
            this.ApplicationLifetime
            is global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
        )
        {
            var window = Services.GetRequiredService<ShellWindow>();
            window.DataContext = Services.GetRequiredService<ShellViewModel>();
            A2UiSurface.SetHostServices(window, Services);
            desktop.MainWindow = window;

            desktop.ShutdownRequested += (_, _) => (Services as IDisposable)?.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
