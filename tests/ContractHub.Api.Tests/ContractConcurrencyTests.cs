using ContractHub.Modules.Contracts;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ContractHub.Api.Tests;

// Week 4 hands-on: prove the lost-update bug from the study-guide psql repro (2
// concurrent writers, last write silently wins) and prove xmin optimistic concurrency
// (ContractsDbContext.UseXminAsConcurrencyToken, Week 4 fix) closes it. Needs the real
// Postgres container from the study-guide (contracthub-postgres, port 5433) — InMemory
// doesn't enforce concurrency tokens, so these are integration tests, not unit tests.
[Collection("compose-postgres")] // shared DB: these classes must not run MigrateAsync at the same time
public sealed class ContractConcurrencyTests
{
    private const string ConnectionString =
        "Host=localhost;Port=5433;Database=contracthub;Username=contracthub;Password=contracthub_dev_only";

    private static ContractsDbContext CreateContext()
        => new(new DbContextOptionsBuilder<ContractsDbContext>().UseNpgsql(ConnectionString).Options);

    private static async Task<Guid> SeedPendingApprovalContractAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var contract = Contract.CreateDraft(Guid.NewGuid(), DateTimeOffset.UtcNow);
        contract.Submit(DateTimeOffset.UtcNow);
        db.Contracts.Add(contract);
        await db.SaveChangesAsync();
        return contract.Id;
    }

    [Fact]
    public async Task Baseline_RawSqlWithoutVersionCheck_LostUpdate_SecondWriteSilentlyWins()
    {
        var id = await SeedPendingApprovalContractAsync();

        // Simulates the pre-fix code path: 2 "requests" both write with no WHERE clause
        // guarding against a concurrent change in between — the psql repro, automated.
        await using var connA = new NpgsqlConnection(ConnectionString);
        await using var connB = new NpgsqlConnection(ConnectionString);
        await connA.OpenAsync();
        await connB.OpenAsync();

        await using (var cmd = new NpgsqlCommand("""UPDATE "Contracts" SET "Status" = 'Approved' WHERE "Id" = @id""", connA))
        {
            cmd.Parameters.AddWithValue("id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        await using (var cmd = new NpgsqlCommand("""UPDATE "Contracts" SET "Status" = 'Draft' WHERE "Id" = @id""", connB))
        {
            cmd.Parameters.AddWithValue("id", id);
            await cmd.ExecuteNonQueryAsync(); // no exception — B has no idea A just wrote 'Approved'
        }

        await using var verifyDb = CreateContext();
        var finalStatus = await verifyDb.Contracts.Where(c => c.Id == id).Select(c => c.Status).SingleAsync();
        Assert.Equal(ContractStatus.Draft, finalStatus); // A's Approved is gone — no trace, no error
    }

    [Fact]
    public async Task Fixed_TwoContextsSameContract_SecondSaveThrowsConcurrencyException()
    {
        var id = await SeedPendingApprovalContractAsync();

        await using var dbA = CreateContext();
        await using var dbB = CreateContext();

        var contractA = await dbA.Contracts.SingleAsync(c => c.Id == id);
        var contractB = await dbB.Contracts.SingleAsync(c => c.Id == id);

        contractA.Approve(DateTimeOffset.UtcNow);
        await dbA.SaveChangesAsync(); // wins — bumps the row's xmin

        contractB.Reject(DateTimeOffset.UtcNow); // still operates on B's stale in-memory copy

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());

        // A's write is intact — B's loss was surfaced as an exception, not silently discarded.
        await using var verifyDb = CreateContext();
        var finalStatus = await verifyDb.Contracts.Where(c => c.Id == id).Select(c => c.Status).SingleAsync();
        Assert.Equal(ContractStatus.Approved, finalStatus);
    }
}
