using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Blazor.Services;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>Blazejewicz.A2Ui.Blazor</c> renderer services with an
/// <see cref="IServiceCollection"/>.
/// </summary>
public static class A2UiBlazorServiceCollectionExtensions
{
    /// <summary>
    /// Registers A2UI Core services with <see cref="ServiceLifetime.Scoped"/> <see cref="Blazejewicz.A2Ui.Core.Surfaces.SurfaceManager"/>,
    /// scoped <see cref="RpcHandler"/> and <see cref="IUrlLauncher"/> (<see cref="BlazorUrlLauncher"/>),
    /// and the frozen 18-control Basic Catalog v1 <see cref="CatalogRegistry{TEntry}"/>.
    /// Scoped lifetimes ensure strict per-circuit state isolation in Blazor Server.
    /// </summary>
    /// <param name="services">The DI service collection to register into.</param>
    /// <param name="configure">Optional callback to customize <see cref="A2UiBlazorOptions"/>.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiBlazor(
        this IServiceCollection services,
        Action<A2UiBlazorOptions>? configure = null
    )
    {
        ArgumentNullException.ThrowIfNull(services);

        A2UiBlazorOptions options = new();
        configure?.Invoke(options);

        services.AddA2UiCore(ServiceLifetime.Scoped);
        services.TryAddSingleton(options);
        services.TryAddSingleton(sp =>
            A2UiBlazorCatalog.CreateDefault(sp.GetService<ILoggerFactory>(), options)
        );
        services.TryAddScoped(sp =>
            new RpcHandler(
                sp.GetService<IFunctionRegistry>(),
                loggerFactory: sp.GetService<ILoggerFactory>()
            )
        );
        services.TryAddScoped<IUrlLauncher>(sp =>
            new BlazorUrlLauncher(
                sp.GetRequiredService<IJSRuntime>(),
                options.MediaUrlPolicy
            )
        );

        return services;
    }
}
