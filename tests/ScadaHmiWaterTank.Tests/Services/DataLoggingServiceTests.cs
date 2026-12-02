using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;
using ScadaHmiWaterTank.Tests.ViewModels;

namespace ScadaHmiWaterTank.Tests.Services;

public sealed class DataLoggingServiceTests
{
    [Fact]
    public async Task StartAsync_WhenConnected_WritesSixFieldRows()
    {
        var monitoring = new FakeTankMonitoringService();
        monitoring.SetConnected(true);
        var timestamp = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = timestamp,
            TankLevel = 42.5,
            FillCommand = 30,
            DrainCommand = 10,
            Alarm = new AlarmState { TankFault = true, AlarmActive = true }
        });
        var repository = new FakeTankLogRepository();
        await using var service = new DataLoggingService(
            monitoring,
            repository,
            TimeSpan.FromMilliseconds(20));

        await service.StartAsync();
        await repository.WaitForRowsAsync(2, TimeSpan.FromSeconds(5));
        await service.StopAsync();

        var row = Assert.IsType<TankLogEntry>(repository.Rows[0]);
        Assert.Equal(timestamp, row.Timestamp);
        Assert.Equal(42.5, row.TankLevel);
        Assert.Equal(30, row.FillCommand);
        Assert.Equal(10, row.DrainCommand);
        Assert.True(row.TankFault);
        Assert.True(row.AlarmActive);
    }

    [Fact]
    public async Task StartAsync_WhenDisconnected_SkipsWrites()
    {
        var monitoring = new FakeTankMonitoringService();
        monitoring.RaiseSnapshot(new TankSnapshot { TankLevel = 42 });
        var repository = new FakeTankLogRepository();
        await using var service = new DataLoggingService(
            monitoring,
            repository,
            TimeSpan.FromMilliseconds(20));

        await service.StartAsync();
        await Task.Delay(120);
        await service.StopAsync();

        Assert.Empty(repository.Rows);
    }

    [Fact]
    public async Task RepositoryFailure_RaisesLoggingFailedAndKeepsRunning()
    {
        var monitoring = new FakeTankMonitoringService();
        monitoring.SetConnected(true);
        monitoring.RaiseSnapshot(new TankSnapshot { TankLevel = 42 });
        var repository = new FakeTankLogRepository
        {
            Failure = new DatabaseOperationException("disk full")
        };
        await using var service = new DataLoggingService(
            monitoring,
            repository,
            TimeSpan.FromMilliseconds(20));
        var failed = new TaskCompletionSource<DataLoggingException>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        service.LoggingFailed += (_, exception) => failed.TrySetResult(exception);

        await service.StartAsync();
        var exception = await failed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("disk full", exception.InnerException?.Message);
        Assert.True(service.IsRunning);
        await service.StopAsync();
    }

    [Fact]
    public async Task StopAsync_StopsLoopAndClearsRunningState()
    {
        var monitoring = new FakeTankMonitoringService();
        monitoring.SetConnected(true);
        monitoring.RaiseSnapshot(new TankSnapshot { TankLevel = 42 });
        var repository = new FakeTankLogRepository();
        await using var service = new DataLoggingService(
            monitoring,
            repository,
            TimeSpan.FromMilliseconds(20));

        await service.StartAsync();
        Assert.True(service.IsRunning);

        await service.StopAsync();

        Assert.False(service.IsRunning);
    }

    [Fact]
    public async Task InsertSuccess_AfterFailure_RaisesLoggingSucceeded()
    {
        var monitoring = new FakeTankMonitoringService();
        monitoring.SetConnected(true);
        monitoring.RaiseSnapshot(new TankSnapshot { TankLevel = 42 });
        var repository = new FakeTankLogRepository
        {
            Failure = new DatabaseOperationException("busy")
        };
        await using var service = new DataLoggingService(
            monitoring,
            repository,
            TimeSpan.FromMilliseconds(20));

        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var succeeded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.LoggingFailed += (_, _) => failed.TrySetResult();
        service.LoggingSucceeded += (_, _) => succeeded.TrySetResult();

        await service.StartAsync();
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        repository.Failure = null;
        await succeeded.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await service.StopAsync();

        Assert.NotEmpty(repository.Rows);
    }

    [Fact]
    public void ResolveInterval_ClampsConfiguredLoggingInterval()
    {
        var settings = new FakeSettingsService
        {
            Current = new Settings { LoggingIntervalSeconds = 45 }
        };

        Assert.Equal(TimeSpan.FromSeconds(45), DataLoggingService.ResolveInterval(settings));

        settings.Current = new Settings { LoggingIntervalSeconds = 5 };
        Assert.Equal(TimeSpan.FromSeconds(10), DataLoggingService.ResolveInterval(settings));

        settings.Current = new Settings { LoggingIntervalSeconds = 120 };
        Assert.Equal(TimeSpan.FromSeconds(60), DataLoggingService.ResolveInterval(settings));
    }

    [Fact]
    public async Task PruneIfDueAsync_DeletesExpiredRowsOncePerDay()
    {
        var clock = new ScadaHmiWaterTank.Tests.Modbus.FakeTimeProvider();
        clock.Advance(TimeSpan.FromDays(30));
        var now = clock.GetUtcNow();

        var repository = new FakeTankLogRepository();
        repository.Rows.Add(new TankLogEntry(now.AddDays(-8), 10, 0, 0, false, false));
        repository.Rows.Add(new TankLogEntry(now.AddDays(-2), 20, 0, 0, false, false));

        var settings = new FakeSettingsService
        {
            Current = new Settings { LogRetentionDays = 7, DisableAutoLogDeletion = false }
        };
        await using var service = new DataLoggingService(
            new FakeTankMonitoringService(),
            repository,
            settings,
            clock);

        await service.PruneIfDueAsync(CancellationToken.None);
        Assert.Single(repository.Rows);
        Assert.Equal(20.0, repository.Rows[0].TankLevel);

        // Add another expired row 12 hours later: should NOT prune until 24h have elapsed
        clock.Advance(TimeSpan.FromHours(12));
        repository.Rows.Add(new TankLogEntry(clock.GetUtcNow().AddDays(-10), 5, 0, 0, false, false));
        await service.PruneIfDueAsync(CancellationToken.None);
        Assert.Equal(2, repository.Rows.Count);

        // Advance past 24 hours: daily prune runs and removes expired row
        clock.Advance(TimeSpan.FromHours(12));
        await service.PruneIfDueAsync(CancellationToken.None);
        Assert.Single(repository.Rows);
        Assert.Equal(20.0, repository.Rows[0].TankLevel);
    }

    [Fact]
    public async Task PruneIfDueAsync_WhenAutoDeletionDisabled_LeavesExpiredRowsIntact()
    {
        var clock = new ScadaHmiWaterTank.Tests.Modbus.FakeTimeProvider();
        clock.Advance(TimeSpan.FromDays(30));

        var repository = new FakeTankLogRepository();
        repository.Rows.Add(new TankLogEntry(clock.GetUtcNow().AddDays(-30), 10, 0, 0, false, false));

        var settings = new FakeSettingsService
        {
            Current = new Settings { LogRetentionDays = 7, DisableAutoLogDeletion = true }
        };
        await using var service = new DataLoggingService(
            new FakeTankMonitoringService(),
            repository,
            settings,
            clock);

        await service.PruneIfDueAsync(CancellationToken.None);

        Assert.Single(repository.Rows);
    }
}

