using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent2;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Composer.Avalonia;
using Microsoft.Extensions.DependencyInjection;

namespace Blazejewicz.A2Ui.Avalonia.Composer.Host;

internal sealed class App(IServiceProvider services) : Application
{
    public override void Initialize()
    {
        this.Styles.Add(new Fluent2Theme());
        this.Styles.Add(
            new Style(x => x.OfType<Control>())
            {
                Setters =
                {
                    new Setter(TextBlock.FontFamilyProperty, new FontFamily("fonts:Inter#Inter")),
                },
            }
        );
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (this.ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            ComposerBridgeSession session = services.GetRequiredService<ComposerBridgeSession>();
            var host = new A2UiComposerHost(session, services);
            singleView.MainView = host;
            _ = host.StartAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
