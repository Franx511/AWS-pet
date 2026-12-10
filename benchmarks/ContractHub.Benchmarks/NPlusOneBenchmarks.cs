using BenchmarkDotNet.Attributes;
using ContractHub.Modules.Contracts;
using Microsoft.EntityFrameworkCore;

namespace ContractHub.Benchmarks;

// Week 3 hands-on: load a list of Contracts with their Documents 3 ways, measure the
// difference instead of assuming it. See docs/adr/ADR-003 for the conclusion.
[MemoryDiagnoser]
public class NPlusOneBenchmarks
{
    [GlobalSetup]
    public async Task Setup() => await Db.SeedAsync();

    // The naive, easy-to-write-by-accident version: fetch Contracts, then fetch each
    // Contract's Documents separately in a loop. 1 query for the list + 1 per Contract.
    [Benchmark(Baseline = true)]
    public async Task<int> Naive()
    {
        await using var db = Db.CreateContext();
        var contracts = await db.Contracts.AsNoTracking().ToListAsync();

        var total = 0;
        foreach (var contract in contracts)
        {
            var documents = await db.ContractDocuments
                .AsNoTracking()
                .Where(d => d.ContractId == contract.Id)
                .ToListAsync();
            total += documents.Count;
        }

        return total;
    }

    // Fix #1: Include — 1 query total (SQL JOIN), full entities loaded.
    [Benchmark]
    public async Task<int> WithInclude()
    {
        await using var db = Db.CreateContext();
        var contracts = await db.Contracts.AsNoTracking().Include(c => c.Documents).ToListAsync();
        return contracts.Sum(c => c.Documents.Count);
    }

    // Fix #2: projection — 1 query, only the document COUNT is materialized, no
    // ContractDocument rows/entities ever cross the wire.
    [Benchmark]
    public async Task<int> WithProjection()
    {
        await using var db = Db.CreateContext();
        return await db.Contracts.AsNoTracking().Select(c => c.Documents.Count).SumAsync();
    }
}
