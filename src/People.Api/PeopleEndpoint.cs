using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using People.V1;

namespace People.Api;

internal sealed class PeopleEndpoint(PeopleStore store) : PeopleService.PeopleServiceBase
{
    public override Task<Person> Create(CreatePersonRequest request, ServerCallContext context)
    {
        var person = Validate(request.FirstName, request.LastName, request.NationalCode, request.BirthDate);
        return Task.FromResult(store.Create(person));
    }

    public override Task<Person> Get(GetPersonRequest request, ServerCallContext context)
    {
        ValidateId(request.Id);
        return Task.FromResult(store.Get(request.Id) ?? throw Missing());
    }

    public override Task<ListPeopleResponse> List(ListPeopleRequest request, ServerCallContext context)
    {
        if (request.AfterId < 0)
            throw Invalid("after_id cannot be negative.");
        if (request.PageSize is < 0 or > 100)
            throw Invalid("page_size must be between 0 and 100.");

        var pageSize = request.PageSize == 0 ? 20 : request.PageSize;
        return Task.FromResult(store.List(request.AfterId, pageSize));
    }

    public override Task<Person> Update(UpdatePersonRequest request, ServerCallContext context)
    {
        ValidateId(request.Id);
        var person = Validate(request.FirstName, request.LastName, request.NationalCode, request.BirthDate);
        person.Id = request.Id;
        return Task.FromResult(store.Update(person) ?? throw Missing());
    }

    public override Task<Empty> Delete(DeletePersonRequest request, ServerCallContext context)
    {
        ValidateId(request.Id);
        if (!store.Delete(request.Id))
            throw Missing();
        return Task.FromResult(new Empty());
    }

    private static void ValidateId(long id)
    {
        if (id <= 0)
            throw Invalid("id must be positive.");
    }

    private static Person Validate(string firstName, string lastName, string nationalCode, string birthDate)
    {
        firstName = firstName.Trim();
        lastName = lastName.Trim();
        if (firstName.Length is < 1 or > 100 || firstName.Any(char.IsControl))
            throw Invalid("first_name must contain 1 to 100 characters without control characters.");
        if (lastName.Length is < 1 or > 100 || lastName.Any(char.IsControl))
            throw Invalid("last_name must contain 1 to 100 characters without control characters.");

        if (birthDate.Length != 10 || !DateOnly.TryParseExact(birthDate, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            || date > DateOnly.FromDateTime(DateTime.UtcNow))
            throw Invalid("birth_date must be a valid YYYY-MM-DD date no later than today (UTC).");

        return new Person
        {
            FirstName = firstName,
            LastName = lastName,
            NationalCode = NormalizeNationalCode(nationalCode.Trim()),
            BirthDate = birthDate
        };
    }

    private static string NormalizeNationalCode(string code)
    {
        const string message = "national_code must contain 10 digits.";
        if (code.Length != 10)
            throw Invalid(message);

        var digits = code.ToCharArray();
        for (var i = 0; i < digits.Length; i++)
        {
            digits[i] = digits[i] switch
            {
                >= '0' and <= '9' => digits[i],
                >= '۰' and <= '۹' => (char)('0' + digits[i] - '۰'),
                >= '٠' and <= '٩' => (char)('0' + digits[i] - '٠'),
                _ => throw Invalid(message)
            };
        }
        return new string(digits);
    }

    private static RpcException Invalid(string detail) => new(new Status(StatusCode.InvalidArgument, detail));
    private static RpcException Missing() => new(new Status(StatusCode.NotFound, "Person not found."));
}
