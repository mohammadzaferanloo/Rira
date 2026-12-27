using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace People.Infrastructure.Migrations;

public partial class MoveNationalCodeOutOfPeople : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE [dbo].[PersonNationalCodes] (
                [PersonId] bigint NOT NULL,
                [NationalCode] char(10) NOT NULL,
                CONSTRAINT [PK_PersonNationalCodes] PRIMARY KEY ([PersonId]),
                CONSTRAINT [FK_PersonNationalCodes_People_PersonId] FOREIGN KEY ([PersonId])
                    REFERENCES [dbo].[People] ([Id]) ON DELETE CASCADE
            );
            """);

        // Defer binding the old column in idempotent scripts that may run after it has been dropped.
        migrationBuilder.Sql("""
            EXEC(N'INSERT INTO [dbo].[PersonNationalCodes] ([PersonId], [NationalCode])
                   SELECT [Id], [NationalCode] FROM [dbo].[People] WITH (TABLOCKX, HOLDLOCK)');
            """);

        migrationBuilder.CreateIndex(
            name: "IX_PersonNationalCodes_NationalCode",
            schema: "dbo",
            table: "PersonNationalCodes",
            column: "NationalCode",
            unique: true);

        migrationBuilder.DropIndex(
            name: "IX_People_NationalCode",
            schema: "dbo",
            table: "People");

        migrationBuilder.DropColumn(
            name: "NationalCode",
            schema: "dbo",
            table: "People");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "NationalCode",
            schema: "dbo",
            table: "People",
            type: "char(10)",
            nullable: true);

        migrationBuilder.Sql("""
            EXEC(N'UPDATE p SET [NationalCode] = c.[NationalCode]
                   FROM [dbo].[People] AS p
                   JOIN [dbo].[PersonNationalCodes] AS c ON c.[PersonId] = p.[Id]');
            ALTER TABLE [dbo].[People] ALTER COLUMN [NationalCode] char(10) NOT NULL;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_People_NationalCode",
            schema: "dbo",
            table: "People",
            column: "NationalCode",
            unique: true);

        migrationBuilder.DropTable(name: "PersonNationalCodes", schema: "dbo");
    }
}
