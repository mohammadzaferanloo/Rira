using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using People.V1;

namespace People.Api;

internal sealed class PeopleEndpoint(PeopleOperations people) : PeopleService.PeopleServiceBase
{
    public override Task<Person> Create(CreatePersonRequest request, ServerCallContext context) =>
        Call(context, () => people.Create(request));

    public override Task<Person> Get(GetPersonRequest request, ServerCallContext context) =>
        Call(context, () => people.Get(request));

    public override Task<ListPeopleResponse> List(ListPeopleRequest request, ServerCallContext context) =>
        Call(context, () => people.List(request));

    public override Task<Person> Update(UpdatePersonRequest request, ServerCallContext context) =>
        Call(context, () => people.Update(request));

    public override Task<Empty> Delete(DeletePersonRequest request, ServerCallContext context) =>
        Call(context, () => people.Delete(request));

    private static Task<T> Call<T>(ServerCallContext context, Func<T> operation)
    {
        if (context.CancellationToken.IsCancellationRequested)
        {
            var status = context.Deadline <= DateTime.UtcNow ? StatusCode.DeadlineExceeded : StatusCode.Cancelled;
            throw new RpcException(new Status(status, "Call cancelled or deadline exceeded."));
        }

        return Task.FromResult(operation());
    }
}
