using ContractHub.Modules.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ContractHub.Benchmarks;

internal static class Db
{
    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("CONTRACTHUB_DB")
        ?? "Host=localhost;Port=5433;Database=contracthub;Username=contracthub;Password=contracthub_dev_only";

    public static ContractsDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var builder = new DbContextOptionsBuilder<ContractsDbContext>().UseNpgsql(ConnectionString);
        if (interceptors.Length > 0)
        {
            builder.AddInterceptors(interceptors);
        }

        return new ContractsDbContext(builder.Options);
    }

    // 200 Contracts x 3 Documents — enough for the N+1 cost to show up clearly in both
    // query count and wall-clock time without needing a huge dataset.
    public static async Task<List<Guid>> SeedAsync(int contractCount = 200, int documentsPerContract = 3)
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        // Reset just this module's tables (not the whole DB — Orders/migration history
        // live here too) so re-running the benchmark doesn't pile up duplicate rows.
        await db.Database.ExecuteSqlRawAsync("""TRUNCATE TABLE "ContractDocuments", "Contracts" CASCADE""");

        var tenantId = Guid.NewGuid();
        var ids = new List<Guid>();
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < contractCount; i++)
        {
            var contract = Contract.CreateDraft(tenantId, now);
            for (var d = 0; d < documentsPerContract; d++)
            {
                contract.AddDocument($"contract-{i}-doc-{d}.pdf", now);
            }

            db.Contracts.Add(contract);
            ids.Add(contract.Id);
        }

        await db.SaveChangesAsync();
        return ids;
    }
}
