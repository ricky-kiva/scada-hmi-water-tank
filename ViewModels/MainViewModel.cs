using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class MainViewModel : ObservableObject, IDisposable
    {
        private readonly ISettingsService _settingsService;
        private readonly IUiDispatcher _dispatcher;
        private readonly IReadOnlyList<BentoTileViewModel> _allTiles;
        private readonly ITankMonitoringService _monitoringService;
        private readonly IDataLoggingService _loggingService;
        private readonly IDatabaseInitializer _databaseInitializer;
        private bool _databaseReady;
        private bool _disposed;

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
            _loggingService.LoggingSucceeded += OnLoggingSucceeded;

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

        [ObservableProperty]
        private bool _isLoggingActive;

        [ObservableProperty]
        private bool _hasStatusAlert;

        [ObservableProperty]
        private string _endpointSummary = "127.0.0.1:502 (250 ms)";

        public event EventHandler? SettingsRequested;

        public async Task InitializeAsync()
        {
            var settings = _settingsService.Load();
            _dispatcher.Invoke(() =>
            {
                ApplyLayout(settings.BentoLayout);
                UpdateEndpointSummary(settings);
            });

            var databaseError = await EnsureDatabaseInitializedAsync().ConfigureAwait(false);

            if (_databaseReady)
            {
                foreach (var trend in _allTiles.OfType<TrendViewModel>())
                {
                    await trend.InitializeAsync().ConfigureAwait(false);
                }
            }

            await StartMonitoringAsync().ConfigureAwait(false);

            if (_databaseReady)
            {
                await StartLoggingAsync().ConfigureAwait(false);
            }
            else
            {
                _dispatcher.Invoke(() =>
                {
                    IsLoggingActive = false;
                    HasStatusAlert = true;
                    StatusText = $"Database unavailable: {databaseError}. {StatusText}";
                });
            }
        }

        public async Task ApplySettingsAsync()
        {
            await _loggingService.StopAsync().ConfigureAwait(false);
            await _monitoringService.StopAsync().ConfigureAwait(false);
            _dispatcher.Invoke(() => IsLoggingActive = false);

            var settings = _settingsService.Load();
            _dispatcher.Invoke(() =>
            {
                ApplyLayout(settings.BentoLayout);
                UpdateEndpointSummary(settings);
            });

            var databaseError = await EnsureDatabaseInitializedAsync().ConfigureAwait(false);

            await StartMonitoringAsync().ConfigureAwait(false);

            if (_databaseReady)
            {
                await StartLoggingAsync().ConfigureAwait(false);
            }
            else
            {
                _dispatcher.Invoke(() =>
                {
                    HasStatusAlert = true;
                    StatusText = $"Database unavailable: {databaseError}. {StatusText}";
                });
            }
        }

        public async Task ShutdownAsync()
        {
            await _loggingService.StopAsync().ConfigureAwait(false);
            await _monitoringService.StopAsync().ConfigureAwait(false);
            _dispatcher.Invoke(() => IsLoggingActive = false);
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

        public void MoveTileByOffset(string tileId, int offset)
        {
            if (offset == 0)
            {
                return;
            }

            var sourceIndex = IndexOf(tileId);
            if (sourceIndex < 0)
            {
                return;
            }

            var targetIndex = Math.Clamp(sourceIndex + offset, 0, Tiles.Count - 1);
            if (targetIndex == sourceIndex)
            {
                return;
            }

            Tiles.Move(sourceIndex, targetIndex);
            SaveLayout();
        }

        public void ClearDragTargets()
        {
            foreach (var tile in Tiles)
            {
                tile.IsDragTarget = false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _monitoringService.ConnectionStateChanged -= OnConnectionStateChanged;
            _loggingService.LoggingFailed -= OnLoggingFailed;
            _loggingService.LoggingSucceeded -= OnLoggingSucceeded;
        }

        [RelayCommand]
        private void OpenSettings()
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        [RelayCommand]
        private void MoveTileLeft(BentoTileViewModel? tile)
        {
            if (tile is not null)
            {
                MoveTileByOffset(tile.Id, -1);
            }
        }

        [RelayCommand]
        private void MoveTileRight(BentoTileViewModel? tile)
        {
            if (tile is not null)
            {
                MoveTileByOffset(tile.Id, 1);
            }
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

        private void UpdateEndpointSummary(Settings settings)
        {
            EndpointSummary = $"{settings.ModbusIpAddress}:{settings.ModbusPort} ({settings.PollingIntervalMs} ms)";
        }

        private void SaveLayout()
        {
            var current = _settingsService.Current;
            _settingsService.Save(current with
            {
                BentoLayout = Tiles.Select(tile => tile.Id).ToArray()
            });
        }

        private async Task<string?> EnsureDatabaseInitializedAsync()
        {
            if (_databaseReady)
            {
                return null;
            }

            try
            {
                await _databaseInitializer.InitializeAsync().ConfigureAwait(false);
                _databaseReady = true;
                return null;
            }
            catch (Exception exception)
            {
                _databaseReady = false;
                return exception.Message;
            }
        }

        private async Task StartMonitoringAsync()
        {
            try
            {
                await _monitoringService.StartAsync().ConfigureAwait(false);
                _dispatcher.Invoke(() =>
                {
                    IsConnected = _monitoringService.IsConnected;
                    HasStatusAlert = !IsConnected;
                    StatusText = IsConnected ? "PLC connected." : "PLC disconnected.";
                });
            }
            catch (Exception exception)
            {
                _dispatcher.Invoke(() =>
                {
                    IsConnected = false;
                    HasStatusAlert = true;
                    StatusText = $"PLC disconnected: {exception.Message}";
                });
            }
        }

        private async Task StartLoggingAsync()
        {
            try
            {
                await _loggingService.StartAsync().ConfigureAwait(false);
                _dispatcher.Invoke(() => IsLoggingActive = _loggingService.IsRunning);
            }
            catch (Exception exception)
            {
                _dispatcher.Invoke(() =>
                {
                    IsLoggingActive = false;
                    HasStatusAlert = true;
                    StatusText = $"Logging unavailable: {exception.Message}";
                });
            }
        }

        private void OnConnectionStateChanged(object? sender, bool connected)
        {
            _dispatcher.Invoke(() =>
            {
                IsConnected = connected;
                HasStatusAlert = !connected;
                StatusText = connected ? "PLC connected." : "PLC disconnected.";
            });
        }

        private void OnLoggingFailed(object? sender, DataLoggingException exception)
        {
            _dispatcher.Invoke(() =>
            {
                HasStatusAlert = true;
                StatusText = $"Logging failed: {exception.Message}";
            });
        }

        private void OnLoggingSucceeded(object? sender, EventArgs e)
        {
            _dispatcher.Invoke(() =>
            {
                IsLoggingActive = _loggingService.IsRunning;
                if (IsConnected && StatusText.StartsWith("Logging failed:", StringComparison.Ordinal))
                {
                    HasStatusAlert = false;
                    StatusText = "PLC connected.";
                }
            });
        }
    }
}
