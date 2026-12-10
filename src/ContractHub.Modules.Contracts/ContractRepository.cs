using Microsoft.EntityFrameworkCore;

namespace ContractHub.Modules.Contracts;

internal sealed class ContractRepository : IContractRepository
{
    private readonly ContractsDbContext _db;

    public ContractRepository(ContractsDbContext db)
    {
        _db = db;
    }

    public async Task AddAsync(Contract contract, CancellationToken cancellationToken)
    {
        _db.Contracts.Add(contract);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<Contract?> FindAsync(Guid id, CancellationToken cancellationToken)
        => _db.Contracts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken)
        => _db.SaveChangesAsync(cancellationToken);
}
