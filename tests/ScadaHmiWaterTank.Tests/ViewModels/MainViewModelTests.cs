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

    private MainViewModel CreateViewModel(FakeTankMonitoringService? monitoring = null)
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
            monitoring ?? new FakeTankMonitoringService());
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
