using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;
using ScadaHmiWaterTank.Tests.Services;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Tests.ViewModels;

public sealed class MainViewModelTests
{
    private readonly FakeSettingsService _settings = new();
    private readonly ImmediateUiDispatcher _dispatcher = new();

    [Fact]
    public async Task InitializeAsync_WithoutSavedLayout_UsesDefaultTileOrder()
    {
        var viewModel = CreateViewModel();

        await viewModel.InitializeAsync();

        Assert.Equal(
            ["tank", "machine", "fill-drain", "threshold", "alarm", "trend"],
            viewModel.Tiles.Select(tile => tile.Id));
    }

    [Fact]
    public async Task InitializeAsync_AppliesSavedOrderAndDropsUnknownIds()
    {
        _settings.Current = new Settings
        {
            BentoLayout = ["trend", "missing", "tank"]
        };
        var viewModel = CreateViewModel();

        await viewModel.InitializeAsync();

        Assert.Equal(
            ["trend", "tank", "machine", "fill-drain", "threshold", "alarm"],
            viewModel.Tiles.Select(tile => tile.Id));
    }

    [Fact]
    public async Task InitializeAsync_IgnoresDuplicateSavedIds()
    {
        _settings.Current = new Settings
        {
            BentoLayout = ["trend", "trend", "tank"]
        };
        var viewModel = CreateViewModel();

        await viewModel.InitializeAsync();

        Assert.Equal(
            ["trend", "tank", "machine", "fill-drain", "threshold", "alarm"],
            viewModel.Tiles.Select(tile => tile.Id));
    }

    [Fact]
    public async Task MoveTile_ReordersAndPersistsLayout()
    {
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        viewModel.MoveTile("tank", "trend");

        Assert.Equal(
            ["machine", "fill-drain", "threshold", "alarm", "trend", "tank"],
            viewModel.Tiles.Select(tile => tile.Id));
        Assert.Equal(1, _settings.SaveCount);
        Assert.Equal(viewModel.Tiles.Select(tile => tile.Id), _settings.Current.BentoLayout);
    }

    [Fact]
    public async Task MoveTile_UnknownOrSameId_DoesNotSave()
    {
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        viewModel.MoveTile("tank", "missing");
        viewModel.MoveTile("tank", "tank");

        Assert.Equal(0, _settings.SaveCount);
    }

    [Fact]
    public void OpenSettingsCommand_RaisesSettingsRequested()
    {
        var viewModel = CreateViewModel();
        var raised = false;
        viewModel.SettingsRequested += (_, _) => raised = true;

        viewModel.OpenSettingsCommand.Execute(null);

        Assert.True(raised);
    }

    [Fact]
    public async Task InitializeAsync_StartsMonitoring()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = CreateViewModel(monitoring);

        await viewModel.InitializeAsync();

