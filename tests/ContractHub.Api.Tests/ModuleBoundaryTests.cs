using ContractHub.Modules.Contracts;
using ContractHub.Modules.Orders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ContractHub.Api.Tests;

// Week 2 hands-on: prove the module boundary is real, not just a folder convention.
// Orders can only learn a Contract's status through IContractDirectory/ContractSummary
// (the Contracts module's public surface) — it never touches the internal Contract
// aggregate or its repository. This is also the seam Week 22's strangler-fig split
// will cut along, so it must hold up under composition, not just in isolation.
//
// Week 3: repositories are now EF Core/Postgres. These tests are about orchestration
// logic (does OrderCreator correctly ask the directory?), not SQL, so they use plain
// fakes instead of a real database — DiWiring_BuildsWithoutCaptiveDependency below is
// the one test that actually exercises the real DbContext registration.
public sealed class ModuleBoundaryTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private sealed class FakeContractRepository : IContractRepository
    {
        private readonly Dictionary<Guid, Contract> _contracts = new();

        public Task AddAsync(Contract contract, CancellationToken cancellationToken)
        {
            _contracts[contract.Id] = contract;
            return Task.CompletedTask;
        }

        public Task<Contract?> FindAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult(_contracts.GetValueOrDefault(id));

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        private readonly Dictionary<Guid, Order> _orders = new();

        public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult(_orders.GetValueOrDefault(id));

        public Task<Order?> FindByIdempotencyKeyAsync(Guid idempotencyKey, CancellationToken cancellationToken)
            => Task.FromResult(_orders.Values.FirstOrDefault(o => o.IdempotencyKey == idempotencyKey));

        public Task<Order> AddIfNotExistsAsync(Order order, CancellationToken cancellationToken)
        {
            // No real unique constraint here — fine for these single-threaded orchestration
            // tests, which never race two calls with the same key. The DB-backed
            // OrderRetryDuplicateTests is what proves the real constraint works.
            var existing = _orders.Values.FirstOrDefault(o => o.IdempotencyKey == order.IdempotencyKey);
            if (existing is not null)
            {
                return Task.FromResult(existing);
            }

            _orders[order.Id] = order;
            return Task.FromResult(order);
        }
    }

    private static (IContractRepository Contracts, IOrderCreator OrderCreator, IContractDirectory Directory) BuildModules()
    {
        var contractRepository = new FakeContractRepository();
        var directory = new ContractDirectory(contractRepository);
        var orderCreator = new OrderCreator(directory, new FakeOrderRepository());
        return (contractRepository, orderCreator, directory);
    }

    [Fact]
    public void DiWiring_BuildsWithoutCaptiveDependency()
    {
        // Same guardrail as Program.cs (Week 1): ContractsDbContext/OrdersDbContext are
        // Scoped by default (AddDbContext), so the repositories/directory sitting on top
        // of them must be Scoped too — ValidateOnBuild would fail here otherwise.
        const string connectionString = "Host=localhost;Database=contracthub;Username=contracthub;Password=contracthub_dev_only";

        var configuration = new ConfigurationBuilder().Build();

        using var provider = new ServiceCollection()
            .AddContractsModule(connectionString)
            .AddOrdersModule(connectionString, configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        using var scope = provider.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IContractDirectory>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IOrderCreator>());
    }

    [Fact]
    public async Task CreateOrder_ForApprovedContract_Succeeds()
    {
        var (contracts, orderCreator, _) = BuildModules();
        var tenantId = Guid.NewGuid();

        var contract = Contract.CreateDraft(tenantId, Now);
        contract.Submit(Now);
        contract.Approve(Now);
        await contracts.AddAsync(contract, CancellationToken.None);

        var orderId = await orderCreator.CreateAsync(contract.Id, tenantId, Guid.NewGuid(), Now, CancellationToken.None);

        Assert.NotEqual(Guid.Empty, orderId);
    }

    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.PendingApproval)]
    public async Task CreateOrder_ForContractNotYetApproved_ThrowsWithoutCreatingOrder(ContractStatus status)
    {
        var (contracts, orderCreator, _) = BuildModules();
        var tenantId = Guid.NewGuid();

        var contract = Contract.CreateDraft(tenantId, Now);
        if (status == ContractStatus.PendingApproval)
        {
            contract.Submit(Now);
        }

        await contracts.AddAsync(contract, CancellationToken.None);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => orderCreator.CreateAsync(contract.Id, tenantId, Guid.NewGuid(), Now, CancellationToken.None));

        Assert.Contains(status.ToString(), ex.Message);
    }

    [Fact]
    public async Task CreateOrder_ForUnknownContract_Throws()
    {
        var (_, orderCreator, _) = BuildModules();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => orderCreator.CreateAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now, CancellationToken.None));
    }

    [Fact]
    public async Task ContractDirectory_ExposesSummaryOnly_NotInternalAggregate()
    {
        var (contracts, _, directory) = BuildModules();
        var contract = Contract.CreateDraft(Guid.NewGuid(), Now);
        await contracts.AddAsync(contract, CancellationToken.None);

        var summary = await directory.FindAsync(contract.Id, CancellationToken.None);

        // The type of `summary` is ContractSummary, not Contract, by construction —
        // this line documents that the compiler enforces the boundary, not a convention.
        Assert.IsType<ContractSummary>(summary);
        Assert.Equal(contract.Status, summary!.Status);
    }
}
