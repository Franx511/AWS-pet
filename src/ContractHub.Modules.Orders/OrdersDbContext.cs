using Microsoft.EntityFrameworkCore;

namespace ContractHub.Modules.Orders;

internal sealed class OrdersDbContext : DbContext
{
    public OrdersDbContext(DbContextOptions<OrdersDbContext> options) : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
            // Same trap as Contract: get-only properties EF never otherwise touches
            // (no setter, no binding constructor) get silently dropped from the model
            // unless named here — see ContractsDbContext for the full explanation.
            entity.Property(o => o.ContractId);
            entity.Property(o => o.TenantId);
            entity.Property(o => o.IdempotencyKey);
            entity.Property(o => o.CreatedAtUtc);

            // Enforces idempotency at the DB level — two concurrent retries racing past the
            // in-memory FindByIdempotencyKeyAsync check both try to INSERT; this index makes
            // the loser's SaveChangesAsync throw instead of silently creating a duplicate Order.
            entity.HasIndex(o => o.IdempotencyKey).IsUnique();
        });
    }
}
