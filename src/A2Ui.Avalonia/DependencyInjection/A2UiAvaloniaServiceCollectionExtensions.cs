using Blazejewicz.A2Ui.Avalonia;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core.Rendering;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>A2Ui.Avalonia</c> renderer services with a
/// <see cref="IServiceCollection"/>.
/// </summary>
public static class A2UiAvaloniaServiceCollectionExtensions
{
    /// <summary>
    /// Registers A2UI Core services (idempotently via <c>TryAdd</c>), the default catalog
    /// (<see cref="CatalogRegistry.CreateDefault(ILoggerFactory?, A2UiAvaloniaOptions?, IA2UiImageLoader?)"/>),
    /// default <see cref="IA2UiImageLoader"/> (<see cref="HttpA2UiImageLoader"/>),
    /// default <see cref="IUrlLauncher"/> (<see cref="AvaloniaUrlLauncher.Instance"/>),
    /// and <see cref="IUiDispatcher"/> (<see cref="AvaloniaUiDispatcher.Instance"/>) as singletons.
    /// </summary>
    /// <param name="services">The DI service collection to register into.</param>
    /// <param name="configure">Optional callback to configure <see cref="A2UiAvaloniaOptions"/>.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    /// <remarks>
    /// This does not register <c>A2UiRenderer</c> or the <c>A2UiSurface</c> control because
    /// both are constructed per-surface-host (the Avalonia control creates its own renderer
    /// to scope the control cache and subscriptions to its surface).
    /// This intentionally does not resolve a bare <see cref="HttpClient"/> from DI to avoid
    /// leaking host authentication headers to third-party image URLs; override <see cref="IA2UiImageLoader"/>
    /// to supply a dedicated image client.
    /// </remarks>
    public static IServiceCollection AddA2UiAvalonia(
        this IServiceCollection services,
        Action<A2UiAvaloniaOptions>? configure = null
    )
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddA2UiCore();

        if (configure is not null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<A2UiAvaloniaOptions>();
        }

        services.TryAddSingleton<IA2UiImageLoader>(sp =>
        {
            A2UiAvaloniaOptions? options = sp.GetService<IOptions<A2UiAvaloniaOptions>>()?.Value;
            return new HttpA2UiImageLoader(
                httpClientFactory: null,
                mediaUrlPolicy: options?.GetEffectiveMediaUrlPolicy(),
                logger: sp.GetService<ILoggerFactory>()?.CreateLogger<HttpA2UiImageLoader>(),
                baseUri: options?.ImageBaseUri
            );
        });
        services.TryAddSingleton(sp =>
            CatalogRegistry.CreateDefault(
                sp.GetService<ILoggerFactory>(),
                sp.GetService<IOptions<A2UiAvaloniaOptions>>()?.Value,
                sp.GetRequiredService<IA2UiImageLoader>()
            )
        );
        services.TryAddSingleton<IUrlLauncher>(AvaloniaUrlLauncher.Instance);
        services.TryAddSingleton<IUiDispatcher>(AvaloniaUiDispatcher.Instance);

        return services;
    }
}
