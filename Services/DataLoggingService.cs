using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Writes one six-field snapshot row at the configured interval (10-60 seconds) on a background loop.
    /// Skips writes while the PLC connection is down.
    /// </summary>
    public sealed class DataLoggingService : IDataLoggingService, IAsyncDisposable
    {
        public const int MinIntervalSeconds = 10;
        public const int MaxIntervalSeconds = 60;

        private readonly ITankMonitoringService _monitoringService;
        private readonly ITankLogRepository _repository;
        private readonly ISettingsService? _settingsService;
        private readonly TimeSpan? _fixedInterval;
        private readonly TimeProvider _timeProvider;
        private readonly object _gate = new();

        private CancellationTokenSource? _cancellation;
        private Task? _loopTask;
        private bool _isRunning;

        public DataLoggingService(
            ITankMonitoringService monitoringService,
            ITankLogRepository repository,
            ISettingsService settingsService)
        {
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(repository);
            ArgumentNullException.ThrowIfNull(settingsService);

            _monitoringService = monitoringService;
            _repository = repository;
            _settingsService = settingsService;
            _timeProvider = TimeProvider.System;
        }

        internal DataLoggingService(
            ITankMonitoringService monitoringService,
            ITankLogRepository repository,
            TimeSpan interval,
            TimeProvider? timeProvider = null)
        {
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(repository);

            _monitoringService = monitoringService;
            _repository = repository;
            _fixedInterval = interval;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public bool IsRunning
        {
            get
            {
                lock (_gate)
                {
                    return _isRunning;
                }
            }
        }

        public event EventHandler<DataLoggingException>? LoggingFailed;

        public event EventHandler? LoggingSucceeded;

        internal static TimeSpan ResolveInterval(ISettingsService settingsService)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            var seconds = Math.Clamp(settingsService.Current.LoggingIntervalSeconds, MinIntervalSeconds, MaxIntervalSeconds);
            return TimeSpan.FromSeconds(seconds);
        }

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                if (_isRunning)
                {
                    return Task.CompletedTask;
                }

                var interval = _fixedInterval ?? ResolveInterval(_settingsService!);
                _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _isRunning = true;
                var token = _cancellation.Token;
                _loopTask = Task.Run(() => RunAsync(interval, token), CancellationToken.None);
            }

            return Task.CompletedTask;
        }

        public async Task StopAsync()
        {
            CancellationTokenSource? cancellation;
            Task? loopTask;

            lock (_gate)
            {
                cancellation = _cancellation;
                loopTask = _loopTask;
                _cancellation = null;
                _loopTask = null;
                _isRunning = false;
            }

            cancellation?.Cancel();

            if (loopTask is not null)
            {
                try
                {
                    await loopTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            cancellation?.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync().ConfigureAwait(false);
        }

        private async Task RunAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            using var timer = new PeriodicTimer(interval, _timeProvider);
            try
            {
                while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
                {
                    var snapshot = _monitoringService.CurrentSnapshot;
                    if (snapshot is null || !_monitoringService.IsConnected)
                    {
                        continue;
                    }

                    var entry = new TankLogEntry(
                        snapshot.Timestamp == default ? _timeProvider.GetUtcNow() : snapshot.Timestamp,
                        snapshot.TankLevel,
                        snapshot.FillCommand,
                        snapshot.DrainCommand,
                        snapshot.Alarm.TankFault,
                        snapshot.Alarm.AlarmActive);

                    try
                    {
                        await _repository.InsertAsync(entry, cancellationToken).ConfigureAwait(false);
                        LoggingSucceeded?.Invoke(this, EventArgs.Empty);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception exception)
                    {
                        var loggingException = exception as DataLoggingException
                            ?? new DataLoggingException("Failed to write tank history.", exception);
                        LoggingFailed?.Invoke(this, loggingException);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                lock (_gate)
                {
                    _isRunning = false;
                }
            }
        }
    }
}
