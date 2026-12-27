using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using People.Application;

namespace People.Infrastructure;

internal static class SqlExecution
{
    public static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> execute, CancellationToken cancellationToken)
    {
        try
        {
            return await execute(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrentChangeException(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // NationalCode is the only client-supplied unique key.
            throw new DuplicateNationalCodeException(ex);
        }
        catch (Exception ex) when ((ex as SqlException ?? ex.InnerException as SqlException)
            is { Number: -2 or 1205 or 1222 })
        {
            throw new StoreUnavailableException(ex);
        }
    }
}
