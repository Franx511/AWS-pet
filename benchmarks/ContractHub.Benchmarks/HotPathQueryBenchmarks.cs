using BenchmarkDotNet.Attributes;
using ContractHub.Modules.Contracts;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ContractHub.Benchmarks;

// Week 3 hands-on: "tra cứu Contract theo tenant + status" is the representative
// hot-path query — compare EF Core LINQ vs hand-written SQL through Dapper. See
// docs/adr/ADR-003 for the decision this produced.
[MemoryDiagnoser]
public class HotPathQueryBenchmarks
{
    private Guid _tenantId;

    [GlobalSetup]
    public async Task Setup()
    {
        await Db.SeedAsync(contractCount: 500, documentsPerContract: 0);

        await using var db = Db.CreateContext();
        var contracts = await db.Contracts.ToListAsync();
        var now = DateTimeOffset.UtcNow;

        // Half the seeded contracts go through Draft -> PendingApproval -> Approved so
        // the "by tenant + status" query has a realistic subset to filter down to.
        _tenantId = contracts[0].TenantId;
        foreach (var contract in contracts.Take(contracts.Count / 2))
        {
            contract.Submit(now);
            contract.Approve(now);
        }

        await db.SaveChangesAsync();
    }

    [Benchmark(Baseline = true)]
    public async Task<int> EfCore()
    {
        await using var db = Db.CreateContext();
        return await db.Contracts
            .AsNoTracking()
            .Where(c => c.TenantId == _tenantId && c.Status == ContractStatus.Approved)
            .CountAsync();
    }

    [Benchmark]
    public async Task<int> Dapper()
    {
        await using var connection = new NpgsqlConnection(Db.ConnectionString);
        const string sql = """
            SELECT COUNT(*) FROM "Contracts" WHERE "TenantId" = @TenantId AND "Status" = @Status
            """;
        return await connection.QuerySingleAsync<int>(sql, new { TenantId = _tenantId, Status = ContractStatus.Approved.ToString() });
    }
}
