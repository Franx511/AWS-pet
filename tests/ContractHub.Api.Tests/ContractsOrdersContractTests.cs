using ContractHub.Modules.Contracts;
using ContractHub.Modules.Orders;

namespace ContractHub.Api.Tests;

// Week 6 hands-on #2: a dedicated contract test for the Contracts/Orders boundary,
// separate from ModuleBoundaryTests (which exercises DI wiring + orchestration logic
// through the real ContractDirectory/FakeContractRepository). This file pins down ONE
// thing: the entire surface Orders is allowed to depend on from Contracts is
// IContractDirectory.FindAsync -> ContractSummary — nothing more.
//
// StubContractDirectory below is deliberately NOT backed by the real Contract
// aggregate/repository at all — it's a hand-built ContractSummary with no Contracts
// module internals behind it. OrderCreator working correctly against this stub proves
// the contract really is this small: Orders never needed anything Contracts' internal
// implementation (state machine, EF Core mapping, storage) could change without
// changing ContractSummary/IContractDirectory's shape.
//
// This test MUST fail if the public surface changes (a field renamed/removed on
// ContractSummary, or IContractDirectory's method signature changes) and MUST NOT fail
// if Contracts changes internal implementation while keeping that surface identical —
// exactly the distinction asked by month-01-backend.md Week 6 Câu 2.
public sealed class ContractsOrdersContractTests
{
    private sealed class StubContractDirectory : IContractDirectory
    {
        private readonly ContractSummary? _summary;

        public StubContractDirectory(ContractSummary? summary) => _summary = summary;

        public Task<ContractSummary?> FindAsync(Guid contractId, CancellationToken cancellationToken)
            => Task.FromResult(_summary);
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
            var existing = _orders.Values.FirstOrDefault(o => o.IdempotencyKey == order.IdempotencyKey);
            if (existing is not null)
            {
                return Task.FromResult(existing);
            }

            _orders[order.Id] = order;
            return Task.FromResult(order);
        }
    }

    [Theory]
    [InlineData(ContractStatus.Approved, true)]
    [InlineData(ContractStatus.Draft, false)]
    [InlineData(ContractStatus.PendingApproval, false)]
    [InlineData(ContractStatus.Active, false)]
    [InlineData(ContractStatus.Expired, false)]
    [InlineData(ContractStatus.Terminated, false)]
    public async Task OrderCreator_DecidesPurelyFromContractSummaryStatus_NoHiddenDependencyOnContractsInternals(
        ContractStatus status, bool shouldSucceed)
    {
        var tenantId = Guid.NewGuid();
        var contractId = Guid.NewGuid();
        var summary = new ContractSummary(contractId, tenantId, status);
        var orderCreator = new OrderCreator(new StubContractDirectory(summary), new FakeOrderRepository());

        if (shouldSucceed)
        {
            var orderId = await orderCreator.CreateAsync(
                contractId, tenantId, Guid.NewGuid(), DateTimeOffset.UtcNow, CancellationToken.None);

            Assert.NotEqual(Guid.Empty, orderId);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => orderCreator.CreateAsync(
                    contractId, tenantId, Guid.NewGuid(), DateTimeOffset.UtcNow, CancellationToken.None));
        }
    }

    [Fact]
    public async Task OrderCreator_WhenContractNotFound_ThrowsWithoutTouchingContractsInternals()
    {
        var orderCreator = new OrderCreator(new StubContractDirectory(null), new FakeOrderRepository());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => orderCreator.CreateAsync(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, CancellationToken.None));
    }
}
