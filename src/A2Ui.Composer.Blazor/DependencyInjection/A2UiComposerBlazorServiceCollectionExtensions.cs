using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Composer;
using Blazejewicz.A2Ui.Composer.Blazor;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>Blazejewicz.A2Ui.Composer.Blazor</c> services.
/// </summary>
public static class A2UiComposerBlazorServiceCollectionExtensions
{
    /// <summary>
    /// Registers <c>A2Ui.Blazor</c>, <c>A2Ui.Composer</c>, and the async <see cref="BlazorComposerBridgeTransport"/>
    /// with scoped lifetimes (safe for Blazor Server and WebAssembly).
    /// </summary>
    /// <param name="services">The DI service collection.</param>
    /// <param name="configure">Optional callback to configure <see cref="A2UiComposerOptions"/>.</param>
    /// <param name="configureBlazor">Optional callback to configure <see cref="A2UiBlazorOptions"/>.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiComposerBlazor(
        this IServiceCollection services,
        Action<A2UiComposerOptions>? configure = null,
        Action<A2UiBlazorOptions>? configureBlazor = null
    )
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddA2UiBlazor(configureBlazor);
        services.AddA2UiComposer(
            options =>
            {
                options.SupportsHighlight = true;
                configure?.Invoke(options);
            },
            ServiceLifetime.Scoped
        );
        services.TryAddScoped<IComposerBridgeTransport, BlazorComposerBridgeTransport>();
        return services;
    }
}
