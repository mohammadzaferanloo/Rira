using System.Net;
using System.Net.Http.Headers;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;

namespace SimpleCrud;

public static class Demo
{
    public static async Task RunAsync(string address)
    {
        using var client = new HttpClient
        {
            BaseAddress = new Uri(address + "/rpc/people/"),
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact
        };

        var person = await Send(client, "Create", new Person
        {
            FirstName = "Sara",
            LastName = "Ahmadi",
            NationalCode = "0123456789",
            BirthDate = "2000-02-29"
        }, Person.Parser);
        Console.WriteLine($"1. Create   ID = {person.Id}");

        var key = new PersonId { Id = person.Id };
        var found = await Send(client, "Get", key, Person.Parser);
        Console.WriteLine($"2. Get      {found.FirstName} {found.LastName}, {found.NationalCode}, {found.BirthDate}");

        found.LastName = "Karimi";
        var updated = await Send(client, "Update", found, Person.Parser);
        Console.WriteLine($"3. Update   {updated.FirstName} {updated.LastName}");

        var list = await Send(client, "List", new Empty(), PersonList.Parser);
        foreach (var item in list.People)
            Console.WriteLine($"4. List     ID = {item.Id}, {item.FirstName} {item.LastName}");

        await Send(client, "Delete", key, Empty.Parser);
        Console.WriteLine($"5. Delete   ID = {key.Id}");

        try
        {
            await Send(client, "Get", key, Person.Parser);
            throw new InvalidOperationException("The deleted person was still found.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            Console.WriteLine($"6. Get      {ex.StatusCode} (expected after delete)");
        }
    }

    private static async Task<T> Send<T>(HttpClient client, string action, IMessage request, MessageParser<T> parser)
        where T : IMessage<T>
    {
        using var content = new ByteArrayContent(request.ToByteArray());
        content.Headers.ContentType = new MediaTypeHeaderValue("application/protobuf");
        using var response = await client.PostAsync(action, content);
        if (response.Content.Headers.ContentType?.MediaType != "application/protobuf")
            throw new InvalidDataException($"Unexpected response for {action}: {response.StatusCode}");

        var bytes = await response.Content.ReadAsByteArrayAsync();

        if (!response.IsSuccessStatusCode)
        {
            var error = RpcError.Parser.ParseFrom(bytes);
            throw new HttpRequestException($"{error.Code}: {error.Message}", null, response.StatusCode);
        }

        return parser.ParseFrom(bytes);
    }
}
