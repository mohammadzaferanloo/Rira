using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using People.Application;
using People.Application.Commands;
using People.Application.Queries;
using People.V1;

namespace People.Api;

// Both transports use the same mapping between the Protobuf contract and the use cases.
public sealed class PeopleRpc(CreatePersonHandler create, UpdatePersonHandler update,
    DeletePersonHandler delete, GetPersonHandler get, ListPeopleHandler list)
{
    public async Task<Person> CreateAsync(CreatePersonRequest request, CancellationToken token)
    {
        var command = new CreatePersonCommand(request.FirstName, request.LastName,
            request.NationalCode, ParseDate(request.BirthDate));
        return ToMessage(await create.HandleAsync(command, token));
    }

    public async Task<Person> UpdateAsync(UpdatePersonRequest request, CancellationToken token)
    {
        var command = new UpdatePersonCommand(request.Id, request.FirstName, request.LastName,
            request.NationalCode, ParseDate(request.BirthDate));
        return ToMessage(await update.HandleAsync(command, token));
    }

    public async Task<Empty> DeleteAsync(DeletePersonRequest request, CancellationToken token)
    {
        await delete.HandleAsync(new DeletePersonCommand(request.Id), token);
        return new Empty();
    }

    public async Task<Person> GetAsync(GetPersonRequest request, CancellationToken token)
    {
        var query = new GetPersonQuery(request.Id);
        return ToMessage(await get.HandleAsync(query, token));
    }

    public async Task<ListPeopleResponse> ListAsync(ListPeopleRequest request, CancellationToken token)
    {
        var page = await list.HandleAsync(new ListPeopleQuery(request.AfterId, request.PageSize), token);
        var response = new ListPeopleResponse { NextAfterId = page.NextAfterId };
        response.People.AddRange(page.People.Select(ToMessage));
        return response;
    }

    private static DateOnly ParseDate(string value)
    {
        if (value.Length != 10 || !DateOnly.TryParseExact(value, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new InvalidRequestException("birth_date must be a valid YYYY-MM-DD date.");
        return date;
    }

    private static Person ToMessage(PersonDto dto)
    {
        return new Person
        {
            Id = dto.Id,
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            NationalCode = dto.NationalCode,
            BirthDate = dto.BirthDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };
    }
}
