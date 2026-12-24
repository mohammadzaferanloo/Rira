using System.Diagnostics;
using Grpc.Core;
using People.Application;
using People.Domain;

namespace People.Api;

internal sealed record RpcFailure(StatusCode Code, string Message, string? TraceId = null)
{
    public static RpcFailure From(Exception exception, ILogger logger) => exception switch
    {
        DomainValidationException or InvalidRequestException => new(StatusCode.InvalidArgument, exception.Message),
        PersonNotFoundException => new(StatusCode.NotFound, exception.Message),
        DuplicateNationalCodeException => new(StatusCode.AlreadyExists, exception.Message),
        ConcurrentChangeException => new(StatusCode.Aborted, exception.Message),
        StoreUnavailableException => new(StatusCode.Unavailable, exception.Message),
        _ => Unexpected(exception, logger)
    };

    private static RpcFailure Unexpected(Exception exception, ILogger logger)
    {
        var traceId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
        logger.LogError("Unexpected {Type} while processing people request, trace {TraceId}",
            exception.GetType().Name, traceId);
        return new RpcFailure(StatusCode.Internal, "Unexpected server error.", traceId);
    }
}
