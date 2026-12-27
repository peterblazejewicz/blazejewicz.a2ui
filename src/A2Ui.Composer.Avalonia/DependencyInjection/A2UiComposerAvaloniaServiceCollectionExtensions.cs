using Blazejewicz.A2Ui.Avalonia;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Composer.Avalonia;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>Blazejewicz.A2Ui.Composer.Avalonia</c> services.
/// </summary>
public static class A2UiComposerAvaloniaServiceCollectionExtensions
{
    /// <summary>
    /// Registers <c>A2Ui.Avalonia</c>, <c>A2Ui.Composer</c>, and <see cref="AvaloniaComposerBridgeTransport"/>
    /// for browser WebAssembly hosts.
    /// </summary>
    /// <param name="services">The DI service collection.</param>
    /// <param name="configure">Optional callback to configure <see cref="A2UiComposerOptions"/>.</param>
    /// <param name="configureAvalonia">Optional callback to configure <see cref="A2UiAvaloniaOptions"/>.</param>
    /// <param name="moduleUrl">Optional URL to <c>a2ui-composer-bridge.js</c> relative to <c>_framework/dotnet.js</c>.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiComposerAvalonia(
        this IServiceCollection services,
        Action<A2UiComposerOptions>? configure = null,
        Action<A2UiAvaloniaOptions>? configureAvalonia = null,
        string moduleUrl = "../js/a2ui-composer-bridge.js"
    )
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddA2UiAvalonia(configureAvalonia);
        services.AddA2UiComposer(
            options =>
            {
                options.SupportsHighlight = true;
                configure?.Invoke(options);
            },
            ServiceLifetime.Singleton
        );
        services.TryAddSingleton<IComposerBridgeTransport>(_ => new AvaloniaComposerBridgeTransport(moduleUrl));
        return services;
    }
}
