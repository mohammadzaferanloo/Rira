namespace People.Application.Queries;

public sealed record GetPersonQuery(long Id);

public sealed class GetPersonHandler(IPeopleReader reader)
{
    public async Task<PersonDto> HandleAsync(GetPersonQuery query, CancellationToken cancellationToken)
    {
        RequestValidation.RequireId(query.Id);
        return await reader.GetAsync(query.Id, cancellationToken) ?? throw new PersonNotFoundException();
    }
}
