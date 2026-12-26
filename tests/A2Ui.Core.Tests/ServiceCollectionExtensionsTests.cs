using System;
using Blazejewicz.A2Ui.Core.Functions;
using Blazejewicz.A2Ui.Core.Surfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Blazejewicz.A2Ui.Core.Tests;

public sealed class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddA2UiCore_WithoutConfigure_ResolvesSurfaceManagerWithDefaultOptions()
    {
        var services = new ServiceCollection();
        services.AddA2UiCore();

        using var sp = services.BuildServiceProvider();
        var sm = sp.GetRequiredService<SurfaceManager>();
        var opts = sp.GetRequiredService<IOptions<SurfaceManagerOptions>>();

        Assert.NotNull(sm);
        Assert.Equal(A2UiErrorHandlingMode.ThrowOnError, opts.Value.ErrorHandlingMode);
    }

    [Fact]
    public void AddA2UiCore_WithConfigure_PropagatesErrorHandlingModeIntoSurfaceManager()
    {
        var services = new ServiceCollection();
        services.AddA2UiCore(opts => opts.ErrorHandlingMode = A2UiErrorHandlingMode.Lenient);

        using var sp = services.BuildServiceProvider();
        var sm = sp.GetRequiredService<SurfaceManager>();
        var opts = sp.GetRequiredService<IOptions<SurfaceManagerOptions>>();

        Assert.Equal(A2UiErrorHandlingMode.Lenient, opts.Value.ErrorHandlingMode);
        // Lenient mode ignores deleteSurface on an unknown surface without throwing.
        sm.Process(
            new Messages.A2UiMessage
            {
                Version = "v0.9",
                DeleteSurface = new Messages.DeleteSurface { SurfaceId = "ghost" },
            }
        );
    }

    [Fact]
    public void AddA2UiCore_SurfaceManagerIsSingleton()
    {
        var services = new ServiceCollection();
        services.AddA2UiCore();

        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope1 = sp.CreateScope();
        using var scope2 = sp.CreateScope();

        var first = scope1.ServiceProvider.GetRequiredService<SurfaceManager>();
        var second = scope2.ServiceProvider.GetRequiredService<SurfaceManager>();
        var firstRegistry = scope1.ServiceProvider.GetRequiredService<IFunctionRegistry>();
        var secondRegistry = scope2.ServiceProvider.GetRequiredService<IFunctionRegistry>();

        Assert.Same(first, second);
        Assert.Same(firstRegistry, secondRegistry);
    }

    [Fact]
    public void AddA2UiCore_ScopedLifetime_IsolatesSurfaceManagerPerScopeAndKeepsRegistrySingleton()
    {
        var services = new ServiceCollection();
        services.AddA2UiCore(ServiceLifetime.Scoped);

        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope1 = sp.CreateScope();
        using var scope2 = sp.CreateScope();

        var scope1First = scope1.ServiceProvider.GetRequiredService<SurfaceManager>();
        var scope1Second = scope1.ServiceProvider.GetRequiredService<SurfaceManager>();
        var scope2First = scope2.ServiceProvider.GetRequiredService<SurfaceManager>();
        var firstRegistry = scope1.ServiceProvider.GetRequiredService<IFunctionRegistry>();
        var secondRegistry = scope2.ServiceProvider.GetRequiredService<IFunctionRegistry>();

        Assert.Same(scope1First, scope1Second);
        Assert.NotSame(scope1First, scope2First);
        Assert.Same(firstRegistry, secondRegistry);
    }

    [Fact]
    public void AddA2UiCore_ScopedLifetime_WithConfigure_PropagatesOptions()
    {
        var services = new ServiceCollection();
        services.AddA2UiCore(ServiceLifetime.Scoped, opts => opts.ErrorHandlingMode = A2UiErrorHandlingMode.Lenient);

        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = sp.CreateScope();
        var sm = scope.ServiceProvider.GetRequiredService<SurfaceManager>();
        var opts = scope.ServiceProvider.GetRequiredService<IOptions<SurfaceManagerOptions>>();

        Assert.NotNull(sm);
        Assert.Equal(A2UiErrorHandlingMode.Lenient, opts.Value.ErrorHandlingMode);
    }

    [Fact]
    public void AddA2UiCore_TransientLifetime_CreatesNewSurfaceManagerPerResolveAndKeepsRegistrySingleton()
    {
        var services = new ServiceCollection();
        services.AddA2UiCore(ServiceLifetime.Transient);

        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope1 = sp.CreateScope();
        using var scope2 = sp.CreateScope();

        var first = scope1.ServiceProvider.GetRequiredService<SurfaceManager>();
        var second = scope1.ServiceProvider.GetRequiredService<SurfaceManager>();
        var firstRegistry = scope1.ServiceProvider.GetRequiredService<IFunctionRegistry>();
        var secondRegistry = scope2.ServiceProvider.GetRequiredService<IFunctionRegistry>();

        Assert.NotSame(first, second);
        Assert.Same(firstRegistry, secondRegistry);
    }

    [Fact]
    public void AddA2UiCore_NullServices_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => A2UiCoreServiceCollectionExtensions.AddA2UiCore(null!));
        Assert.Throws<ArgumentNullException>(() =>
            A2UiCoreServiceCollectionExtensions.AddA2UiCore(null!, ServiceLifetime.Scoped)
        );
    }
}
