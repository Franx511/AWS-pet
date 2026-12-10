using Microsoft.Extensions.DependencyInjection;

namespace ContractHub.Api.Tests;

// Week 1 hands-on: intentionally create a captive dependency (a singleton holding a
// scoped service — stand-in for a scoped EF Core DbContext, introduced Week 3), see
// it fail, then fix it. Kept as an executable test so the lesson stays reproducible
// evidence rather than something only observed once during a manual run.
public sealed class CaptiveDependencyTests
{
    private sealed class ScopedResource
    {
        public Guid Id { get; } = Guid.NewGuid();
    }

    private sealed class SingletonHoldingScoped
    {
        public SingletonHoldingScoped(ScopedResource resource)
        {
        }
    }

    private sealed class SingletonUsingScopeFactory
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public SingletonUsingScopeFactory(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public Guid ResolveScopedResourceId()
        {
            using var scope = _scopeFactory.CreateScope();
            return scope.ServiceProvider.GetRequiredService<ScopedResource>().Id;
        }

        public (Guid First, Guid Second) ResolveScopedResourceIdTwiceInSameScope()
        {
            using var scope = _scopeFactory.CreateScope();
            var first = scope.ServiceProvider.GetRequiredService<ScopedResource>().Id;
            var second = scope.ServiceProvider.GetRequiredService<ScopedResource>().Id;
            return (first, second);
        }
    }

    [Fact]
    public void Singleton_DirectlyDependingOnScoped_FailsAtBuildTime()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedResource>();
        services.AddSingleton<SingletonHoldingScoped>();

        // Same guardrail as Program.cs (UseDefaultServiceProvider with ValidateScopes +
        // ValidateOnBuild): turns a silent captive-dependency bug into a startup
        // failure instead of a hard-to-reproduce production bug caused by the
        // singleton pinning the scoped instance's state for the app's entire lifetime.
        var act = () => services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });

        var ex = Record.Exception(act);

        Assert.NotNull(ex);
        Assert.Contains("Cannot consume scoped service", ex.ToString());
    }

    [Fact]
    public void Singleton_UsingScopeFactory_AvoidsCaptiveDependency()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedResource>();
        services.AddSingleton<SingletonUsingScopeFactory>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });

        var singleton = provider.GetRequiredService<SingletonUsingScopeFactory>();

        var firstId = singleton.ResolveScopedResourceId();
        var secondId = singleton.ResolveScopedResourceId();

        // Each resolution creates its own scope, so the singleton never captures one
        // scoped instance's state across requests.
        Assert.NotEqual(firstId, secondId);
    }

    [Fact]
    public void ScopedResource_ResolvedTwiceWithinSameScope_IsTheSameInstance()
    {
        var services = new ServiceCollection();
        services.AddScoped<ScopedResource>();
        services.AddSingleton<SingletonUsingScopeFactory>();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });

        var singleton = provider.GetRequiredService<SingletonUsingScopeFactory>();

        var (first, second) = singleton.ResolveScopedResourceIdTwiceInSameScope();

        // This is what Scoped actually buys over Transient: within one scope, every
        // consumer gets the SAME instance — e.g. two services in the same HTTP
        // request sharing one DbContext instead of each getting its own.
        Assert.Equal(first, second);
    }
}
