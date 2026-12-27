using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace People.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialPeople : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dbo");

            migrationBuilder.Sql("""
                CREATE TABLE [dbo].[People] (
                    [Id] bigint NOT NULL IDENTITY,
                    [FirstName] nvarchar(100) NOT NULL,
                    [LastName] nvarchar(100) NOT NULL,
                    [NationalCode] char(10) NOT NULL,
                    [BirthDate] date NOT NULL,
                    [RowVersion] rowversion NOT NULL,
                    CONSTRAINT [PK_People] PRIMARY KEY ([Id])
                );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_People_NationalCode",
                schema: "dbo",
                table: "People",
                column: "NationalCode",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "People",
                schema: "dbo");
        }
    }
}
