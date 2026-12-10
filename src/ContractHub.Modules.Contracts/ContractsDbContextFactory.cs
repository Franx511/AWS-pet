using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ContractHub.Modules.Contracts;

// Lets `dotnet ef migrations` run against this module directly (--project/--startup-project
// both pointing here) without needing ContractHub.Api's DI container wired up.
internal sealed class ContractsDbContextFactory : IDesignTimeDbContextFactory<ContractsDbContext>
{
    public ContractsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("CONTRACTHUB_DB")
            ?? "Host=localhost;Port=5433;Database=contracthub;Username=contracthub;Password=contracthub_dev_only";

        var options = new DbContextOptionsBuilder<ContractsDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ContractsDbContext(options);
    }
}
