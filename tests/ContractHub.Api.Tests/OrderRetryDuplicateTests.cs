using ContractHub.Modules.Contracts;
using ContractHub.Modules.Orders;
using Microsoft.EntityFrameworkCore;

namespace ContractHub.Api.Tests;

// Week 5 hands-on, Câu 2/3 (month-01-backend.md Week 5 "Cách tiếp cận"). History: the first
// version of this test proved the bug — OrderCreator had no idempotency key, so a client
// retry created a second, distinct Order for the same intent (recorded in
// docs/notebook/week5-anw.md). OrderCreator/Order/OrdersDbContext now take/enforce an
// idempotency key (unique index), so this test proves the FIX: same key reused across
// retries -> exactly 1 Order, no matter how many times CreateAsync is called. Needs the real
// Postgres container (contracthub-postgres, port 5433) — the unique index is a real DB
// constraint, InMemory wouldn't exercise it.
[Collection("compose-postgres")] // shared DB: these classes must not run MigrateAsync at the same time
public sealed class OrderRetryDuplicateTests
{
    // "localhost" hangs ~22s then times out on this machine (Npgsql/IPv6 resolution issue,
    // verified independent of EF Core/ContractHub with a raw Npgsql connection) — "127.0.0.1"
    // connects in ~120ms. ContractConcurrencyTests (Week 4) uses "localhost" too; if it starts
    // timing out the same way, this is why.
    private const string ConnectionString =
        "Host=127.0.0.1;Port=5433;Database=contracthub;Username=contracthub;Password=contracthub_dev_only";

    private static ContractsDbContext CreateContractsContext()
        => new(new DbContextOptionsBuilder<ContractsDbContext>().UseNpgsql(ConnectionString).Options);

    private static OrdersDbContext CreateOrdersContext()
        => new(new DbContextOptionsBuilder<OrdersDbContext>().UseNpgsql(ConnectionString).Options);

    private static async Task<(Guid contractId, Guid tenantId)> SeedApprovedContractAsync()
    {
        await using var db = CreateContractsContext();
        await db.Database.MigrateAsync();

        var tenantId = Guid.NewGuid();
        var contract = Contract.CreateDraft(tenantId, DateTimeOffset.UtcNow);
        contract.Submit(DateTimeOffset.UtcNow);
        contract.Approve(DateTimeOffset.UtcNow); // OrderCreator requires Approved
        db.Contracts.Add(contract);
        await db.SaveChangesAsync();

        return (contract.Id, tenantId);
    }

    [Fact]
    public async Task ClientRetryAfterTimeout_SameIdempotencyKey_CreatesExactlyOneOrder()
    {
        var (contractId, tenantId) = await SeedApprovedContractAsync();

        await using var contractsDb = CreateContractsContext();
        await using var ordersDb = CreateOrdersContext();
        await ordersDb.Database.MigrateAsync();

        var orderCreator = new OrderCreator(
            new ContractDirectory(new ContractRepository(contractsDb)),
            new OrderRepository(ordersDb));

        var now = DateTimeOffset.UtcNow;
        // Generated ONCE, at the start of the client's operation — reused for every retry
        // of this same intent, exactly as Câu 3's review concluded.
        var idempotencyKey = Guid.NewGuid();

        // Request gốc.
        var orderId1 = await orderCreator.CreateAsync(contractId, tenantId, idempotencyKey, now, CancellationToken.None);

        // Client tưởng request gốc timeout nên tự động gửi lại — cùng ý định, cùng idempotency key.
        var orderId2 = await orderCreator.CreateAsync(contractId, tenantId, idempotencyKey, now, CancellationToken.None);

        // Fixed: cùng key -> cùng Order, không tạo bản ghi thứ 2.
        Assert.Equal(orderId1, orderId2);

        await using var verifyDb = CreateOrdersContext();
        var orderCount = await verifyDb.Orders.CountAsync(o => o.ContractId == contractId);
        Assert.Equal(1, orderCount);
    }

    [Fact]
    public async Task TwoDifferentIntents_DifferentIdempotencyKeys_CreateTwoDistinctOrders()
    {
        // Guards against the Câu 3 trap: idempotency key dedupes by CLIENT INTENT, not by
        // request content/ContractId. Two deliberate, separate "create Order" clicks for the
        // same Contract are 2 legitimate Orders, not a duplicate to collapse.
        var (contractId, tenantId) = await SeedApprovedContractAsync();

        await using var contractsDb = CreateContractsContext();
        await using var ordersDb = CreateOrdersContext();
        await ordersDb.Database.MigrateAsync();

        var orderCreator = new OrderCreator(
            new ContractDirectory(new ContractRepository(contractsDb)),
            new OrderRepository(ordersDb));

        var now = DateTimeOffset.UtcNow;

        var orderId1 = await orderCreator.CreateAsync(contractId, tenantId, Guid.NewGuid(), now, CancellationToken.None);
        var orderId2 = await orderCreator.CreateAsync(contractId, tenantId, Guid.NewGuid(), now, CancellationToken.None);

        Assert.NotEqual(orderId1, orderId2);
    }
}
