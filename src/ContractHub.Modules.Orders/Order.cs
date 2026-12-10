namespace ContractHub.Modules.Orders;

// internal, same rule as Contract: never crosses the module boundary directly.
internal sealed class Order
{
    public Guid Id { get; }
    public Guid ContractId { get; }
    public Guid TenantId { get; }

    // Client-generated once per operation intent (e.g. "user clicked Create Order"),
    // reused across every retry of that same intent — never regenerated per HTTP call.
    // Unique index in OrdersDbContext is what actually makes CreateAsync idempotent;
    // this property alone is just the value that index is built on.
    public Guid IdempotencyKey { get; }

    public DateTimeOffset CreatedAtUtc { get; }

    // EF Core materialization only — same trick as Contract.
    private Order()
    {
    }

    private Order(Guid id, Guid contractId, Guid tenantId, Guid idempotencyKey, DateTimeOffset nowUtc)
    {
        Id = id;
        ContractId = contractId;
        TenantId = tenantId;
        IdempotencyKey = idempotencyKey;
        CreatedAtUtc = nowUtc;
    }

    public static Order Create(Guid contractId, Guid tenantId, Guid idempotencyKey, DateTimeOffset nowUtc)
        => new(Guid.NewGuid(), contractId, tenantId, idempotencyKey, nowUtc);
}
