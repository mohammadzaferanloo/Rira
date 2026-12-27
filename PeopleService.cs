using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;

namespace SimpleCrud;

public class PeopleService
{
    private readonly List<Person> _people = new();
    private readonly object _lock = new();
    private int _nextId = 1;

    public Person Create(Person person)
    {
        lock (_lock)
        {
            if (person.Id != 0)
                throw Error(StatusCode.InvalidArgument, "Leave id empty when creating a person.");

            Validate(person);
            var created = CopyFields(person, _nextId++);
            _people.Add(created);
            return created;
        }
    }

    public Person Get(PersonId request)
    {
        lock (_lock)
        {
            int index = FindIndex(request.Id);
            return _people[index];
        }
    }

    public PersonList List(Empty request)
    {
        lock (_lock)
        {
            var result = new PersonList();
            result.People.AddRange(_people);
            return result;
        }
    }

    public Person Update(Person person)
    {
        lock (_lock)
        {
            int index = FindIndex(person.Id);
            Validate(person);
            var updated = CopyFields(person, person.Id);
            _people[index] = updated;
            return updated;
        }
    }

    public Empty Delete(PersonId request)
    {
        lock (_lock)
        {
            int index = FindIndex(request.Id);
            _people.RemoveAt(index);
            return new Empty();
        }
    }

    private int FindIndex(int id)
    {
        if (id <= 0)
            throw Error(StatusCode.InvalidArgument, "Id must be positive.");

        for (int index = 0; index < _people.Count; index++)
        {
            if (_people[index].Id == id)
                return index;
        }

        throw Error(StatusCode.NotFound, "Person not found.");
    }

    private static void Validate(Person person)
    {
        if (string.IsNullOrWhiteSpace(person.FirstName) || string.IsNullOrWhiteSpace(person.LastName))
            throw Error(StatusCode.InvalidArgument, "First and last names are required.");

        if (!DateOnly.TryParseExact(person.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) || date > DateOnly.FromDateTime(DateTime.UtcNow))
            throw Error(StatusCode.InvalidArgument, "Enter a valid birth date (YYYY-MM-DD).");
    }

    // Rebuild the message so unknown fields from older clients are never stored or returned.
    private static Person CopyFields(Person person, int id)
    {
        return new Person
        {
            Id = id,
            FirstName = person.FirstName,
            LastName = person.LastName,
            BirthDate = person.BirthDate
        };
    }

    private static RpcException Error(StatusCode code, string message)
    {
        return new RpcException(new Status(code, message));
    }
}