        Assert.Equal(1, monitoring.StartCount);
    }

    [Fact]
    public async Task InitializeAsync_WhenMonitoringFails_KeepsShellUsable()
    {
        var monitoring = new FakeTankMonitoringService
        {
            StartException = new InvalidOperationException("PLC offline")
        };
        var viewModel = CreateViewModel(monitoring);

        await viewModel.InitializeAsync();

        Assert.False(viewModel.IsConnected);
        Assert.Contains("PLC offline", viewModel.StatusText);
        Assert.Equal(6, viewModel.Tiles.Count);
    }

    [Fact]
    public async Task ApplySettingsAsync_StopsAndRestartsMonitoring()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = CreateViewModel(monitoring);
        await viewModel.InitializeAsync();

        await viewModel.ApplySettingsAsync();

        Assert.Equal(1, monitoring.StopCount);
        Assert.Equal(2, monitoring.StartCount);
    }

    [Fact]
    public async Task ConnectionEvent_UpdatesStatusAndState()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = CreateViewModel(monitoring);
        await viewModel.InitializeAsync();

        monitoring.RaiseConnection(false);

        Assert.False(viewModel.IsConnected);
        Assert.Contains("disconnected", viewModel.StatusText, StringComparison.OrdinalIgnoreCase);

        monitoring.RaiseConnection(true);

        Assert.True(viewModel.IsConnected);
        Assert.Contains("connected", viewModel.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InitializeAsync_InitializesDatabaseAndStartsLogging()
    {
        var logging = new FakeDataLoggingService();
        var database = new FakeDatabaseInitializer();
        var viewModel = CreateViewModel(logging: logging, database: database);

        await viewModel.InitializeAsync();

        Assert.Equal(1, database.InitializeCount);
        Assert.Equal(1, logging.StartCount);
        Assert.True(logging.IsRunning);
    }

    [Fact]
    public async Task InitializeAsync_WhenDatabaseFails_SkipsLoggingButStartsMonitoring()
    {
        var monitoring = new FakeTankMonitoringService();
        var logging = new FakeDataLoggingService();
        var database = new FakeDatabaseInitializer
        {
            Failure = new InvalidOperationException("database unavailable")
        };
        var viewModel = CreateViewModel(monitoring, logging, database);

        await viewModel.InitializeAsync();

        Assert.Equal(1, monitoring.StartCount);
        Assert.Equal(0, logging.StartCount);
        Assert.Contains("database unavailable", viewModel.StatusText);
    }

    [Fact]
    public async Task ShutdownAsync_StopsLoggingAndMonitoring()
    {
        var monitoring = new FakeTankMonitoringService();
        var logging = new FakeDataLoggingService();
        var viewModel = CreateViewModel(monitoring, logging);
        await viewModel.InitializeAsync();

        await viewModel.ShutdownAsync();

        Assert.Equal(1, logging.StopCount);
        Assert.Equal(1, monitoring.StopCount);
    }

    [Fact]
    public async Task LoggingFailure_UpdatesStatus()
    {
        var logging = new FakeDataLoggingService();
        var viewModel = CreateViewModel(logging: logging);
        await viewModel.InitializeAsync();

        logging.RaiseFailure(new DataLoggingException("disk full"));

        Assert.Contains("disk full", viewModel.StatusText);
    }

    [Fact]
    public async Task LoggingSucceeded_AfterFailure_ClearsStatusAlertWhenConnected()
    {
        var monitoring = new FakeTankMonitoringService();
        var logging = new FakeDataLoggingService();
        var viewModel = CreateViewModel(monitoring, logging);
        await viewModel.InitializeAsync();
        monitoring.RaiseConnection(true);

        logging.RaiseFailure(new DataLoggingException("busy"));
        Assert.True(viewModel.HasStatusAlert);

        logging.RaiseSucceeded();
        Assert.False(viewModel.HasStatusAlert);
        Assert.Equal("PLC connected.", viewModel.StatusText);
    }

    [Fact]
    public async Task ApplySettingsAsync_WhenDatabasePreviouslyFailed_RetriesInitializationBeforeLogging()
    {
        var database = new FakeDatabaseInitializer
        {
            Failure = new InvalidOperationException("locked")
        };
        var logging = new FakeDataLoggingService();
        var viewModel = CreateViewModel(logging: logging, database: database);
        await viewModel.InitializeAsync();
        Assert.Equal(0, logging.StartCount);

        database.Failure = null;
        await viewModel.ApplySettingsAsync();

        Assert.Equal(2, database.InitializeCount);
        Assert.Equal(1, logging.StartCount);
        Assert.True(viewModel.IsLoggingActive);
    }

    [Fact]
    public async Task MoveTileByOffset_MovesTileAndPersistsLayout()
    {
        var viewModel = CreateViewModel();
        await viewModel.InitializeAsync();

        viewModel.MoveTileByOffset("tank", 1);

        Assert.Equal(
            ["machine", "tank", "fill-drain", "threshold", "alarm", "trend"],
            viewModel.Tiles.Select(tile => tile.Id));
        Assert.Equal(1, _settings.SaveCount);
    }

    [Fact]
    public async Task InitializeAsync_ExposesEndpointSummary()
    {
        _settings.Current = new Settings
        {
            ModbusIpAddress = "10.10.1.5",
            ModbusPort = 1502,
            PollingIntervalMs = 300
        };
        var viewModel = CreateViewModel();

        await viewModel.InitializeAsync();

        Assert.Equal("10.10.1.5:1502 (300 ms)", viewModel.EndpointSummary);
    }

    [Fact]
    public void Dispose_UnsubscribesFromServiceEvents()
    {
        var monitoring = new FakeTankMonitoringService();
        var logging = new FakeDataLoggingService();
        var viewModel = CreateViewModel(monitoring, logging);

        viewModel.Dispose();
        monitoring.RaiseConnection(true);
        logging.RaiseFailure(new DataLoggingException("ignored"));

        Assert.False(viewModel.IsConnected);
        Assert.Equal("Ready", viewModel.StatusText);
    }

    private MainViewModel CreateViewModel(
        FakeTankMonitoringService? monitoring = null,
        FakeDataLoggingService? logging = null,
        FakeDatabaseInitializer? database = null)
    {
        var tiles = new BentoTileViewModel[]
        {
            new FakeTile("tank", 1),
            new FakeTile("machine", 1),
            new FakeTile("fill-drain", 1),
            new FakeTile("threshold", 1),
            new FakeTile("alarm", 1),
            new FakeTile("trend", 2)
        };

        return new MainViewModel(
            _settings,
            _dispatcher,
            tiles,
            monitoring ?? new FakeTankMonitoringService(),
            logging ?? new FakeDataLoggingService(),
            database ?? new FakeDatabaseInitializer());
    }

    private sealed class FakeTile(string id, int span) : BentoTileViewModel(id, id, span);
}

internal sealed class ImmediateUiDispatcher : IUiDispatcher
{
    public void Invoke(Action action)
    {
        action();
    }
}

internal sealed class FakeSettingsService : ISettingsService
{
    public Settings Current { get; set; } = new();

    public int SaveCount { get; private set; }

    public Settings Load()
    {
        return Current;
    }

    public void Save(Settings settings)
    {
        Current = settings;
        SaveCount++;
    }
}
