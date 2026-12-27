using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>A2Ui.Core</c> services with a
/// <see cref="IServiceCollection"/>.
/// </summary>
public static class A2UiCoreServiceCollectionExtensions
{
    /// <summary>
    /// Register <see cref="SurfaceManager"/> (singleton), <see cref="IFunctionRegistry"/> (singleton),
    /// and bind <see cref="SurfaceManagerOptions"/> so consumers can inject either directly.
    /// </summary>
    /// <param name="services">The DI service collection to register into.</param>
    /// <param name="configure">
    /// Optional policy configurator. Typical use:
    /// <c>services.AddA2UiCore(opts => opts.ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError)</c>.
    /// When <see langword="null"/>, default options are used.
    /// </param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiCore(
        this IServiceCollection services,
        Action<SurfaceManagerOptions>? configure = null
    ) => AddA2UiCore(services, ServiceLifetime.Singleton, configure);

    /// <summary>
    /// Register <see cref="SurfaceManager"/> with the specified lifetime, <see cref="IFunctionRegistry"/> (singleton),
    /// and bind <see cref="SurfaceManagerOptions"/> so consumers can inject either directly.
    /// </summary>
    /// <param name="services">The DI service collection to register into.</param>
    /// <param name="surfaceManagerLifetime">
    /// The DI lifetime for <see cref="SurfaceManager"/>. Use <see cref="ServiceLifetime.Singleton"/>
    /// for desktop or single-session hosts, or <see cref="ServiceLifetime.Scoped"/> for Blazor Server
    /// per-circuit isolation.
    /// </param>
    /// <param name="configure">
    /// Optional policy configurator. Typical use:
    /// <c>services.AddA2UiCore(ServiceLifetime.Scoped, opts => opts.ErrorHandlingMode = A2UiErrorHandlingMode.ThrowOnError)</c>.
    /// When <see langword="null"/>, default options are used.
    /// </param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiCore(
        this IServiceCollection services,
        ServiceLifetime surfaceManagerLifetime,
        Action<SurfaceManagerOptions>? configure = null
    )
    {
        ArgumentNullException.ThrowIfNull(services);

        if (configure is not null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<SurfaceManagerOptions>();
        }

        services.TryAdd(
            new ServiceDescriptor(
                typeof(SurfaceManager),
                static sp => new SurfaceManager(
                    sp.GetService<ILoggerFactory>(),
                    sp.GetRequiredService<IOptions<SurfaceManagerOptions>>().Value
                ),
                surfaceManagerLifetime
            )
        );
        services.TryAddSingleton<IFunctionRegistry>(BuildFunctionRegistry);

        return services;
    }

    /// <summary>
    /// Registers a customization callback applied on top of <see cref="FunctionRegistryBuilder.CreateDefault"/>
    /// when <see cref="IFunctionRegistry"/> is resolved from dependency injection.
    /// Safe to call multiple times; callbacks run in registration order.
    /// </summary>
    /// <param name="services">The DI service collection to register into.</param>
    /// <param name="configure">Callback customizing the <see cref="FunctionRegistryBuilder"/>.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiFunctions(
        this IServiceCollection services,
        Action<FunctionRegistryBuilder> configure
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddSingleton(configure);
        services.TryAddSingleton<IFunctionRegistry>(BuildFunctionRegistry);

        return services;
    }

    private static FunctionRegistry BuildFunctionRegistry(IServiceProvider sp)
    {
        FunctionRegistryBuilder builder = FunctionRegistryBuilder.CreateDefault(sp.GetService<ILoggerFactory>());
        foreach (Action<FunctionRegistryBuilder> configurator in sp.GetServices<Action<FunctionRegistryBuilder>>())
        {
            configurator(builder);
        }

        return builder.Build();
    }
}
