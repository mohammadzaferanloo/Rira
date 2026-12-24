using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using People.Application;
using People.Domain;

namespace People.Infrastructure;

internal sealed class SqlPeopleReader(PeopleDbContext db) : IPeopleReader
{
    private static readonly Expression<Func<Person, PersonDto>> Project =
        p => new PersonDto(p.Id, p.FirstName, p.LastName, p.NationalCode.Value, p.BirthDate);

    public Task<PersonDto?> GetAsync(long id, CancellationToken cancellationToken) =>
        SqlExecution.RunAsync(() => db.People.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(Project)
            .SingleOrDefaultAsync(cancellationToken));

    public async Task<IReadOnlyList<PersonDto>> ListAsync(long afterId, int limit, CancellationToken cancellationToken) =>
        await SqlExecution.RunAsync(() => db.People.AsNoTracking()
            .Where(p => p.Id > afterId)
            .OrderBy(p => p.Id)
            .Take(limit)
            .Select(Project)
            .ToListAsync(cancellationToken));
}
