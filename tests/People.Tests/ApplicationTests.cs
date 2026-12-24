using People.Application;
using People.Application.Commands;
using People.Application.Queries;
using People.Domain;
using Xunit;

namespace People.Tests;

public sealed class ApplicationTests
{
    [Fact]
    public async Task Create_UsesInjectedClockBeforeWriting()
    {
        var repository = new RecordingRepository();
        var handler = new CreatePersonHandler(repository, new FixedClock());
        var tomorrow = new CreatePersonCommand("Sara", "Ahmadi", "0123456789", new DateOnly(2000, 3, 1));

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            handler.HandleAsync(tomorrow, CancellationToken.None));
        Assert.Null(repository.Added);
        Assert.Equal(0, repository.Saves);

        var today = new CreatePersonCommand("Sara", "Ahmadi", "0123456789", new DateOnly(2000, 2, 29));
        var created = await handler.HandleAsync(today, CancellationToken.None);
        Assert.NotNull(repository.Added);
        Assert.Equal(today.BirthDate, created.BirthDate);
        Assert.Equal(created.BirthDate, repository.Added.BirthDate);
        Assert.Equal(1, repository.Saves);
    }

    [Theory]
    [InlineData(20, 0)]
    [InlineData(21, 90)]
    public async Task List_DefaultPageUsesOneLookaheadAndLastVisibleId(int available, long expectedCursor)
    {
        var reader = new PageReader(available);
        var handler = new ListPeopleHandler(reader);
        var page = await handler.HandleAsync(new ListPeopleQuery(50, 0), CancellationToken.None);

        Assert.Equal(21, reader.RequestedLimit);
        Assert.Equal(20, page.People.Count);
        Assert.Equal(52, page.People[0].Id);
        Assert.Equal(90, page.People[^1].Id);
        Assert.Equal(expectedCursor, page.NextAfterId);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2000, 2, 29, 23, 59, 59, TimeSpan.Zero);
    }

    private sealed class RecordingRepository : IPersonRepository
    {
        public Person? Added { get; private set; }
        public int Saves { get; private set; }

        public void Add(Person person) => Added = person;

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            Saves++;
            return Task.CompletedTask;
        }

        public Task<Person?> FindAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void Remove(Person person) => throw new NotSupportedException();
    }

    private sealed class PageReader(int available) : IPeopleReader
    {
        public int RequestedLimit { get; private set; }

        public Task<IReadOnlyList<PersonDto>> ListAsync(long afterId, int limit, CancellationToken cancellationToken)
        {
            RequestedLimit = limit;
            var rows = Enumerable.Range(1, Math.Min(available, limit))
                .Select(i => new PersonDto(afterId + 2 * i, "Sara", "Ahmadi", $"{i:D10}", new DateOnly(2000, 2, 29)))
                .ToArray();
            return Task.FromResult<IReadOnlyList<PersonDto>>(rows);
        }

        public Task<PersonDto?> GetAsync(long id, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
