namespace ContractHub.Modules.Contracts;

// The only shape of a Contract that other modules (Orders) are allowed to see —
// deliberately thinner than the internal Contract aggregate.
public sealed record ContractSummary(Guid Id, Guid TenantId, ContractStatus Status);
