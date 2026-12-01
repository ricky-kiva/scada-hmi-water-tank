using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Tests.Modbus;
using ScadaHmiWaterTank.Tests.Services;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Tests.ViewModels;

public sealed class TrendViewModelTests
{
    [Fact]
    public async Task InitializeAsync_LoadsRecentHistory()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var now = clock.GetUtcNow();
        var repository = new FakeTankLogRepository();
        repository.Rows.Add(new TankLogEntry(now.AddMinutes(-5), 20, 0, 0, false, false));
        repository.Rows.Add(new TankLogEntry(now.AddMinutes(-1), 30, 0, 0, false, false));
        var viewModel = new TrendViewModel(
            repository,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            clock);

        await viewModel.InitializeAsync();

        Assert.Equal(2, viewModel.Points.Count);
        Assert.Equal(30, viewModel.Points[^1].TankLevel);
    }

    [Fact]
    public async Task Snapshot_AppendsLivePoint()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new TrendViewModel(
            new FakeTankLogRepository(),
            monitoring,
            new ImmediateUiDispatcher(),
            clock);
        await viewModel.InitializeAsync();

        monitoring.RaiseSnapshot(new TankSnapshot { Timestamp = clock.GetUtcNow(), TankLevel = 55 });

        var point = Assert.Single(viewModel.Points);
        Assert.Equal(55, point.TankLevel);
    }

    [Fact]
    public async Task Snapshot_ThrottlesUpdatesWithinOneSecond()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new TrendViewModel(
            new FakeTankLogRepository(),
            monitoring,
            new ImmediateUiDispatcher(),
            clock);
        await viewModel.InitializeAsync();

        monitoring.RaiseSnapshot(new TankSnapshot { Timestamp = clock.GetUtcNow(), TankLevel = 10 });
        clock.Advance(TimeSpan.FromMilliseconds(500));
        monitoring.RaiseSnapshot(new TankSnapshot { Timestamp = clock.GetUtcNow(), TankLevel = 11 });
        clock.Advance(TimeSpan.FromMilliseconds(600));
        monitoring.RaiseSnapshot(new TankSnapshot { Timestamp = clock.GetUtcNow(), TankLevel = 12 });

        Assert.Equal([10.0, 12.0], viewModel.Points.Select(point => point.TankLevel));
    }

    [Fact]
    public async Task Snapshot_TrimsPointsOlderThanWindow()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var repository = new FakeTankLogRepository();
        repository.Rows.Add(new TankLogEntry(clock.GetUtcNow().AddMinutes(-9), 20, 0, 0, false, false));
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new TrendViewModel(
            repository,
            monitoring,
            new ImmediateUiDispatcher(),
            clock);
        await viewModel.InitializeAsync();

        clock.Advance(TimeSpan.FromMinutes(2));
        monitoring.RaiseSnapshot(new TankSnapshot { Timestamp = clock.GetUtcNow(), TankLevel = 40 });

        Assert.All(viewModel.Points, point => Assert.True(point.Timestamp >= clock.GetUtcNow().AddMinutes(-10)));
        Assert.Equal(40, viewModel.Points[^1].TankLevel);
    }

    [Fact]
    public async Task InitializeAsync_WhenQueryFails_SetsErrorMessage()
    {
        var repository = new FakeTankLogRepository
        {
            QueryFailure = new InvalidOperationException("database unavailable")
        };
        var viewModel = new TrendViewModel(
            repository,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            new FakeTimeProvider());

        await viewModel.InitializeAsync();

        Assert.Contains("database unavailable", viewModel.ErrorMessage);
    }
}
