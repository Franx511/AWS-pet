namespace ContractHub.Modules.Orders;

public interface IOrderCreator
{
    // idempotencyKey must be generated once per client intent and reused across every retry
    // of that intent — a fresh key per HTTP call (even derived deterministically) defeats this.
    Task<Guid> CreateAsync(Guid contractId, Guid tenantId, Guid idempotencyKey, DateTimeOffset nowUtc, CancellationToken cancellationToken);
}
