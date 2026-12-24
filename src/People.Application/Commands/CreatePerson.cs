using People.Domain;

namespace People.Application.Commands;

public sealed record CreatePersonCommand(string FirstName, string LastName, string NationalCode, DateOnly BirthDate);

public sealed class CreatePersonHandler(IPersonRepository repository, TimeProvider clock)
{
    public async Task<PersonDto> HandleAsync(CreatePersonCommand command, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var person = Person.Create(command.FirstName, command.LastName, command.NationalCode, command.BirthDate, today);
        repository.Add(person);
        await repository.SaveChangesAsync(cancellationToken);
        return PersonDto.From(person);
    }
}
