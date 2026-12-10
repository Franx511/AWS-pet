using BenchmarkDotNet.Running;
using ContractHub.Benchmarks;
using Microsoft.EntityFrameworkCore;

if (args.Contains("--counts-only"))
{
    await PrintQueryCounts();
    return;
}

await PrintQueryCounts();
BenchmarkRunner.Run<NPlusOneBenchmarks>();
BenchmarkRunner.Run<HotPathQueryBenchmarks>();

// Answers the Week 3 self-check question directly — how many SQL statements actually
// run for each approach — before looking at any timing number.
static async Task PrintQueryCounts()
{
    await Db.SeedAsync();

    var naiveCounter = new QueryCountingInterceptor();
    await using (var db = Db.CreateContext(naiveCounter))
    {
        var contracts = await db.Contracts.AsNoTracking().ToListAsync();
        foreach (var contract in contracts)
        {
            _ = await db.ContractDocuments.AsNoTracking().Where(d => d.ContractId == contract.Id).ToListAsync();
        }
    }

    var includeCounter = new QueryCountingInterceptor();
    await using (var db = Db.CreateContext(includeCounter))
    {
        _ = await db.Contracts.AsNoTracking().Include(c => c.Documents).ToListAsync();
    }

    Console.WriteLine($"Naive (list + per-Contract fetch): {naiveCounter.Count} SQL queries");
    Console.WriteLine($"Include (single JOIN):             {includeCounter.Count} SQL queries");
}
