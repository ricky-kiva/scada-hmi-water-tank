using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class MainViewModel : ObservableObject
    {
        private readonly ISettingsService _settingsService;
        private readonly IUiDispatcher _dispatcher;
        private readonly IReadOnlyList<BentoTileViewModel> _allTiles;

        public MainViewModel(
            ISettingsService settingsService,
            IUiDispatcher dispatcher,
            IEnumerable<BentoTileViewModel> tiles)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(dispatcher);
            ArgumentNullException.ThrowIfNull(tiles);

            _settingsService = settingsService;
            _dispatcher = dispatcher;
            _allTiles = tiles.ToList();

            foreach (var tile in _allTiles)
            {
                Tiles.Add(tile);
            }
        }

        public string Title => "Simple Tank Level Monitoring & Control System";

        public ObservableCollection<BentoTileViewModel> Tiles { get; } = [];

        [ObservableProperty]
        private string _statusText = "Ready";

        public event EventHandler? SettingsRequested;

        public Task InitializeAsync()
        {
            var settings = _settingsService.Load();
            _dispatcher.Invoke(() =>
            {
                ApplyLayout(settings.BentoLayout);
                StatusText = "Ready";
            });

            return Task.CompletedTask;
        }

        public Task ApplySettingsAsync()
        {
            _settingsService.Load();
            _dispatcher.Invoke(() => StatusText = "Settings saved.");
            return Task.CompletedTask;
        }

        public void ApplyLayout(IReadOnlyList<string> savedOrder)
        {
            ArgumentNullException.ThrowIfNull(savedOrder);

            var remaining = _allTiles.ToDictionary(tile => tile.Id, StringComparer.Ordinal);
            var ordered = new List<BentoTileViewModel>(_allTiles.Count);

            foreach (var id in savedOrder.Distinct(StringComparer.Ordinal))
            {
                if (remaining.Remove(id, out var tile))
                {
                    ordered.Add(tile);
                }
            }

            foreach (var tile in _allTiles)
            {
                if (remaining.ContainsKey(tile.Id))
                {
                    ordered.Add(tile);
                }
            }

            Tiles.Clear();
            foreach (var tile in ordered)
            {
                Tiles.Add(tile);
            }
        }

        public void MoveTile(string sourceId, string targetId)
        {
            var sourceIndex = IndexOf(sourceId);
            var targetIndex = IndexOf(targetId);

            if (sourceIndex < 0 || targetIndex < 0 || sourceIndex == targetIndex)
            {
                return;
            }

            Tiles.Move(sourceIndex, targetIndex);
            SaveLayout();
        }

        [RelayCommand]
        private void OpenSettings()
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        private int IndexOf(string id)
        {
            for (var index = 0; index < Tiles.Count; index++)
            {
                if (string.Equals(Tiles[index].Id, id, StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        private void SaveLayout()
        {
            var current = _settingsService.Current;
            _settingsService.Save(current with
            {
                BentoLayout = Tiles.Select(tile => tile.Id).ToArray()
            });
        }
    }
}
