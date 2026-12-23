using System.Diagnostics;
using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using People.V1;

namespace People.Api;

public sealed class PeopleOperations(PeopleStore store, ILogger<PeopleOperations> logger)
{
    public Person Create(CreatePersonRequest request)
    {
        var person = Validate(request.FirstName, request.LastName, request.NationalCode, request.BirthDate);
        return Query(() => store.Create(person));
    }

    public Person Get(GetPersonRequest request)
    {
        ValidateId(request.Id);
        return Query(() => store.Get(request.Id)) ?? throw Missing();
    }

    public ListPeopleResponse List(ListPeopleRequest request)
    {
        if (request.AfterId < 0)
            throw Invalid("after_id cannot be negative.");
        if (request.PageSize is < 0 or > 100)
            throw Invalid("page_size must be between 0 and 100.");

        var pageSize = request.PageSize == 0 ? 20 : request.PageSize;
        return Query(() => store.List(request.AfterId, pageSize));
    }

    public Person Update(UpdatePersonRequest request)
    {
        ValidateId(request.Id);
        var person = Validate(request.FirstName, request.LastName, request.NationalCode, request.BirthDate);
        person.Id = request.Id;
        return Query(() => store.Update(person)) ?? throw Missing();
    }

    public Empty Delete(DeletePersonRequest request)
    {
        ValidateId(request.Id);
        if (!Query(() => store.Delete(request.Id)))
            throw Missing();
        return new Empty();
    }

    private T Query<T>(Func<T> execute)
    {
        const int unique = 2067, busy = 5, locked = 6;
        try
        {
            return execute();
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == unique)
        {
            throw new RpcException(new Status(StatusCode.AlreadyExists, "national_code is already registered."));
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is busy or locked)
        {
            logger.LogWarning("Database temporarily busy");
            throw new RpcException(new Status(StatusCode.Unavailable, "Database temporarily busy."));
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
            logger.LogError("Database failure {Type}, trace {TraceId}, SQLite code {Code}",
                ex.GetType().Name, traceId, (ex as SqliteException)?.SqliteExtendedErrorCode);
            throw new RpcException(new Status(StatusCode.Internal, "Unexpected server error."),
                new Metadata { { "trace-id", traceId } });
        }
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