internal sealed class FakeTankLogRepository : ITankLogRepository
{
    private readonly TaskCompletionSource _rowsAdded = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<TankLogEntry> Rows { get; } = [];

    public Exception? Failure { get; set; }

    public Exception? QueryFailure { get; set; }

    public Task InsertAsync(TankLogEntry entry, CancellationToken cancellationToken = default)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        lock (Rows)
        {
            Rows.Add(entry);
            if (Rows.Count >= 2)
            {
                _rowsAdded.TrySetResult();
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TankLogEntry>> QueryAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default)
    {
        if (QueryFailure is not null)
        {
            throw QueryFailure;
        }

        IReadOnlyList<TankLogEntry> result;
        lock (Rows)
        {
            result = Rows
                .Where(row => row.Timestamp >= from && row.Timestamp <= to)
                .OrderBy(row => row.Timestamp)
                .ToList();
        }

        return Task.FromResult(result);
    }

    public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        lock (Rows)
        {
            var removed = Rows.RemoveAll(row => row.Timestamp < cutoff);
            return Task.FromResult(removed);
        }
    }

    public async Task WaitForRowsAsync(int count, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            lock (Rows)
            {
                if (Rows.Count >= count)
                {
                    return;
                }
            }

            await Task.Delay(10);
        }

        throw new TimeoutException($"Expected {count} rows.");
    }
}
