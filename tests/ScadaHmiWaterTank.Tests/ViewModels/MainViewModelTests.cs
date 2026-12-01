using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;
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

    private MainViewModel CreateViewModel()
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

        return new MainViewModel(_settings, _dispatcher, tiles);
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
