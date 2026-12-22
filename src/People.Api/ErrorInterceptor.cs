using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.Data.Sqlite;

namespace People.Api;

internal sealed class ErrorInterceptor(ILogger<ErrorInterceptor> logger) : Interceptor
{
    private const int SqliteConstraintUnique = 2067;
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request, ServerCallContext context, UnaryServerMethod<TRequest, TResponse> continuation)
    {
        try
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            return await continuation(request, context);
        }
        catch (RpcException)
        {
            throw;
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            var status = context.Deadline <= DateTime.UtcNow ? StatusCode.DeadlineExceeded : StatusCode.Cancelled;
            throw new RpcException(new Status(status, "Call cancelled or deadline exceeded."));
        }
        catch (SqliteException e) when (e.SqliteExtendedErrorCode == SqliteConstraintUnique)
        {
            throw new RpcException(new Status(StatusCode.AlreadyExists, "national_code is already registered."));
        }
        catch (SqliteException e) when (e.SqliteErrorCode is SqliteBusy or SqliteLocked)
        {
            logger.LogWarning("Database busy during {Method}", context.Method);
            throw new RpcException(new Status(StatusCode.Unavailable, "Database temporarily busy."));
        }
        catch (Exception e)
        {
            var traceId = context.GetHttpContext().TraceIdentifier;
            logger.LogError("Unhandled {ErrorType} during {Method}, trace {TraceId}, SQLite code {Code}",
                e.GetType().Name, context.Method, traceId, (e as SqliteException)?.SqliteExtendedErrorCode);
            throw new RpcException(new Status(StatusCode.Internal, "Unexpected server error."),
                new Metadata { { "trace-id", traceId } });
        }
    }
}
