using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class MainViewModel : ObservableObject
    {
        private readonly ISettingsService _settingsService;
        private readonly IUiDispatcher _dispatcher;
        private readonly IReadOnlyList<BentoTileViewModel> _allTiles;
        private readonly ITankMonitoringService _monitoringService;
        private readonly IDataLoggingService _loggingService;
        private readonly IDatabaseInitializer _databaseInitializer;

        public MainViewModel(
            ISettingsService settingsService,
            IUiDispatcher dispatcher,
            IEnumerable<BentoTileViewModel> tiles,
            ITankMonitoringService monitoringService,
            IDataLoggingService loggingService,
            IDatabaseInitializer databaseInitializer)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(dispatcher);
            ArgumentNullException.ThrowIfNull(tiles);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(loggingService);
            ArgumentNullException.ThrowIfNull(databaseInitializer);

            _settingsService = settingsService;
            _dispatcher = dispatcher;
            _allTiles = tiles.ToList();
            _monitoringService = monitoringService;
            _loggingService = loggingService;
            _databaseInitializer = databaseInitializer;
            _monitoringService.ConnectionStateChanged += OnConnectionStateChanged;
            _loggingService.LoggingFailed += OnLoggingFailed;

            foreach (var tile in _allTiles)
            {
                Tiles.Add(tile);
            }
        }

        public string Title => "Simple Tank Level Monitoring & Control System";

        public ObservableCollection<BentoTileViewModel> Tiles { get; } = [];

        [ObservableProperty]
        private string _statusText = "Ready";

        [ObservableProperty]
        private bool _isConnected;

        public event EventHandler? SettingsRequested;

        public async Task InitializeAsync()
        {
            var databaseReady = true;
            string? databaseError = null;
            try
            {
                await _databaseInitializer.InitializeAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                databaseReady = false;
                databaseError = exception.Message;
            }

            var settings = _settingsService.Load();
            _dispatcher.Invoke(() => ApplyLayout(settings.BentoLayout));

            foreach (var trend in Tiles.OfType<TrendViewModel>())
            {
                await trend.InitializeAsync().ConfigureAwait(false);
            }

            await StartMonitoringAsync().ConfigureAwait(false);

            if (databaseReady)
            {
                await StartLoggingAsync().ConfigureAwait(false);
            }
            else
            {
                _dispatcher.Invoke(() => StatusText = $"Database unavailable: {databaseError}. {StatusText}");
            }
        }

        public async Task ApplySettingsAsync()
        {
            await _loggingService.StopAsync().ConfigureAwait(false);
            await _monitoringService.StopAsync().ConfigureAwait(false);

            var settings = _settingsService.Load();
            _dispatcher.Invoke(() => ApplyLayout(settings.BentoLayout));

            await StartMonitoringAsync().ConfigureAwait(false);
            await StartLoggingAsync().ConfigureAwait(false);
        }

        public async Task ShutdownAsync()
        {
            await _loggingService.StopAsync().ConfigureAwait(false);
            await _monitoringService.StopAsync().ConfigureAwait(false);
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

        private async Task StartMonitoringAsync()
        {
            try
            {
                await _monitoringService.StartAsync().ConfigureAwait(false);
                _dispatcher.Invoke(() =>
                {
                    IsConnected = _monitoringService.IsConnected;
                    StatusText = IsConnected ? "PLC connected." : "PLC disconnected.";
                });
            }
            catch (Exception exception)
            {
                _dispatcher.Invoke(() =>
                {
                    IsConnected = false;
                    StatusText = $"PLC disconnected: {exception.Message}";
                });
            }
        }

        private async Task StartLoggingAsync()
        {
            try
            {
                await _loggingService.StartAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _dispatcher.Invoke(() => StatusText = $"Logging unavailable: {exception.Message}");
            }
        }

        private void OnConnectionStateChanged(object? sender, bool connected)
        {
            _dispatcher.Invoke(() =>
            {
                IsConnected = connected;
                StatusText = connected ? "PLC connected." : "PLC disconnected.";
            });
        }

        private void OnLoggingFailed(object? sender, DataLoggingException exception)
        {
            _dispatcher.Invoke(() => StatusText = $"Logging failed: {exception.Message}");
        }
    }
}
