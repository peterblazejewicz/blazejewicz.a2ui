using Blazejewicz.A2Ui.Blazor;
using Blazejewicz.A2Ui.Blazor.Catalog;
using Blazejewicz.A2Ui.Blazor.Services;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Rpc;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering <c>Blazejewicz.A2Ui.Blazor</c> renderer services with an
/// <see cref="IServiceCollection"/>.
/// </summary>
public static class A2UiBlazorServiceCollectionExtensions
{
    /// <summary>
    /// Registers A2UI Core services for ASP.NET Core Blazor (Server, WebAssembly, Auto, Static SSR)
    /// and Blazor Hybrid (MAUI, WPF, WinForms), including <see cref="ServiceLifetime.Scoped"/>
    /// <see cref="Blazejewicz.A2Ui.Core.Surfaces.SurfaceManager"/>, scoped <see cref="IUiDispatcher"/>
    /// (<see cref="BlazorUiDispatcher"/>), scoped <see cref="RpcHandler"/> (wired to an optional
    /// <see cref="IRendererMessageTransport"/>), scoped <see cref="IUrlLauncher"/>
    /// (<see cref="BlazorUrlLauncher"/>), and the frozen 18-control Basic Catalog v1
    /// <see cref="CatalogRegistry{TEntry}"/>. Scoped lifetimes ensure strict per-circuit state isolation
    /// in Blazor Server; Blazor Hybrid hosts can register a custom <see cref="IUrlLauncher"/> before
    /// calling <see cref="AddA2UiBlazor"/> to delegate external URLs to the operating system browser.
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

        if (configure is not null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<A2UiBlazorOptions>();
        }

        services.AddA2UiCore(ServiceLifetime.Scoped);
        services.TryAddSingleton(sp => sp.GetRequiredService<IOptions<A2UiBlazorOptions>>().Value);
        services.TryAddSingleton(sp =>
            A2UiBlazorCatalog.CreateDefault(
                sp.GetService<ILoggerFactory>(),
                sp.GetRequiredService<IOptions<A2UiBlazorOptions>>().Value
            )
        );
        services.TryAddScoped(sp =>
            new RpcHandler(
                sp.GetService<IFunctionRegistry>(),
                transport: sp.GetService<IRendererMessageTransport>(),
                loggerFactory: sp.GetService<ILoggerFactory>()
            )
        );
        services.TryAddScoped<IUiDispatcher>(sp =>
            new BlazorUiDispatcher(sp.GetService<ILoggerFactory>()?.CreateLogger<BlazorUiDispatcher>())
        );
        services.TryAddScoped<A2UiJsInterop>();
        services.TryAddScoped<IUrlLauncher>(sp =>
            new BlazorUrlLauncher(sp.GetRequiredService<A2UiJsInterop>())
        );

        return services;
    }
}
