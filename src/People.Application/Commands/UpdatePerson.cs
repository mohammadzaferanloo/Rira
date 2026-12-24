namespace People.Application.Commands;

public sealed record UpdatePersonCommand(
    long Id, string FirstName, string LastName, string NationalCode, DateOnly BirthDate);

public sealed class UpdatePersonHandler(IPersonRepository repository, TimeProvider clock)
{
    public async Task<PersonDto> HandleAsync(UpdatePersonCommand command, CancellationToken cancellationToken)
    {
        RequestValidation.RequireId(command.Id);
        var person = await repository.FindAsync(command.Id, cancellationToken) ?? throw new PersonNotFoundException();
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        person.Update(command.FirstName, command.LastName, command.NationalCode, command.BirthDate, today);
        await repository.SaveChangesAsync(cancellationToken);
        return PersonDto.From(person);
    }
}
