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
        catch (Exception ex) when ((ex as SqlException ?? ex.InnerException as SqlException)
            is { Number: -2 or 1205 or 1222 })
        {
            throw new StoreUnavailableException(ex);
        }
    }
}
