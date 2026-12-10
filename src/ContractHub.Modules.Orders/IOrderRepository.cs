namespace ContractHub.Modules.Orders;

internal interface IOrderRepository
{
    Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<Order?> FindByIdempotencyKeyAsync(Guid idempotencyKey, CancellationToken cancellationToken);

    // Returns the persisted Order either way: the one just inserted, or — if a concurrent
    // retry carrying the same idempotency key won the race — the one that request inserted.
    Task<Order> AddIfNotExistsAsync(Order order, CancellationToken cancellationToken);
}
