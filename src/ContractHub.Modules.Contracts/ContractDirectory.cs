namespace ContractHub.Modules.Contracts;

internal sealed class ContractDirectory : IContractDirectory
{
    private readonly IContractRepository _repository;

    public ContractDirectory(IContractRepository repository)
    {
        _repository = repository;
    }

    public async Task<ContractSummary?> FindAsync(Guid contractId, CancellationToken cancellationToken)
        => (await _repository.FindAsync(contractId, cancellationToken))?.ToSummary();
}
