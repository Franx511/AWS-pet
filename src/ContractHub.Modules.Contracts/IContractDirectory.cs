namespace ContractHub.Modules.Contracts;

// Public contract of the Contracts module — the ONLY door other modules may knock on.
// Orders must never reference the internal Contract type or its storage directly.
public interface IContractDirectory
{
    Task<ContractSummary?> FindAsync(Guid contractId, CancellationToken cancellationToken);
}
