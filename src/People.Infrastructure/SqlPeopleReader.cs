using Microsoft.EntityFrameworkCore;
using People.Application;
using People.Domain;

namespace People.Infrastructure;

internal sealed class SqlPeopleReader(PeopleDbContext db) : IPeopleReader
{
    public Task<PersonDto?> GetAsync(long id, CancellationToken cancellationToken)
    {
        var query = from person in db.People.AsNoTracking()
                    where person.Id == id
                    select person;

        var result = Project(query);
        return SqlExecution.RunAsync(result.SingleOrDefaultAsync, cancellationToken);
    }

    public async Task<IReadOnlyList<PersonDto>> ListAsync(long afterId, int limit, CancellationToken cancellationToken)
    {
        var query = from person in db.People.AsNoTracking()
                    where person.Id > afterId
                    orderby person.Id
                    select person;

        var page = Project(query.Take(limit));
        return await SqlExecution.RunAsync(page.ToListAsync, cancellationToken);
    }

    private static IQueryable<PersonDto> Project(IQueryable<Person> people)
    {
        return from person in people
               select new PersonDto(person.Id, person.FirstName, person.LastName,
                   person.NationalCode.Value, person.BirthDate);
    }
}
