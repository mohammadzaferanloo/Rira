using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using People.Infrastructure;
using Xunit;

namespace People.Tests;

public sealed class NationalCodeMigrationTests(SqlServerFixture database) : IClassFixture<SqlServerFixture>
{
    [SqlServerFact]
    public async Task UpgradeAndDowngrade_PreserveExistingNationalCodes()
    {
        const string initial = "20261224095935_InitialPeople";
        var options = new DbContextOptionsBuilder<PeopleDbContext>()
            .UseSqlServer(database.ConnectionString).Options;
        await using var db = new PeopleDbContext(options);
        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(initial);
        await database.ExecuteAsync("""
            INSERT INTO dbo.People (FirstName, LastName, NationalCode, BirthDate)
            VALUES ('Sara', 'Ahmadi', '0012345678', '20000229'),
                   ('Ali', 'Karimi', '9876543210', '19950701');
            """);

        await migrator.MigrateAsync();
        var columns = await db.Database.SqlQueryRaw<string>(
            "SELECT name AS [Value] FROM sys.columns WHERE object_id = OBJECT_ID('dbo.People')").ToListAsync();
        Assert.DoesNotContain("NationalCode", columns);

        var code = await db.Database.SqlQueryRaw<string>("""
            SELECT c.NationalCode AS [Value] FROM dbo.PersonNationalCodes AS c
            JOIN dbo.People AS p ON p.Id = c.PersonId WHERE p.FirstName = 'Sara'
            """).SingleAsync();
        Assert.Equal("0012345678", code);

        await database.ExecuteAsync("DELETE FROM dbo.People WHERE FirstName = 'Ali'");
        Assert.Equal(code, await db.Database.SqlQueryRaw<string>(
            "SELECT NationalCode AS [Value] FROM dbo.PersonNationalCodes").SingleAsync());

        await migrator.MigrateAsync(initial);
        Assert.Equal(code, await db.Database.SqlQueryRaw<string>(
            "SELECT NationalCode AS [Value] FROM dbo.People").SingleAsync());
    }
}
