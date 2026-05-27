using System.Text.RegularExpressions;
using CreateUsers.Models;
using DotNetEnv;
using Npgsql;

namespace CreateUsers.Managers;

public partial class PostgreSqlManager : IDatabaseManager, IAsyncDisposable
{
    public string Name => "PostgreSql";
    public string DumpName => Name;

    public string Host => Env.GetString("POSTGRES_HOST") ?? Utils.ExtractHostFromConnectionString(_postgreSqlConnectionString) ?? "";
    public string Port => Env.GetString("POSTGRES_PORT") ?? "5432";

    private readonly string _postgreSqlConnectionString = Env.GetString("POSTGRES_CONNECTION_STRING");
    private NpgsqlConnection _connection = null!;

    private readonly List<string> _dbNamesBlackList = ["template1", "postgres"];

    private readonly List<string> _dbUsersBlackList = ["postgres"];

    [GeneratedRegex("^[a-zA-Z0-9_]+$")]
    private static partial Regex PostgreSqlSafeNameRegex();

    public async Task<(bool, string)> CheckAccess()
    {
        if (string.IsNullOrWhiteSpace(_postgreSqlConnectionString))
            return (false, "Отсутствует строка подключения к PostgreSQL серверу");

        try
        {
            _connection = new NpgsqlConnection(_postgreSqlConnectionString);
            await _connection.OpenAsync();

            await using var command = _connection.CreateCommand();
            command.CommandText = "SELECT version()";
            await command.ExecuteScalarAsync();
        }
        catch (Exception e)
        {
            return (false, "Ошибка подключения к PostgreSQL серверу: " + e.Message);
        }

        return (true, "");
    }

    public async Task<IReadOnlyList<string>> GetUsers(string? prefix)
    {
        var users = new List<string>();

        await using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT usename FROM pg_catalog.pg_user WHERE (@prefix IS NULL OR usename LIKE '%' || @prefix || '%') ORDER BY usename";
        cmd.Parameters.AddWithValue("@prefix", (object?)prefix ?? DBNull.Value);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            users.Add(reader.GetString(0));
        }

        return users.Except(_dbUsersBlackList).ToList();
    }

    public async Task<bool> CreateUser(User user)
    {
        if (!PostgreSqlSafeNameRegex().IsMatch(user.Username))
            return false;
        var dbName = user.Username;
        var username = user.Username.ToLower();

        try
        {
            await using var cmd1 = _connection.CreateCommand();
            cmd1.CommandText = "CREATE USER \"" + username + $"\" WITH PASSWORD '{user.Password}'";
            cmd1.ExecuteNonQuery();

            await using var cmd2 = _connection.CreateCommand();
            cmd2.CommandText = "ALTER DATABASE \"" + dbName + "\" OWNER TO \"" + username + "\"";
            cmd2.ExecuteNonQuery();

            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return false;
        }
    }

    public async Task<bool> DeleteUser(string username)
    {
        try
        {
            await using var cmd2 = _connection.CreateCommand();
            cmd2.CommandText = "DROP USER IF EXISTS \"" + username + "\"";
            await cmd2.ExecuteNonQueryAsync();

            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return false;
        }
    }

    public async Task<IReadOnlyList<string>> GetDatabases(string? prefix)
    {
        var databases = new List<string>();

        await using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT datname FROM pg_catalog.pg_database WHERE (@prefix IS NULL OR datname LIKE '%' || @prefix || '%') ORDER BY datname";
        cmd.Parameters.AddWithValue("@prefix", (object?)prefix ?? DBNull.Value);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            databases.Add(reader.GetString(0));
        }

        return databases.Except(_dbNamesBlackList).ToList();
    }

    public async Task<bool> CreateDatabase(string name)
    {
        await using var cmd = _connection.CreateCommand();
        cmd.CommandText = "CREATE DATABASE \"" + name + "\"";
        await cmd.ExecuteNonQueryAsync();
        return true;
    }

    public async Task<bool> DeleteDatabase(string name)
    {
        await using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DROP DATABASE IF EXISTS \"" + name + "\"";
        await cmd.ExecuteNonQueryAsync();
        return true;
    }

    public string MakeConnectionString(User user)
    {
        return $"User ID={user.Username.ToLower()};Password={user.Password};Host={Host};Port={Port};Database={user.Username};Pooling=true;Min Pool Size=0;Max Pool Size=100;Connection Lifetime=0;\n";
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }
}