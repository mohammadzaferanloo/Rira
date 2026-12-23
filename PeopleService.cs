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
            person.Id = _nextId++;
            _people.Add(person);
            return person;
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
            _people[index] = person;
            return person;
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

        int index = _people.FindIndex(p => p.Id == id);
        if (index == -1)
            throw Error(StatusCode.NotFound, "Person not found.");

        return index;
    }

    private void Validate(Person person)
    {
        if (string.IsNullOrWhiteSpace(person.FirstName) || string.IsNullOrWhiteSpace(person.LastName))
            throw Error(StatusCode.InvalidArgument, "First and last names are required.");

        if (person.NationalCode.Length != 10 || !person.NationalCode.All(char.IsAsciiDigit))
            throw Error(StatusCode.InvalidArgument, "National code must have 10 digits (0-9).");

        if (!DateOnly.TryParseExact(person.BirthDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) || date > DateOnly.FromDateTime(DateTime.UtcNow))
            throw Error(StatusCode.InvalidArgument, "Enter a valid birth date (YYYY-MM-DD).");

        if (_people.Any(p => p.NationalCode == person.NationalCode && p.Id != person.Id))
            throw Error(StatusCode.AlreadyExists, "National code already exists.");
    }

    private static RpcException Error(StatusCode code, string message)
    {
        return new RpcException(new Status(code, message));
    }
}
