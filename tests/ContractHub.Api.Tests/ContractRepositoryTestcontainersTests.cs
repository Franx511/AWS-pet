using ContractHub.Modules.Contracts;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace ContractHub.Api.Tests;

// Week 6 hands-on #1: the Postgres-backed tests so far (ContractConcurrencyTests,
// OrderRetryDuplicateTests) all point at the long-running dev container
// (contracthub-postgres, port 5433) started manually/by docker-compose — if that
// container isn't up, those tests fail with a connection error, not a test failure.
// Testcontainers flips this: each test run spins up its OWN disposable Postgres
// container, so the test suite is self-contained and doesn't depend on anything the
// developer has to remember to start first.
public sealed class ContractRepositoryTestcontainersTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("contracthub")
        .WithUsername("contracthub")
        .WithPassword("contracthub_test_only")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private ContractsDbContext CreateContext()
        => new(new DbContextOptionsBuilder<ContractsDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    [Fact]
    public async Task AddAsync_ThenFindAsync_RoundTripsContractThroughRealPostgres()
    {
        await using var db = CreateContext();
        var repository = new ContractRepository(db);
        var tenantId = Guid.NewGuid();
        var contract = Contract.CreateDraft(tenantId, DateTimeOffset.UtcNow);

        await repository.AddAsync(contract, CancellationToken.None);

        await using var verifyDb = CreateContext();
        var found = await new ContractRepository(verifyDb).FindAsync(contract.Id, CancellationToken.None);

        Assert.NotNull(found);
        Assert.Equal(contract.Id, found!.Id);
        Assert.Equal(tenantId, found.TenantId);
        Assert.Equal(ContractStatus.Draft, found.Status);
    }

    [Fact]
    public async Task FindAsync_UnknownId_ReturnsNull()
    {
        await using var db = CreateContext();
        var repository = new ContractRepository(db);

        var found = await repository.FindAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Null(found);
    }

    [Fact]
    public async Task ApproveThenPersist_RoundTripsThroughDirectory_AsApprovedSummary()
    {
        // Same real round-trip, but through the public seam (IContractDirectory) instead
        // of the repository directly — this is what ContractsOrdersContractTests assumes
        // works, proven here against a real database rather than a fake.
        await using var db = CreateContext();
        var repository = new ContractRepository(db);
        var directory = new ContractDirectory(repository);
        var tenantId = Guid.NewGuid();
        var contract = Contract.CreateDraft(tenantId, DateTimeOffset.UtcNow);
        contract.Submit(DateTimeOffset.UtcNow);
        contract.Approve(DateTimeOffset.UtcNow);

        await repository.AddAsync(contract, CancellationToken.None);

        await using var verifyDb = CreateContext();
        var summary = await new ContractDirectory(new ContractRepository(verifyDb))
            .FindAsync(contract.Id, CancellationToken.None);

        Assert.NotNull(summary);
        Assert.Equal(ContractStatus.Approved, summary!.Status);
    }
}
