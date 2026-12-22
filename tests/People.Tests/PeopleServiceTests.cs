using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using People.V1;
using Xunit;

namespace People.Tests;

public sealed class PeopleServiceTests : IAsyncLifetime
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("people-tests-");
    private WebApplication _app = null!;
    private GrpcChannel _channel = null!;
    private PeopleService.PeopleServiceClient _client = null!;

    private string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(_directory.FullName, "people.db"),
        Pooling = false,
        DefaultTimeout = 1
    }.ToString();

    public async Task InitializeAsync()
    {
        _app = Api.Program.BuildApp([
            "--urls", "http://127.0.0.1:0",
            "--ConnectionStrings:People", ConnectionString
        ]);
        await _app.StartAsync();
        _channel = GrpcChannel.ForAddress(_app.Urls.Single());
        _client = new PeopleService.PeopleServiceClient(_channel);
    }

    private async Task StopServerAsync()
    {
        _channel.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    public async Task DisposeAsync()
    {
        await StopServerAsync();
        _directory.Delete(recursive: true);
    }

    [Fact]
    public async Task CreateGetUpdateDelete_RoundTripsNormalizedFields()
    {
        var request = NewPerson("۰۱۲۳۴۵۶۷۸۹");
        request.FirstName = "  سارا ";
        request.LastName = "  احمدی  ";
        var created = await _client.CreateAsync(request);

        Assert.True(created.Id > 0);
        Assert.Equal("سارا", created.FirstName);
        Assert.Equal("احمدی", created.LastName);
        Assert.Equal("0123456789", created.NationalCode);
        Assert.Equal("2000-02-29", created.BirthDate);
        var lookup = new GetPersonRequest { Id = created.Id };
        Assert.Equal(created, await _client.GetAsync(lookup));

        var updated = await _client.UpdateAsync(Replacement(created.Id, "٩٨٧٦٥٤٣٢١٠"));
        Assert.Equal(new Person
        {
            Id = created.Id,
            FirstName = "علی",
            LastName = "کریمی",
            NationalCode = "9876543210",
            BirthDate = "1995-07-01"
        }, updated);
        Assert.Equal(updated, await _client.GetAsync(lookup));

        await _client.DeleteAsync(new DeletePersonRequest { Id = created.Id });
        await AssertErrorAsync(StatusCode.NotFound, _client.GetAsync(lookup));
        Assert.Empty((await _client.ListAsync(new ListPeopleRequest())).People);
    }

    [Fact]
    public async Task List_ContinuesAfterDeletedCursorWithoutSkippingRows()
    {
        var first = await _client.CreateAsync(NewPerson("0000000001"));
        var second = await _client.CreateAsync(NewPerson("0000000002"));
        var third = await _client.CreateAsync(NewPerson("0000000003"));

        var page = await _client.ListAsync(new ListPeopleRequest { PageSize = 2 });
        Assert.Equal(new[] { first, second }, page.People);
        Assert.Equal(second.Id, page.NextAfterId);

        await _client.DeleteAsync(new DeletePersonRequest { Id = second.Id });
        var last = await _client.ListAsync(new ListPeopleRequest { PageSize = 2, AfterId = page.NextAfterId });
        Assert.Equal(third, Assert.Single(last.People));
        Assert.Equal(0, last.NextAfterId);
    }

    [Theory]
    [InlineData(" ", "Doe", "0123456789", "2000-02-29")]
    [InlineData("Sam", "", "0123456789", "2000-02-29")]
    [InlineData("S\0am", "Doe", "0123456789", "2000-02-29")]
    [InlineData("Sam", "Doe", "123456789", "2000-02-29")]
    [InlineData("Sam", "Doe", "012345678X", "2000-02-29")]
    [InlineData("Sam", "Doe", "0123456789", "2001-02-29")]
    [InlineData("Sam", "Doe", "0123456789", "2000-2-09")]
    [InlineData("Sam", "Doe", "0123456789", "2000-02-29\0")]
    [InlineData("Sam", "Doe", "0123456789", "9999-12-31")]
    public async Task InvalidCreate_WritesNothing(string first, string last, string code, string date)
    {
        await AssertErrorAsync(StatusCode.InvalidArgument, _client.CreateAsync(new CreatePersonRequest
        {
            FirstName = first,
            LastName = last,
            NationalCode = code,
            BirthDate = date
        }));
        Assert.Empty((await _client.ListAsync(new ListPeopleRequest())).People);
    }

    [Fact]
    public async Task InvalidUpdate_LeavesOriginalRecordUnchanged()
    {
        var original = await _client.CreateAsync(NewPerson());
        var update = Replacement(original.Id, "9876543210");
        update.FirstName = new string('a', 101);
        await AssertErrorAsync(StatusCode.InvalidArgument, _client.UpdateAsync(update));
        Assert.Equal(original, await _client.GetAsync(new GetPersonRequest { Id = original.Id }));
    }

    [Theory]
    [InlineData(-1, StatusCode.InvalidArgument)]
    [InlineData(0, StatusCode.InvalidArgument)]
    [InlineData(42, StatusCode.NotFound)]
    public async Task InvalidAndMissingIds_ReturnDistinctErrors(long id, StatusCode expected)
    {
        await AssertErrorAsync(expected, _client.GetAsync(new GetPersonRequest { Id = id }));
        await AssertErrorAsync(expected, _client.UpdateAsync(Replacement(id, "0123456789")));
        await AssertErrorAsync(expected, _client.DeleteAsync(new DeletePersonRequest { Id = id }));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(101, 0)]
    [InlineData(10, -1)]
    public async Task List_RejectsInvalidPagination(int size, long afterId)
    {
        await AssertErrorAsync(StatusCode.InvalidArgument,
            _client.ListAsync(new ListPeopleRequest { PageSize = size, AfterId = afterId }));
    }

    [Fact]
    public async Task DuplicateNationalCode_RejectsCreateAndUpdateWithoutChangingEitherPerson()
    {
        var first = await _client.CreateAsync(NewPerson("0123456789"));
        var second = await _client.CreateAsync(NewPerson("9876543210"));
        await AssertErrorAsync(StatusCode.AlreadyExists, _client.CreateAsync(NewPerson("۰۱۲۳۴۵۶۷۸۹")));
        await AssertErrorAsync(StatusCode.AlreadyExists, _client.UpdateAsync(Replacement(second.Id, "٠١٢٣٤٥٦٧٨٩")));
        Assert.Equal(new[] { first, second }, (await _client.ListAsync(new ListPeopleRequest())).People);
    }

    [Fact]
    public async Task ConcurrentCreates_WithSameNationalCode_InsertExactlyOnePerson()
    {
        async Task<StatusCode> TryCreateAsync()
        {
            try
            {
                await _client.CreateAsync(NewPerson());
                return StatusCode.OK;
            }
            catch (RpcException exception)
            {
                return exception.StatusCode;
            }
        }

        var results = await Task.WhenAll(TryCreateAsync(), TryCreateAsync());
        Assert.Contains(StatusCode.OK, results);
        Assert.Contains(StatusCode.AlreadyExists, results);
        Assert.Single((await _client.ListAsync(new ListPeopleRequest())).People);
    }

    [Fact]
    public async Task CreatedPerson_SurvivesServerRestart()
    {
        var created = await _client.CreateAsync(NewPerson());
        await StopServerAsync();
        await InitializeAsync();
        Assert.Equal(created, await _client.GetAsync(new GetPersonRequest { Id = created.Id }));
    }

    [Fact]
    public async Task LockedDatabase_ReportsUnavailableAndRecoversAfterUnlock()
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            await AssertErrorAsync(StatusCode.Unavailable, _client.CreateAsync(NewPerson()));
            transaction.Rollback();
        }

        Assert.Empty((await _client.ListAsync(new ListPeopleRequest())).People);
        var created = await _client.CreateAsync(NewPerson());
        Assert.True(created.Id > 0);
    }

    [Fact]
    public async Task UnexpectedDatabaseError_ReturnsOnlyGenericDetailAndTraceId()
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "ALTER TABLE people RENAME TO offline;";
        command.ExecuteNonQuery();

        var error = await AssertErrorAsync(StatusCode.Internal, _client.CreateAsync(NewPerson()));
        Assert.Equal("Unexpected server error.", error.Status.Detail);
        Assert.False(string.IsNullOrWhiteSpace(error.Trailers.GetValue("trace-id")));
    }

    private static CreatePersonRequest NewPerson(string code = "0123456789") => new()
    {
        FirstName = "سارا",
        LastName = "احمدی",
        NationalCode = code,
        BirthDate = "2000-02-29"
    };

    private static UpdatePersonRequest Replacement(long id, string code) => new()
    {
        Id = id,
        FirstName = "علی",
        LastName = "کریمی",
        NationalCode = code,
        BirthDate = "1995-07-01"
    };

    private static async Task<RpcException> AssertErrorAsync<T>(StatusCode expected, AsyncUnaryCall<T> call)
    {
        var error = await Assert.ThrowsAsync<RpcException>(() => call.ResponseAsync);
        Assert.Equal(expected, error.StatusCode);
        return error;
    }
}
