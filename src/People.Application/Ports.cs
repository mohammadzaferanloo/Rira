using People.Domain;

namespace People.Application;

public interface IPersonRepository
{
    Task<Person?> FindAsync(long id, CancellationToken cancellationToken);
    void Add(Person person);
    void Remove(Person person);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IPeopleReader
{
    Task<PersonDto?> GetAsync(long id, CancellationToken cancellationToken);
    Task<IReadOnlyList<PersonDto>> ListAsync(long afterId, int limit, CancellationToken cancellationToken);
}
