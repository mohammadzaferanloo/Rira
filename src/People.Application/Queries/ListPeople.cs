namespace People.Application.Queries;

public sealed record ListPeopleQuery(long AfterId, int PageSize);

public sealed class ListPeopleHandler(IPeopleReader reader)
{
    public async Task<PeoplePage> HandleAsync(ListPeopleQuery query, CancellationToken cancellationToken)
    {
        if (query.AfterId < 0)
            throw new InvalidRequestException("after_id cannot be negative.");
        if (query.PageSize is < 0 or > 100)
            throw new InvalidRequestException("page_size must be between 0 and 100.");

        int size = query.PageSize == 0 ? 20 : query.PageSize;
        var rows = await reader.ListAsync(query.AfterId, size + 1, cancellationToken);
        return rows.Count > size
            ? new PeoplePage(rows.Take(size).ToArray(), rows[size - 1].Id)
            : new PeoplePage(rows, 0);
    }
}
