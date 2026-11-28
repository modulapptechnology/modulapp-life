using System.Reflection;
using Life.Support.Builders;
using Life.Support.Seed;
using Npgsql;

namespace Life.Support;

public sealed class TestDatabase(TestDatabaseOptions options)
{
    public string ConnectionString => options.ConnectionString;

    public async Task<bool> ExistsAsync()
    {
        await using var connection = new NpgsqlConnection(options.AdminConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT 1 FROM pg_database WHERE datname = @Name",
            connection);
        command.Parameters.AddWithValue("@Name", options.DatabaseName);

        return await command.ExecuteScalarAsync() is not null;
    }

    public async Task PrepareAsync()
    {
        if (!await ExistsAsync())
        {
            await CreateAsync();
        }

        await using var connection = new NpgsqlConnection(options.ConnectionString);
        await connection.OpenAsync();

        await ExecuteAsync(connection, """DROP TABLE IF EXISTS "Workspaces", "Users";""");
        await ExecuteAsync(connection, ReadSchema());

        foreach (var user in SeedData.Users)
        {
            await InsertAsync(connection, user);
        }

        foreach (var workspace in SeedData.Workspaces)
        {
            await InsertAsync(connection, workspace);
        }
    }

    public async Task PrepareEmptyAsync()
    {
        await CleanAsync();
        await CreateAsync();
    }

    public async Task CleanAsync()
    {
        await ExecuteAsync(
            options.AdminConnectionString,
            $"""DROP DATABASE IF EXISTS "{options.DatabaseName}" WITH (FORCE);""");

        // Las conexiones en reserva quedan rotas al eliminar la base: se descartan para no reutilizarlas.
        await using var connection = new NpgsqlConnection(options.ConnectionString);
        NpgsqlConnection.ClearPool(connection);
    }

    public static async Task InsertAsync(NpgsqlConnection connection, TestUser user)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO "Users" ("Id", "Email", "Name", "CreatedAt")
            VALUES (@Id, @Email, @Name, @CreatedAt)
            """,
            connection);
        command.Parameters.AddWithValue("@Id", user.Id);
        command.Parameters.AddWithValue("@Email", user.Email);
        command.Parameters.AddWithValue("@Name", user.Name);
        command.Parameters.AddWithValue("@CreatedAt", user.CreatedAt);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task InsertAsync(NpgsqlConnection connection, TestWorkspace workspace)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO "Workspaces" ("Id", "Name", "OwnerId", "CreatedAt")
            VALUES (@Id, @Name, @OwnerId, @CreatedAt)
            """,
            connection);
        command.Parameters.AddWithValue("@Id", workspace.Id);
        command.Parameters.AddWithValue("@Name", workspace.Name);
        command.Parameters.AddWithValue("@OwnerId", workspace.OwnerId);
        command.Parameters.AddWithValue("@CreatedAt", workspace.CreatedAt);
        await command.ExecuteNonQueryAsync();
    }

    private Task CreateAsync()
    {
        return ExecuteAsync(options.AdminConnectionString, $"""CREATE DATABASE "{options.DatabaseName}";""");
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await ExecuteAsync(connection, sql);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string ReadSchema()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Support.Schema.sql")
            ?? throw new InvalidOperationException("The Support.Schema.sql resource was not found.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
