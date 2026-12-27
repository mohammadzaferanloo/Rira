using People.Domain;

namespace People.Application;

public sealed record PersonDto(long Id, string FirstName, string LastName, string NationalCode, DateOnly BirthDate)
{
    internal static PersonDto From(Person person)
    {
        return new PersonDto(person.Id, person.FirstName, person.LastName, person.NationalCode.Value, person.BirthDate);
    }
}

public sealed record PeoplePage(IReadOnlyList<PersonDto> People, long NextAfterId);
