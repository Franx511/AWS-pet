using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;

namespace ContractHub.Benchmarks;

// Answers Week 3's first self-check question directly: "how many queries actually hit
// the DB — count it, don't guess." EF Core's own extensibility point, not a custom tool.
internal sealed class QueryCountingInterceptor : DbCommandInterceptor
{
    public int Count { get; private set; }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Count++;
        return base.ReaderExecuting(command, eventData, result);
    }

    // ToListAsync()/etc go through this path, not the sync one above — EF Core has
    // separate sync/async interception hooks, both need overriding to count everything.
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Count++;
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}
