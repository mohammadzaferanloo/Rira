using Microsoft.EntityFrameworkCore;
using People.Application;
using People.Domain;

namespace People.Infrastructure;

internal sealed class SqlPersonRepository(PeopleDbContext db) : IPersonRepository
{
    public Task<Person?> FindAsync(long id, CancellationToken cancellationToken)
    {
        var query = from person in db.People
                    where person.Id == id
                    select person;

        return SqlExecution.RunAsync(query.SingleOrDefaultAsync, cancellationToken);
    }

    public void Add(Person person)
    {
        db.People.Add(person);
    }

    public void Remove(Person person)
    {
        db.People.Remove(person);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        // Mark the whole entity for update so a code-only edit also checks People's rowversion.
        foreach (var entry in db.ChangeTracker.Entries<Person>())
        {
            if (entry.Property(nameof(Person.NationalCode)).IsModified)
            {
                entry.State = EntityState.Modified;
            }
        }

        return SqlExecution.RunAsync(db.SaveChangesAsync, cancellationToken);
    }
}
