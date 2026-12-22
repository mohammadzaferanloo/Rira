using Microsoft.Data.Sqlite;
using People.V1;

namespace People.Api;

internal sealed class PeopleStore(string connectionString)
{
    private const string Columns = "id, first_name, last_name, national_code, birth_date";

    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS people (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                first_name    TEXT NOT NULL,
                last_name     TEXT NOT NULL,
                national_code TEXT NOT NULL UNIQUE,
                birth_date    TEXT NOT NULL
            ) STRICT;
            """;
        command.ExecuteNonQuery();
    }

    public Person Create(Person person)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            INSERT INTO people (first_name, last_name, national_code, birth_date)
            VALUES ($first, $last, $code, $birth)
            RETURNING {Columns};
            """;
        BindFields(command, person);
        return ReadOne(command) ?? throw new InvalidOperationException("Insert returned no row.");
    }

    public Person? Get(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM people WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        return ReadOne(command);
    }

    public ListPeopleResponse List(long afterId, int pageSize)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM people WHERE id > $after ORDER BY id LIMIT $limit;";
        command.Parameters.AddWithValue("$after", afterId);
        command.Parameters.AddWithValue("$limit", pageSize + 1);

        var page = new ListPeopleResponse();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (page.People.Count == pageSize)
            {
                page.NextAfterId = page.People[^1].Id;
                break;
            }
            page.People.Add(ReadPerson(reader));
        }
        return page;
    }

    public Person? Update(Person person)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            UPDATE people
            SET first_name = $first, last_name = $last, national_code = $code, birth_date = $birth
            WHERE id = $id
            RETURNING {Columns};
            """;
        BindFields(command, person);
        command.Parameters.AddWithValue("$id", person.Id);
        return ReadOne(command);
    }

    public bool Delete(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM people WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void BindFields(SqliteCommand command, Person person)
    {
        command.Parameters.AddWithValue("$first", person.FirstName);
        command.Parameters.AddWithValue("$last", person.LastName);
        command.Parameters.AddWithValue("$code", person.NationalCode);
        command.Parameters.AddWithValue("$birth", person.BirthDate);
    }

    private static Person? ReadOne(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;

        var person = ReadPerson(reader);
        // Step RETURNING to completion so a failed commit surfaces before replying.
        if (reader.Read())
            throw new InvalidOperationException("Expected a single row.");
        return person;
    }

    private static Person ReadPerson(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        FirstName = reader.GetString(1),
        LastName = reader.GetString(2),
        NationalCode = reader.GetString(3),
        BirthDate = reader.GetString(4)
    };
}
