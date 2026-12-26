using Blazejewicz.A2Ui.AgUi;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>Blazejewicz.A2Ui.AgUi</c> bridge services with an
/// <see cref="IServiceCollection"/>.
/// </summary>
public static class A2UiAgUiServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="AgentEventBridge"/> and configures <see cref="AgentEventBridgeOptions"/>
    /// with the specified <paramref name="lifetime"/> (default: <see cref="ServiceLifetime.Singleton"/>).
    /// Requires <see cref="SurfaceManager"/> and <see cref="IUiDispatcher"/> to be registered in the container.
    /// </summary>
    /// <param name="services">The DI service collection to register into.</param>
    /// <param name="configure">Optional callback to configure <see cref="AgentEventBridgeOptions"/>.</param>
    /// <param name="lifetime">
    /// Service lifetime for <see cref="AgentEventBridge"/>. Use <see cref="ServiceLifetime.Singleton"/> for desktop apps
    /// and <see cref="ServiceLifetime.Scoped"/> for Blazor Server circuits.
    /// </param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddA2UiAgUi(
        this IServiceCollection services,
        Action<AgentEventBridgeOptions>? configure = null,
        ServiceLifetime lifetime = ServiceLifetime.Singleton
    )
    {
        ArgumentNullException.ThrowIfNull(services);

        if (configure is not null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<AgentEventBridgeOptions>();
        }

        services.TryAdd(
            new ServiceDescriptor(
                typeof(AgentEventBridge),
                sp => new AgentEventBridge(
                    sp.GetRequiredService<SurfaceManager>(),
                    sp.GetRequiredService<IUiDispatcher>(),
                    sp.GetService<ILogger<AgentEventBridge>>(),
                    sp.GetRequiredService<IOptions<AgentEventBridgeOptions>>().Value
                ),
                lifetime
            )
        );

        return services;
    }
}
