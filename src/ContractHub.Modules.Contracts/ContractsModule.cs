using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ContractHub.Modules.Contracts;

// Composition-root entry point for this module — the one thing ContractHub.Api
// (and tests) is meant to call. Everything it wires up is internal.
public static class ContractsModule
{
    public static IServiceCollection AddContractsModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<ContractsDbContext>(options => options.UseNpgsql(connectionString));

        // Scoped, not Singleton: ContractsDbContext is Scoped (AddDbContext's default), and a
        // Singleton holding a Scoped dependency is exactly the captive dependency from Week 1 —
        // ValidateOnBuild in Program.cs would catch it at startup if this were wrong.
        services.AddScoped<IContractRepository, ContractRepository>();
        services.AddScoped<IContractDirectory, ContractDirectory>();
        return services;
    }

    public static async Task MigrateContractsDatabaseAsync(this IServiceProvider provider, CancellationToken cancellationToken = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ContractsDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }
}
