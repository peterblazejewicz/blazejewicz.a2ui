using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Themes.Fluent;
using Avalonia.Themes.Fluent2;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Avalonia.Gallery.ViewModels;
using Blazejewicz.A2Ui.Avalonia.Gallery.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Blazejewicz.A2Ui.Avalonia.Gallery;

public sealed partial class App : Application
{
    public static IServiceProvider Services { get; set; } = null!;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Switches the active Avalonia shell theme between Fluent 2 and classic Fluent.</summary>
    public void SetClassicFluentTheme(bool useClassicFluent)
    {
        for (int i = 0; i < this.Styles.Count; i++)
        {
            if (this.Styles[i] is Fluent2Theme or FluentTheme)
            {
                bool isClassic = this.Styles[i] is FluentTheme;
                if (isClassic != useClassicFluent)
                {
                    this.Styles[i] = useClassicFluent ? new FluentTheme() : new Fluent2Theme();
                }

                return;
            }
        }
    }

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
