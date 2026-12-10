namespace ContractHub.Modules.Contracts;

// internal: this aggregate never crosses the module boundary. Other modules only
// ever see it through ContractSummary/IContractDirectory.
internal sealed class Contract
{
    public Guid Id { get; }
    public Guid TenantId { get; }
    public ContractStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private readonly List<ContractDocument> _documents = new();
    public IReadOnlyCollection<ContractDocument> Documents => _documents;

    // EF Core materialization only — Id/TenantId/CreatedAtUtc have no setter, so EF
    // writes them straight to the backing field via reflection instead of a setter.
    private Contract()
    {
    }

    private Contract(Guid id, Guid tenantId, DateTimeOffset nowUtc)
    {
        Id = id;
        TenantId = tenantId;
        Status = ContractStatus.Draft;
        CreatedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    public static Contract CreateDraft(Guid tenantId, DateTimeOffset nowUtc) => new(Guid.NewGuid(), tenantId, nowUtc);

    // Week 3 N+1 demo fixture only — real document upload/extraction arrives Week 22.
    internal void AddDocument(string fileName, DateTimeOffset nowUtc) => _documents.Add(new ContractDocument(Guid.NewGuid(), Id, fileName, nowUtc));

    public void Submit(DateTimeOffset nowUtc) => TransitionFrom(ContractStatus.Draft, ContractStatus.PendingApproval, nowUtc);

    public void Approve(DateTimeOffset nowUtc) => TransitionFrom(ContractStatus.PendingApproval, ContractStatus.Approved, nowUtc);

    public void Reject(DateTimeOffset nowUtc) => TransitionFrom(ContractStatus.PendingApproval, ContractStatus.Draft, nowUtc);

    public void Activate(DateTimeOffset nowUtc) => TransitionFrom(ContractStatus.Approved, ContractStatus.Active, nowUtc);

    public void Expire(DateTimeOffset nowUtc) => TransitionFrom(ContractStatus.Active, ContractStatus.Expired, nowUtc);

    public void Terminate(DateTimeOffset nowUtc)
    {
        if (Status is ContractStatus.Expired or ContractStatus.Terminated)
        {
            throw new InvalidOperationException($"Cannot terminate Contract {Id}: already in terminal status {Status}.");
        }

        Status = ContractStatus.Terminated;
        UpdatedAtUtc = nowUtc;
    }

    public ContractSummary ToSummary() => new(Id, TenantId, Status);

    private void TransitionFrom(ContractStatus expected, ContractStatus next, DateTimeOffset nowUtc)
    {
        if (Status != expected)
        {
            throw new InvalidOperationException(
                $"Cannot move Contract {Id} from {Status} to {next}; that transition requires status {expected}.");
        }

        Status = next;
        UpdatedAtUtc = nowUtc;
    }
}
