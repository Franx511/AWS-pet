using ContractHub.Modules.Contracts;

namespace ContractHub.Modules.Orders;

internal sealed class OrderCreator : IOrderCreator
{
    private readonly IContractDirectory _contractDirectory;
    private readonly IOrderRepository _orderRepository;

    public OrderCreator(IContractDirectory contractDirectory, IOrderRepository orderRepository)
    {
        _contractDirectory = contractDirectory;
        _orderRepository = orderRepository;
    }

    public async Task<Guid> CreateAsync(Guid contractId, Guid tenantId, Guid idempotencyKey, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        // Fast path: a retry carrying a key we've already completed skips the Contract
        // lookup entirely — it doesn't matter if the Contract has since changed status,
        // this call already succeeded once under the status it had back then.
        var existing = await _orderRepository.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            return existing.Id;
        }

        var contract = await _contractDirectory.FindAsync(contractId, cancellationToken);
        if (contract is null)
        {
            throw new InvalidOperationException($"Cannot create an Order: Contract {contractId} was not found.");
        }

        // The whole point of Week 2 lives in this one check: Orders asks the
        // Contracts module's public directory, never the Contract aggregate or its
        // table directly. If Contracts is extracted into its own service later
        // (Week 22), this call becomes an HTTP/gRPC call and nothing else changes.
        if (contract.Status != ContractStatus.Approved)
        {
            throw new InvalidOperationException(
                $"Cannot create an Order for Contract {contractId}: status is {contract.Status}, expected Approved.");
        }

        var order = Order.Create(contractId, tenantId, idempotencyKey, nowUtc);
        var persisted = await _orderRepository.AddIfNotExistsAsync(order, cancellationToken);
        return persisted.Id;
    }
}
