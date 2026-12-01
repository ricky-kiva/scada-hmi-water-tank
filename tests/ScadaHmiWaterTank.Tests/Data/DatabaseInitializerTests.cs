using System.IO;
using Microsoft.Data.Sqlite;
using ScadaHmiWaterTank.Data;

namespace ScadaHmiWaterTank.Tests.Data;

public sealed class DatabaseInitializerTests : IDisposable
{
    private readonly string _directory;
    private readonly string _databasePath;

    public DatabaseInitializerTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "ScadaHmiWaterTank.Tests", Guid.NewGuid().ToString("N"));
        _databasePath = Path.Combine(_directory, "tank.db");
    }

    [Fact]
    public async Task InitializeAsync_CreatesSchemaVersionAndSixFieldTankLogTable()
    {
        await new DatabaseInitializer(_databasePath).InitializeAsync();

        await using var connection = await OpenConnectionAsync();
        var tables = await QueryNamesAsync(connection, "SELECT name FROM sqlite_master WHERE type = 'table';");
        Assert.Contains("SchemaVersion", tables);
        Assert.Contains("TankLog", tables);

        var columns = await QueryNamesAsync(
            connection,
            "SELECT name FROM pragma_table_info('TankLog') ORDER BY cid;");

        Assert.Equal(
            ["Timestamp", "TankLevel", "FillCommand", "DrainCommand", "TankFault", "AlarmActive"],
            columns);
    }

    [Fact]
    public async Task InitializeAsync_RunTwice_DoesNotDuplicateSchemaOrVersion()
    {
        var initializer = new DatabaseInitializer(_databasePath);

        await initializer.InitializeAsync();
        await initializer.InitializeAsync();

        await using var connection = await OpenConnectionAsync();
        var versionCount = await ExecuteScalarAsync<long>(
            connection,
            "SELECT COUNT(*) FROM SchemaVersion;");
        var tankLogCount = await ExecuteScalarAsync<long>(
            connection,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'TankLog';");

        Assert.Equal(1, versionCount);
        Assert.Equal(1, tankLogCount);
    }

    private async Task<SqliteConnection> OpenConnectionAsync()
    {
        var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync();
        return connection;
    }

    private static async Task<List<string>> QueryNamesAsync(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        var names = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static async Task<T> ExecuteScalarAsync<T>(SqliteConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
