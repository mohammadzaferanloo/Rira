using Microsoft.EntityFrameworkCore;
using People.Application;
using People.Domain;

namespace People.Infrastructure;

internal sealed class SqlPersonRepository(PeopleDbContext db) : IPersonRepository
{
    public Task<Person?> FindAsync(long id, CancellationToken cancellationToken) =>
        SqlExecution.RunAsync(() => db.People.SingleOrDefaultAsync(p => p.Id == id, cancellationToken));

    public void Add(Person person) => db.People.Add(person);

    public void Remove(Person person) => db.People.Remove(person);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        SqlExecution.RunAsync(() => db.SaveChangesAsync(cancellationToken));
}
