namespace ContractHub.Modules.Contracts;

// internal: storage detail of the Contracts module.
internal interface IContractRepository
{
    Task AddAsync(Contract contract, CancellationToken cancellationToken);

    Task<Contract?> FindAsync(Guid id, CancellationToken cancellationToken);

    // Persists changes made to a Contract already tracked from FindAsync (e.g. after
    // Approve()/Reject()). Throws DbUpdateConcurrencyException on a stale xmin — the
    // caller decides how to surface that (409 Conflict), see ContractConcurrencyTests.
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
