using Blazejewicz.A2Ui.Composer;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>Blazejewicz.A2Ui.Composer</c> bridge services.
/// </summary>
public static class A2UiComposerServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="A2UiComposerOptions"/>, <see cref="IComposerCatalogProvider"/>, and
    /// <see cref="ComposerBridgeSession"/> using the specified <paramref name="lifetime"/>.
    /// </summary>
    /// <param name="services">The DI service collection.</param>
    /// <param name="configure">Optional callback to configure <see cref="A2UiComposerOptions"/>.</param>
    /// <param name="lifetime">Service lifetime for the catalog provider and bridge session.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiComposer(
        this IServiceCollection services,
        Action<A2UiComposerOptions>? configure = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped
    )
    {
        ArgumentNullException.ThrowIfNull(services);

        if (configure is not null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<A2UiComposerOptions>();
        }

        services.TryAdd(new ServiceDescriptor(typeof(IComposerCatalogProvider), typeof(OptionsComposerCatalogProvider), lifetime));
        services.TryAdd(new ServiceDescriptor(typeof(ComposerBridgeSession), typeof(ComposerBridgeSession), lifetime));
        return services;
    }
}
