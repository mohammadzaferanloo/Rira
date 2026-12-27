using System.Diagnostics;
using Grpc.Core;
using People.Application;
using People.Domain;

namespace People.Api;

internal sealed record RpcFailure(StatusCode Code, string Message, string? TraceId = null)
{
    public static RpcFailure From(Exception exception, ILogger logger)
    {
        switch (exception)
        {
            case DomainValidationException:
            case InvalidRequestException:
                return new RpcFailure(StatusCode.InvalidArgument, exception.Message);
            case PersonNotFoundException:
                return new RpcFailure(StatusCode.NotFound, exception.Message);
            case DuplicateNationalCodeException:
                return new RpcFailure(StatusCode.AlreadyExists, exception.Message);
            case ConcurrentChangeException:
                return new RpcFailure(StatusCode.Aborted, exception.Message);
            case StoreUnavailableException:
                return new RpcFailure(StatusCode.Unavailable, exception.Message);
            default:
                return Unexpected(exception, logger);
        }
    }

    private static RpcFailure Unexpected(Exception exception, ILogger logger)
    {
        var traceId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
        logger.LogError("Unexpected {Type} while processing people request, trace {TraceId}",
            exception.GetType().Name, traceId);
        return new RpcFailure(StatusCode.Internal, "Unexpected server error.", traceId);
    }
}
