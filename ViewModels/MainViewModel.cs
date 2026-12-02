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
        private const string SimCommsWarningText = "PLC connected, but FactoryForge simulation link (SimCommsOk) is down.";

        private readonly ISettingsService _settingsService;
        private readonly IUiDispatcher _dispatcher;
        private readonly IReadOnlyList<BentoTileViewModel> _allTiles;
        private readonly ITankMonitoringService _monitoringService;
        private readonly IDataLoggingService _loggingService;
        private readonly IDatabaseInitializer _databaseInitializer;
        private readonly IThemeService _themeService;
        private readonly Action<string> _openExternalUrl;
        private readonly TimeProvider _timeProvider;
        private readonly object _retryGate = new();

        private CancellationTokenSource? _autoRetryCancellation;
        private Task? _autoRetryTask;
        private TaskCompletionSource? _autoRetryTickSignal;
        private bool _databaseReady;
        private bool _isRetryingConnection;
        private bool _disposed;

        public MainViewModel(
            ISettingsService settingsService,
            IUiDispatcher dispatcher,
            IEnumerable<BentoTileViewModel> tiles,
            ITankMonitoringService monitoringService,
            IDataLoggingService loggingService,
            IDatabaseInitializer databaseInitializer,
            IThemeService themeService,
            Action<string> openExternalUrl,
            TimeProvider? timeProvider = null)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(dispatcher);
            ArgumentNullException.ThrowIfNull(tiles);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(loggingService);
            ArgumentNullException.ThrowIfNull(databaseInitializer);
            ArgumentNullException.ThrowIfNull(themeService);
            ArgumentNullException.ThrowIfNull(openExternalUrl);

            _settingsService = settingsService;
            _dispatcher = dispatcher;
            _allTiles = tiles.ToList();
            _monitoringService = monitoringService;
            _loggingService = loggingService;
            _databaseInitializer = databaseInitializer;
            _themeService = themeService;
            _openExternalUrl = openExternalUrl;
            _timeProvider = timeProvider ?? TimeProvider.System;

            _monitoringService.ConnectionStateChanged += OnConnectionStateChanged;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;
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

        [ObservableProperty]
        private string _loggingSummary = "Logging 10s";

        [ObservableProperty]
        private bool _isDarkTheme;

        public event EventHandler? SettingsRequested;

        public async Task InitializeAsync()
        {
            var settings = _settingsService.Load();
            _dispatcher.Invoke(() =>
            {
                ApplyLayout(settings.BentoLayout);
                UpdateSettingSummaries(settings);
                var effectiveDark = settings.IsDarkTheme ?? _themeService.IsSystemDarkTheme();
                IsDarkTheme = effectiveDark;
                _themeService.ApplyTheme(effectiveDark);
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

            EnsureAutoRetryState();
        }

        public async Task ApplySettingsAsync()
        {
            await StopAutoRetryAsync().ConfigureAwait(false);
            await _loggingService.StopAsync().ConfigureAwait(false);
            await _monitoringService.StopAsync().ConfigureAwait(false);
            _dispatcher.Invoke(() => IsLoggingActive = false);

            var settings = _settingsService.Load();
            _dispatcher.Invoke(() =>
            {
                ApplyLayout(settings.BentoLayout);
                UpdateSettingSummaries(settings);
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

            EnsureAutoRetryState();
        }

        public async Task ShutdownAsync()
        {
            await StopAutoRetryAsync().ConfigureAwait(false);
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
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
            _loggingService.LoggingFailed -= OnLoggingFailed;
            _loggingService.LoggingSucceeded -= OnLoggingSucceeded;

            lock (_retryGate)
            {
                _autoRetryCancellation?.Cancel();
                _autoRetryCancellation?.Dispose();
                _autoRetryCancellation = null;
                _autoRetryTask = null;
            }
        }

        internal async Task WaitForAutoRetryTickForTestAsync(Action advanceClock)
        {
            var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_retryGate)
            {
                _autoRetryTickSignal = signal;
            }

            advanceClock();
            await signal.Task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }

        [RelayCommand]
        private void OpenSettings()
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }

        [RelayCommand]
        private async Task RetryConnectionAsync()
        {
            if (_monitoringService.IsConnected || IsConnected)
            {
                return;
            }

            await TryReconnectCoreAsync().ConfigureAwait(false);
        }

        [RelayCommand]
        private void ToggleTheme()
        {
            var nextDark = !IsDarkTheme;
            IsDarkTheme = nextDark;
            _themeService.ApplyTheme(nextDark);

            var current = _settingsService.Current;
            _settingsService.Save(current with { IsDarkTheme = nextDark });
        }

        [RelayCommand]
        private void OpenExternalUrl(string? url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _openExternalUrl(uri.AbsoluteUri);
        }

        private async Task TryReconnectCoreAsync()
        {
            lock (_retryGate)
            {
                if (_isRetryingConnection)
                {
                    return;
                }

                _isRetryingConnection = true;
            }

            try
            {
                _dispatcher.Invoke(() =>
                {
                    HasStatusAlert = true;
                    StatusText = "Reconnecting to PLC...";
                });

                await StartMonitoringAsync().ConfigureAwait(false);
                if (_monitoringService.IsConnected && _databaseReady && !_loggingService.IsRunning)
                {
                    await StartLoggingAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                lock (_retryGate)
                {
                    _isRetryingConnection = false;
                }

                EnsureAutoRetryState();
            }
        }

        private void EnsureAutoRetryState()
        {
            if (_disposed)
            {
                return;
            }

            var settings = _settingsService.Current;
            var shouldRun = !_monitoringService.IsConnected
                && settings.AutoRetryEnabled
                && settings.AutoRetryIntervalMinutes > 0;

            if (!shouldRun)
            {
                lock (_retryGate)
                {
                    _autoRetryCancellation?.Cancel();
                    _autoRetryCancellation = null;
                    _autoRetryTask = null;
                }

                return;
            }

            var interval = TimeSpan.FromMinutes(
                Math.Clamp(
                    settings.AutoRetryIntervalMinutes,
                    SettingsViewModel.MinAutoRetryMinutes,
                    SettingsViewModel.MaxAutoRetryMinutes));

            lock (_retryGate)
            {
                if (_autoRetryTask is { IsCompleted: false })
                {
                    return;
                }

                _autoRetryCancellation?.Dispose();
                var cancellation = new CancellationTokenSource();
                var timer = new PeriodicTimer(interval, _timeProvider);
                _autoRetryCancellation = cancellation;
                _autoRetryTask = Task.Run(() => RunAutoRetryLoopAsync(timer, cancellation.Token));
            }
        }

        private async Task RunAutoRetryLoopAsync(PeriodicTimer timer, CancellationToken cancellationToken)
        {
            using (timer)
            try
            {
                while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (!_monitoringService.IsConnected)
                    {
                        await TryReconnectCoreAsync().ConfigureAwait(false);
                    }

                    SignalAutoRetryTick();

                    if (_monitoringService.IsConnected)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void SignalAutoRetryTick()
        {
            TaskCompletionSource? signal;
            lock (_retryGate)
            {
                signal = _autoRetryTickSignal;
                _autoRetryTickSignal = null;
            }

            signal?.TrySetResult();
        }

        private async Task StopAutoRetryAsync()
        {
            CancellationTokenSource? cancellation;
            Task? retryTask;

            lock (_retryGate)
            {
                cancellation = _autoRetryCancellation;
                retryTask = _autoRetryTask;
                _autoRetryCancellation = null;
                _autoRetryTask = null;
            }

            cancellation?.Cancel();
            if (retryTask is not null)
            {
                try
                {
                    await retryTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            cancellation?.Dispose();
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

        private void UpdateSettingSummaries(Settings settings)
        {
            EndpointSummary = $"{settings.ModbusIpAddress}:{settings.ModbusPort} ({settings.PollingIntervalMs} ms)";
            LoggingSummary = $"Logging {Math.Clamp(settings.LoggingIntervalSeconds, DataLoggingService.MinIntervalSeconds, DataLoggingService.MaxIntervalSeconds)}s";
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
                    if (IsConnected && _monitoringService.CurrentSnapshot is { SimCommsOk: false })
                    {
                        HasStatusAlert = true;
                        StatusText = SimCommsWarningText;
                    }
                    else
                    {
                        HasStatusAlert = !IsConnected;
                        StatusText = IsConnected ? "PLC connected." : "PLC disconnected.";
                    }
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
                if (connected && _monitoringService.CurrentSnapshot is { SimCommsOk: false })
                {
                    HasStatusAlert = true;
                    StatusText = SimCommsWarningText;
                }
                else
                {
                    HasStatusAlert = !connected;
                    StatusText = connected ? "PLC connected." : "PLC disconnected.";
                }
            });

            EnsureAutoRetryState();
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() =>
            {
                if (!IsConnected)
                {
                    return;
                }

                if (!snapshot.SimCommsOk)
                {
                    if (!HasStatusAlert || StatusText == "PLC connected.")
                    {
                        HasStatusAlert = true;
                        StatusText = SimCommsWarningText;
                    }
                }
                else if (StatusText == SimCommsWarningText)
                {
                    HasStatusAlert = false;
                    StatusText = "PLC connected.";
                }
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
