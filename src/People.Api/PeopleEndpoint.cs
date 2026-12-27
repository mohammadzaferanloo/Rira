using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using People.V1;

namespace People.Api;

internal sealed class PeopleEndpoint(PeopleRpc people, ILogger<PeopleEndpoint> logger) : PeopleService.PeopleServiceBase
{
    public override Task<Person> Create(CreatePersonRequest request, ServerCallContext context)
    {
        return Call(context, token => people.CreateAsync(request, token));
    }

    public override Task<Person> Get(GetPersonRequest request, ServerCallContext context)
    {
        return Call(context, token => people.GetAsync(request, token));
    }

    public override Task<ListPeopleResponse> List(ListPeopleRequest request, ServerCallContext context)
    {
        return Call(context, token => people.ListAsync(request, token));
    }

    public override Task<Person> Update(UpdatePersonRequest request, ServerCallContext context)
    {
        return Call(context, token => people.UpdateAsync(request, token));
    }

    public override Task<Empty> Delete(DeletePersonRequest request, ServerCallContext context)
    {
        return Call(context, token => people.DeleteAsync(request, token));
    }

    private async Task<T> Call<T>(ServerCallContext context, Func<CancellationToken, Task<T>> operation)
    {
        try
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            return await operation(context.CancellationToken);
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
