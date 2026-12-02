using System.IO;
using Microsoft.Data.Sqlite;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Tests.Data;

public sealed class TankLogRepositoryTests : IAsyncLifetime
{
    private readonly string _directory;
    private readonly string _databasePath;
    private TankLogRepository _repository = null!;

    public TankLogRepositoryTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "ScadaHmiWaterTank.Tests", Guid.NewGuid().ToString("N"));
        _databasePath = Path.Combine(_directory, "tank.db");
    }

    public async Task InitializeAsync()
    {
        await new DatabaseInitializer(_databasePath).InitializeAsync();
        _repository = new TankLogRepository(_databasePath);
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task InsertAsync_ThenQueryAsync_RoundTripsAllSixFields()
    {
        var timestamp = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var entry = new TankLogEntry(timestamp, 42.5, 30.0, 12.5, true, false);

        await _repository.InsertAsync(entry);
        var results = await _repository.QueryAsync(timestamp.AddMinutes(-1), timestamp.AddMinutes(1));

        var stored = Assert.Single(results);
        Assert.Equal(entry, stored);
    }

    [Fact]
    public async Task QueryAsync_FiltersByRangeAndOrdersAscending()
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        await _repository.InsertAsync(new TankLogEntry(start.AddSeconds(20), 20, 0, 0, false, false));
        await _repository.InsertAsync(new TankLogEntry(start.AddSeconds(10), 10, 0, 0, false, false));
        await _repository.InsertAsync(new TankLogEntry(start.AddSeconds(30), 30, 0, 0, true, true));

        var results = await _repository.QueryAsync(start.AddSeconds(5), start.AddSeconds(25));

        Assert.Equal(2, results.Count);
        Assert.Equal(start.AddSeconds(10), results[0].Timestamp);
        Assert.Equal(start.AddSeconds(20), results[1].Timestamp);
    }

    [Fact]
    public async Task InsertAsync_PersistsBooleanFlags()
    {
        var timestamp = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        await _repository.InsertAsync(new TankLogEntry(timestamp, 99.0, 100.0, 0.0, true, true));

        var stored = Assert.Single(
            await _repository.QueryAsync(timestamp.AddSeconds(-1), timestamp.AddSeconds(1)));

        Assert.True(stored.TankFault);
        Assert.True(stored.AlarmActive);
        Assert.Equal(100.0, stored.FillCommand);
        Assert.Equal(0.0, stored.DrainCommand);
    }

    [Fact]
    public async Task DeleteOlderThanAsync_RemovesOnlyExpiredRows()
    {
        var now = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        await _repository.InsertAsync(new TankLogEntry(now.AddDays(-8), 10, 0, 0, false, false));
        await _repository.InsertAsync(new TankLogEntry(now.AddDays(-7), 20, 0, 0, false, false));
        await _repository.InsertAsync(new TankLogEntry(now.AddDays(-2), 30, 0, 0, false, false));

        var deleted = await _repository.DeleteOlderThanAsync(now.AddDays(-7));
        var remaining = await _repository.QueryAsync(now.AddDays(-10), now);

        Assert.Equal(1, deleted);
        Assert.Equal([20.0, 30.0], remaining.Select(row => row.TankLevel));
    }
}
