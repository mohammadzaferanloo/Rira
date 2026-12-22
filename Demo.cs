using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;

namespace SimpleCrud;

public static class Demo
{
    public static async Task RunAsync(string address)
    {
        using var channel = GrpcChannel.ForAddress(address);
        var client = new People.PeopleClient(channel);

        var person = await client.CreateAsync(new Person
        {
            FirstName = "Sara",
            LastName = "Ahmadi",
            NationalCode = "0123456789",
            BirthDate = "2000-02-29"
        });
        Console.WriteLine($"1. Create   ID = {person.Id}");

        var key = new PersonId { Id = person.Id };
        var found = await client.GetAsync(key);
        Console.WriteLine($"2. Get      {found.FirstName} {found.LastName}, {found.NationalCode}, {found.BirthDate}");

        found.LastName = "Karimi";
        var updated = await client.UpdateAsync(found);
        Console.WriteLine($"3. Update   {updated.FirstName} {updated.LastName}");

        var list = await client.ListAsync(new Empty());
        foreach (var item in list.People)
            Console.WriteLine($"4. List     ID = {item.Id}, {item.FirstName} {item.LastName}");

        await client.DeleteAsync(key);
        Console.WriteLine($"5. Delete   ID = {key.Id}");

        try
        {
            await client.GetAsync(key);
            throw new InvalidOperationException("The deleted person was still found.");
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            Console.WriteLine($"6. Get      {ex.StatusCode} (expected after delete)");
        }
    }
}
