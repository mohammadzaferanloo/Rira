namespace People.Application.Commands;

public sealed record DeletePersonCommand(long Id);

public sealed class DeletePersonHandler(IPersonRepository repository)
{
    public async Task HandleAsync(DeletePersonCommand command, CancellationToken cancellationToken)
    {
        RequestValidation.RequireId(command.Id);
        var person = await repository.FindAsync(command.Id, cancellationToken) ?? throw new PersonNotFoundException();
        repository.Remove(person);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
