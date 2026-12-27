using Google.Protobuf.WellKnownTypes;
using Grpc.Core;

namespace SimpleCrud;

// The original gRPC client uses the same operations and data as the controller.
public sealed class PeopleGrpcService(PeopleService people) : People.PeopleBase
{
    public override Task<Person> Create(Person request, ServerCallContext context)
    {
        return Task.FromResult(people.Create(request));
    }

    public override Task<Person> Get(PersonId request, ServerCallContext context)
    {
        return Task.FromResult(people.Get(request));
    }

    public override Task<PersonList> List(Empty request, ServerCallContext context)
    {
        return Task.FromResult(people.List(request));
    }

    public override Task<Person> Update(Person request, ServerCallContext context)
    {
        return Task.FromResult(people.Update(request));
    }

    public override Task<Empty> Delete(PersonId request, ServerCallContext context)
    {
        return Task.FromResult(people.Delete(request));
    }
}
