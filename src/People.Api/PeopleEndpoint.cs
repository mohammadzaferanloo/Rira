using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using People.V1;

namespace People.Api;

internal sealed class PeopleEndpoint(PeopleRpc people, ILogger<PeopleEndpoint> logger) : PeopleService.PeopleServiceBase
{
    public override Task<Person> Create(CreatePersonRequest request, ServerCallContext context)
    {
        return Call(request, context, people.CreateAsync);
    }

    public override Task<Person> Get(GetPersonRequest request, ServerCallContext context)
    {
        return Call(request, context, people.GetAsync);
    }

    public override Task<ListPeopleResponse> List(ListPeopleRequest request, ServerCallContext context)
    {
        return Call(request, context, people.ListAsync);
    }

    public override Task<Person> Update(UpdatePersonRequest request, ServerCallContext context)
    {
        return Call(request, context, people.UpdateAsync);
    }

    public override Task<Empty> Delete(DeletePersonRequest request, ServerCallContext context)
    {
        return Call(request, context, people.DeleteAsync);
    }

    private async Task<TResponse> Call<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        Func<TRequest, CancellationToken, Task<TResponse>> operation)
    {
        try
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            return await operation(request, context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            var status = context.Deadline <= DateTime.UtcNow ? StatusCode.DeadlineExceeded : StatusCode.Cancelled;
            throw new RpcException(new Status(status, "Call cancelled or deadline exceeded."));
        }
        catch (Exception ex)
        {
            var error = RpcFailure.From(ex, logger);
            var trailers = new Metadata();
            if (error.TraceId is not null)
                trailers.Add("trace-id", error.TraceId);
            throw new RpcException(new Status(error.Code, error.Message), trailers);
        }
    }
}
