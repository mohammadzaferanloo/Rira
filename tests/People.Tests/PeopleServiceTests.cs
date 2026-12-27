using System.Net;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using People.Application;
using People.Infrastructure;
using People.V1;
using Xunit;

namespace People.Tests;

public sealed class PeopleServiceTests(SqlServerFixture database) : IClassFixture<SqlServerFixture>, IAsyncLifetime
{
    private WebApplication _app = null!;
    private GrpcChannel _channel = null!;
    private PeopleService.PeopleServiceClient _client = null!;

    public async Task InitializeAsync()
    {
        await StartServerAsync(database.ConnectionString);
        await database.ExecuteAsync("DELETE FROM dbo.People");
    }

    private async Task StartServerAsync(string connectionString)
    {
        _app = Api.Program.BuildApp([
            "--urls", "http://127.0.0.1:0",
            "--ConnectionStrings:People", connectionString
        ]);
        await _app.StartAsync();
        _channel = GrpcChannel.ForAddress(_app.Urls.Single());
        _client = new PeopleService.PeopleServiceClient(_channel);
    }

    public Task DisposeAsync()
    {
        return StopServerAsync();
    }

    private async Task StopServerAsync()
    {
        _channel.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    [SqlServerFact]
    public async Task CreateGetUpdateDelete_RoundTripsNormalizedFields()
    {
        var request = NewPerson();
        request.FirstName = "  سارا ";
        request.LastName = "  احمدی  ";
        var created = await _client.CreateAsync(request);

        Assert.True(created.Id > 0);
        Assert.Equal("سارا", created.FirstName);
        Assert.Equal("احمدی", created.LastName);
        Assert.Equal("2000-02-29", created.BirthDate);
        var lookup = new GetPersonRequest { Id = created.Id };
        Assert.Equal(created, await _client.GetAsync(lookup));

        var updated = await _client.UpdateAsync(Replacement(created.Id));
        Assert.Equal(new Person
        {
            Id = created.Id,
            FirstName = "علی",
            LastName = "کریمی",
            BirthDate = "1995-07-01"
        }, updated);
        Assert.Equal(updated, await _client.GetAsync(lookup));

        await _client.DeleteAsync(new DeletePersonRequest { Id = created.Id });
        await AssertErrorAsync(StatusCode.NotFound, _client.GetAsync(lookup));
        Assert.Empty((await _client.ListAsync(new ListPeopleRequest())).People);
    }

    [SqlServerFact]
    public async Task List_ContinuesAfterDeletedCursorWithoutSkippingRows()
    {
        var first = await _client.CreateAsync(NewPerson());
        var second = await _client.CreateAsync(NewPerson());
        var third = await _client.CreateAsync(NewPerson());

        var page = await _client.ListAsync(new ListPeopleRequest { PageSize = 2 });
        Assert.Equal(new[] { first, second }, page.People);
        Assert.Equal(second.Id, page.NextAfterId);

        await _client.DeleteAsync(new DeletePersonRequest { Id = second.Id });
        var last = await _client.ListAsync(new ListPeopleRequest { PageSize = 2, AfterId = page.NextAfterId });
        Assert.Equal(third, Assert.Single(last.People));
        Assert.Equal(0, last.NextAfterId);
    }

    [SqlServerTheory]
    [InlineData(" ", "Doe", "2000-02-29")]
    [InlineData("Sam", "", "2000-02-29")]
    [InlineData("S\0am", "Doe", "2000-02-29")]
    [InlineData("Sam", "Doe", "2001-02-29")]
    [InlineData("Sam", "Doe", "2000-2-09")]
    [InlineData("Sam", "Doe", "2000-02-29\0")]
    [InlineData("Sam", "Doe", "9999-12-31")]
    public async Task InvalidCreate_WritesNothing(string first, string last, string date)
    {
        await AssertErrorAsync(StatusCode.InvalidArgument, _client.CreateAsync(new CreatePersonRequest
        {
            FirstName = first,
            LastName = last,
            BirthDate = date
        }));
        Assert.Empty((await _client.ListAsync(new ListPeopleRequest())).People);
    }

    [SqlServerFact]
    public async Task InvalidUpdate_LeavesOriginalRecordUnchanged()
    {
        var original = await _client.CreateAsync(NewPerson());
        var update = Replacement(original.Id);
        update.FirstName = new string('a', 101);
        await AssertErrorAsync(StatusCode.InvalidArgument, _client.UpdateAsync(update));
        Assert.Equal(original, await _client.GetAsync(new GetPersonRequest { Id = original.Id }));
    }

    [SqlServerTheory]
    [InlineData(-1, StatusCode.InvalidArgument)]
    [InlineData(0, StatusCode.InvalidArgument)]
    [InlineData(42, StatusCode.NotFound)]
    public async Task InvalidAndMissingIds_ReturnDistinctErrors(long id, StatusCode expected)
    {
        await AssertErrorAsync(expected, _client.GetAsync(new GetPersonRequest { Id = id }));
        await AssertErrorAsync(expected, _client.UpdateAsync(Replacement(id)));
        await AssertErrorAsync(expected, _client.DeleteAsync(new DeletePersonRequest { Id = id }));
    }

    [SqlServerTheory]
    [InlineData(-1, 0)]
    [InlineData(101, 0)]
    [InlineData(10, -1)]
    public async Task List_RejectsInvalidPagination(int size, long afterId)
    {
        await AssertErrorAsync(StatusCode.InvalidArgument,
            _client.ListAsync(new ListPeopleRequest { PageSize = size, AfterId = afterId }));
    }

    [SqlServerFact]
    public async Task ConcurrentCreates_WithIdenticalDetails_AssignIndependentIds()
    {
        using var first = _client.CreateAsync(NewPerson());
        using var second = _client.CreateAsync(NewPerson());
        var people = await Task.WhenAll(first.ResponseAsync, second.ResponseAsync);
        Assert.NotEqual(people[0].Id, people[1].Id);

        await _client.DeleteAsync(new DeletePersonRequest { Id = people[0].Id });
        var remaining = await _client.ListAsync(new ListPeopleRequest());
        Assert.Equal(people[1], Assert.Single(remaining.People));
    }

    [SqlServerFact]
    public async Task ReadModel_LeavesChangeTrackerEmpty()
    {
        var created = await _client.CreateAsync(NewPerson());
        await using var scope = _app.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IPeopleReader>();
        var db = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();

        var row = await reader.GetAsync(created.Id, CancellationToken.None);
        Assert.NotNull(row);
        Assert.Equal(created.Id, row.Id);
        Assert.Equal(created.FirstName, row.FirstName);
        Assert.Equal(created.LastName, row.LastName);
        Assert.Equal(new DateOnly(2000, 2, 29), row.BirthDate);
        Assert.Equal(row, Assert.Single(await reader.ListAsync(0, 20, CancellationToken.None)));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [SqlServerFact]
    public async Task StaleAggregate_CannotReplaceNewerCommittedChanges()
    {
        var created = await _client.CreateAsync(NewPerson());
        await using var scope = _app.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPersonRepository>();
        var stale = await repository.FindAsync(created.Id, CancellationToken.None);
        Assert.NotNull(stale);

        var latest = await _client.UpdateAsync(Replacement(created.Id));
        stale.Update("Old", "Name", new DateOnly(1990, 1, 1), new DateOnly(2020, 1, 1));

        Task SaveStaleChangesAsync()
        {
            return repository.SaveChangesAsync(CancellationToken.None);
        }

        await Assert.ThrowsAsync<ConcurrentChangeException>(SaveStaleChangesAsync);
        Assert.Equal(latest, await _client.GetAsync(new GetPersonRequest { Id = created.Id }));
    }

    [SqlServerFact]
    public async Task CreatedPerson_SurvivesServerRestart()
    {
        var created = await _client.CreateAsync(NewPerson());
        await StopServerAsync();
        await StartServerAsync(database.ConnectionString);
        Assert.Equal(created, await _client.GetAsync(new GetPersonRequest { Id = created.Id }));
    }

    [SqlServerFact]
    public async Task Controller_RoundTripsProtobufAndSharesRecordsWithGrpc()
    {
        using var http = CreateControllerClient();
        var person = await PostAsync(http, "Create", NewPerson().ToByteArray(), Person.Parser);
        Assert.True(person.Id > 0);
        var lookup = new GetPersonRequest { Id = person.Id };
        Assert.Equal(person, await _client.GetAsync(lookup));
        Assert.Equal(person, await PostAsync(http, "Get", lookup.ToByteArray(), Person.Parser));

        var update = Replacement(person.Id);
        var updated = await PostAsync(http, "Update", update.ToByteArray(), Person.Parser);
        Assert.Equal(update.LastName, updated.LastName);
        var page = await PostAsync(http, "List", [], ListPeopleResponse.Parser);
        Assert.Equal(updated, Assert.Single(page.People));

        var delete = new DeletePersonRequest { Id = person.Id };
        await PostAsync(http, "Delete", delete.ToByteArray(), Empty.Parser);
        await AssertErrorAsync(StatusCode.NotFound, _client.GetAsync(lookup));
        var missing = await PostAsync(http, "Get", lookup.ToByteArray(), RpcError.Parser, HttpStatusCode.NotFound);
        Assert.Equal("NotFound", missing.Code);
    }

    [SqlServerFact]
    public async Task Controller_RejectsMalformedProtobufAndInvalidFields()
    {
        using var http = CreateControllerClient();
        // Field 1 starts a varint that is missing its final byte.
        var malformed = await PostAsync(http, "List", [0x08, 0x80], RpcError.Parser, HttpStatusCode.BadRequest);
        Assert.Equal("InvalidArgument", malformed.Code);
        var request = NewPerson();
        request.FirstName = " ";
        var invalid = await PostAsync(http, "Create", request.ToByteArray(), RpcError.Parser, HttpStatusCode.BadRequest);
        Assert.Equal("InvalidArgument", invalid.Code);
        Assert.Empty((await _client.ListAsync(new ListPeopleRequest())).People);
    }

    [SqlServerFact]
    public async Task PeopleSchema_StoresOnlyTheFourPublicFieldsAndRowVersion()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();
        var columns = await db.Database.SqlQueryRaw<string>("""
            SELECT t.name + '.' + c.name AS [Value]
            FROM sys.tables AS t
            JOIN sys.columns AS c ON c.object_id = t.object_id
            WHERE t.schema_id = SCHEMA_ID('dbo') AND t.name <> '__EFMigrationsHistory'
            ORDER BY t.name, c.name
            """).ToListAsync();

        Assert.Equal(new[]
        {
            "People.BirthDate", "People.FirstName", "People.Id", "People.LastName", "People.RowVersion"
        }, columns);
    }

    [SqlServerFact]
    public async Task Controller_IgnoresRetiredProtobufFieldsWithoutEchoingThem()
    {
        using var http = CreateControllerClient();
        // Append a one-byte string at retired field 3 on create and field 4 on update.
        var create = NewPerson();
        byte[] createPayload = [.. create.ToByteArray(), 0x1A, 0x01, 0x58];
        var created = await PostAsync(http, "Create", createPayload, Person.Parser);
        Assert.Equal(new Person
        {
            Id = created.Id,
            FirstName = create.FirstName,
            LastName = create.LastName,
            BirthDate = create.BirthDate
        }, created);

        var update = Replacement(created.Id);
        byte[] updatePayload = [.. update.ToByteArray(), 0x22, 0x01, 0x59];
        var updated = await PostAsync(http, "Update", updatePayload, Person.Parser);
        var expected = new Person
        {
            Id = created.Id,
            FirstName = update.FirstName,
            LastName = update.LastName,
            BirthDate = update.BirthDate
        };
        Assert.Equal(expected, updated);
        Assert.Equal(expected, await _client.GetAsync(new GetPersonRequest { Id = created.Id }));
    }

    [SqlServerFact]
    public async Task Controller_RejectsJson()
    {
        using var http = CreateControllerClient();
        using var json = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        using var response = await http.PostAsync("List", json);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [SqlServerFact]
    public async Task LockedDatabase_ReportsUnavailableAndRecoversAfterUnlock()
    {
        await StopServerAsync();
        var shortTimeout = new SqlConnectionStringBuilder(database.ConnectionString) { CommandTimeout = 2 };
        await StartServerAsync(shortTimeout.ConnectionString);

        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using (var transaction = (SqlTransaction)await connection.BeginTransactionAsync())
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT COUNT_BIG(*) FROM dbo.People WITH (TABLOCKX, HOLDLOCK)";
            await command.ExecuteScalarAsync();

            await AssertErrorAsync(StatusCode.Unavailable, _client.CreateAsync(NewPerson()));
            using var http = CreateControllerClient();
            var busy = await PostAsync(http, "Create", NewPerson().ToByteArray(),
                RpcError.Parser, HttpStatusCode.ServiceUnavailable);
            Assert.Equal("Unavailable", busy.Code);
            await transaction.RollbackAsync();
        }

        Assert.Empty((await _client.ListAsync(new ListPeopleRequest())).People);
        var created = await _client.CreateAsync(NewPerson());
        Assert.True(created.Id > 0);
    }

    [SqlServerFact]
    public async Task UnexpectedDatabaseError_ReturnsOnlyGenericDetailAndTraceId()
    {
        await database.ExecuteAsync("EXEC sp_rename N'dbo.People', N'PeopleOffline'");
        try
        {
            var error = await AssertErrorAsync(StatusCode.Internal, _client.CreateAsync(NewPerson()));
            Assert.Equal("Unexpected server error.", error.Status.Detail);
            Assert.False(string.IsNullOrWhiteSpace(error.Trailers.GetValue("trace-id")));

            using var http = CreateControllerClient();
            var failure = await PostAsync(http, "Create", NewPerson().ToByteArray(),
                RpcError.Parser, HttpStatusCode.InternalServerError);
            Assert.Equal("Internal", failure.Code);
            Assert.Equal(error.Status.Detail, failure.Message);
            Assert.False(string.IsNullOrWhiteSpace(failure.TraceId));
        }
        finally
        {
            await database.ExecuteAsync("EXEC sp_rename N'dbo.PeopleOffline', N'People'");
        }
    }

    private HttpClient CreateControllerClient()
    {
        return new HttpClient
        {
            BaseAddress = new Uri(new Uri(_app.Urls.Single()), "/rpc/people/"),
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact
        };
    }

    private static async Task<T> PostAsync<T>(HttpClient http, string action, byte[] payload,
        MessageParser<T> parser, HttpStatusCode expected = HttpStatusCode.OK) where T : IMessage<T>
    {
        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new("application/protobuf");
        using var response = await http.PostAsync(action, content);
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/protobuf", response.Content.Headers.ContentType?.MediaType);
        return parser.ParseFrom(await response.Content.ReadAsByteArrayAsync());
    }

    private static CreatePersonRequest NewPerson()
    {
        return new CreatePersonRequest
        {
            FirstName = "سارا",
            LastName = "احمدی",
            BirthDate = "2000-02-29"
        };
    }

    private static UpdatePersonRequest Replacement(long id)
    {
        return new UpdatePersonRequest
        {
            Id = id,
            FirstName = "علی",
            LastName = "کریمی",
            BirthDate = "1995-07-01"
        };
    }

    private static async Task<RpcException> AssertErrorAsync<T>(StatusCode expected, AsyncUnaryCall<T> call)
    {
        Task ReadResponseAsync()
        {
            return call.ResponseAsync;
        }

        var error = await Assert.ThrowsAsync<RpcException>(ReadResponseAsync);
        Assert.Equal(expected, error.StatusCode);
        return error;
    }
}
