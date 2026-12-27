using Microsoft.Data.SqlClient;
using Xunit;

namespace People.Tests;

// Each class gets its own database. The supplied connection string selects the server only.
public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string LocalDb = @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;Encrypt=true;TrustServerCertificate=true";
    private static readonly string? ConfiguredServer = Environment.GetEnvironmentVariable("RIRA_TEST_SQLSERVER");
    private readonly string _name = $"RiraTests_{Guid.NewGuid():N}";
    private bool _created;

    internal static string? SkipReason
    {
        get
        {
            if (OperatingSystem.IsWindows() || !string.IsNullOrWhiteSpace(ConfiguredServer))
            {
                return null;
            }

            return "Set RIRA_TEST_SQLSERVER to run the SQL Server integration tests.";
        }
    }

    public string ConnectionString { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        if (SkipReason is not null)
            return;

        var server = string.IsNullOrWhiteSpace(ConfiguredServer) ? LocalDb : ConfiguredServer;
        var settings = new SqlConnectionStringBuilder(server);
        if (!string.IsNullOrEmpty(settings.AttachDBFilename))
            throw new InvalidOperationException("Integration tests cannot use attached database files.");

        settings.InitialCatalog = _name;
        settings.Pooling = false;
        ConnectionString = settings.ConnectionString;

        await ExecuteOnMasterAsync($"CREATE DATABASE [{_name}]");
        _created = true;
    }

    public async Task DisposeAsync()
    {
        if (_created)
            await ExecuteOnMasterAsync($"DROP DATABASE [{_name}]");
    }

    private async Task ExecuteOnMasterAsync(string sql)
    {
        var settings = new SqlConnectionStringBuilder(ConnectionString)
        {
            InitialCatalog = "master",
            CommandTimeout = 60
        };
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    internal async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        if (!_created || connection.Database != _name)
            throw new InvalidOperationException("Expected the isolated integration test database.");

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        Skip = SqlServerFixture.SkipReason;
    }
}

public sealed class SqlServerTheoryAttribute : TheoryAttribute
{
    public SqlServerTheoryAttribute()
    {
        Skip = SqlServerFixture.SkipReason;
    }
}
