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
        repository.Rows.Add(new TankLogEntry(clock.GetUtcNow().AddMinutes(-4), 20, 0, 0, false, false));
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new TrendViewModel(
            repository,
            monitoring,
            new ImmediateUiDispatcher(),
            clock);
        await viewModel.InitializeAsync();

        clock.Advance(TimeSpan.FromMinutes(2));
        monitoring.RaiseSnapshot(new TankSnapshot { Timestamp = clock.GetUtcNow(), TankLevel = 40 });

        var remaining = Assert.Single(viewModel.Points);
        Assert.True(remaining.Timestamp >= clock.GetUtcNow().AddMinutes(-5));
        Assert.Equal(40, remaining.TankLevel);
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

    [Fact]
    public async Task InitializeAsync_BatchesHistoryLoadIntoSingleResetNotification()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var now = clock.GetUtcNow();
        var repository = new FakeTankLogRepository();
        for (var i = 1; i <= 5; i++)
        {
            repository.Rows.Add(new TankLogEntry(now.AddMinutes(-i), i * 10, 0, 0, false, false));
        }

        var viewModel = new TrendViewModel(
            repository,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            clock);

        var notifications = 0;
        viewModel.Points.CollectionChanged += (_, _) => notifications++;

        await viewModel.InitializeAsync();

        Assert.Equal(5, viewModel.Points.Count);
        Assert.Equal(1, notifications);
    }

    [Fact]
    public async Task InitializeAsync_AfterFailure_ClearsErrorMessage()
    {
        var repository = new FakeTankLogRepository
        {
            QueryFailure = new InvalidOperationException("locked")
        };
        var viewModel = new TrendViewModel(
            repository,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            new FakeTimeProvider());

        await viewModel.InitializeAsync();
        Assert.Equal("locked", viewModel.ErrorMessage);

        repository.QueryFailure = null;
        await viewModel.InitializeAsync();
        Assert.Equal(string.Empty, viewModel.ErrorMessage);
    }

    [Fact]
    public async Task Snapshot_UpdatesLatestLevelTextAndThreshold()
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

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = clock.GetUtcNow(),
            TankLevel = 64.2,
            AlarmThreshold = 85.0
        });

        Assert.Equal(85.0, viewModel.AlarmThreshold);
        Assert.Equal(
            string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.0} %", 64.2),
            viewModel.LatestLevelText);
        Assert.Equal("1 sample", viewModel.SampleCountText);
    }

    [Fact]
    public async Task InitializeAsync_WithSixtySecondLoggingIntervalHistory_LoadsAndAppendsLivePoints()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var now = clock.GetUtcNow();
        var repository = new FakeTankLogRepository();
        for (var minute = 4; minute >= 1; minute--)
        {
            repository.Rows.Add(new TankLogEntry(now.AddMinutes(-minute), 30 + minute * 5, 0, 0, false, false));
        }

        var monitoring = new FakeTankMonitoringService();
        var viewModel = new TrendViewModel(
            repository,
            monitoring,
            new ImmediateUiDispatcher(),
            clock);

        Assert.Equal("Tank Level Trend", viewModel.Title);
        await viewModel.InitializeAsync();
        Assert.Equal(4, viewModel.Points.Count);

        clock.Advance(TimeSpan.FromSeconds(2));
        monitoring.RaiseSnapshot(new TankSnapshot { Timestamp = clock.GetUtcNow(), TankLevel = 60.0 });

        Assert.Equal(5, viewModel.Points.Count);
        Assert.Equal(60.0, viewModel.Points[^1].TankLevel);
    }
}

public sealed class RateOfChangeTrendViewModelTests
{
    [Fact]
    public void Snapshot_AppendsSignedRateWithoutTouchingRepository()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new RateOfChangeTrendViewModel(monitoring, new ImmediateUiDispatcher(), clock);

        Assert.Equal("Rate of Change Trend", viewModel.Title);
        Assert.Equal(2, viewModel.Span);
        Assert.Equal("\uEC4A", viewModel.IconGlyph);

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = clock.GetUtcNow(),
            TankLevelRateOfChange = 1.8
        });
        clock.Advance(TimeSpan.FromSeconds(2));
        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = clock.GetUtcNow(),
            TankLevelRateOfChange = -2.4
        });

        Assert.Equal([1.8, -2.4], viewModel.Points.Select(point => point.TankLevel));
        Assert.Equal("2 samples", viewModel.SampleCountText);
        Assert.Contains("-2", viewModel.LatestRateText);
    }

    [Fact]
    public void Snapshot_TrimsRatePointsOlderThanFiveMinutesAndIgnoresNonFinite()
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(10));
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new RateOfChangeTrendViewModel(monitoring, new ImmediateUiDispatcher(), clock);

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = clock.GetUtcNow(),
            TankLevelRateOfChange = 3.0
        });
        clock.Advance(TimeSpan.FromMinutes(6));
        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = clock.GetUtcNow(),
            TankLevelRateOfChange = double.NaN
        });
        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = clock.GetUtcNow(),
            TankLevelRateOfChange = 0.5
        });

        var remaining = Assert.Single(viewModel.Points);
        Assert.Equal(0.5, remaining.TankLevel);
    }
}
