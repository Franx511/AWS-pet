using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ContractHub.Modules.Orders;

internal sealed class OrderRepository : IOrderRepository
{
    private readonly OrdersDbContext _db;

    public OrderRepository(OrdersDbContext db)
    {
        _db = db;
    }

    public Task<Order?> FindAsync(Guid id, CancellationToken cancellationToken)
        => _db.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public Task<Order?> FindByIdempotencyKeyAsync(Guid idempotencyKey, CancellationToken cancellationToken)
        => _db.Orders.FirstOrDefaultAsync(o => o.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task<Order> AddIfNotExistsAsync(Order order, CancellationToken cancellationToken)
    {
        _db.Orders.Add(order);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return order;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Lost the race: another request with the same idempotency key committed first.
            // Detach our half-inserted entity so this context can be reused, then hand back
            // the winner's Order instead of surfacing the conflict as an error.
            _db.Entry(order).State = EntityState.Detached;
            return await _db.Orders.SingleAsync(o => o.IdempotencyKey == order.IdempotencyKey, cancellationToken);
        }
    }
}
