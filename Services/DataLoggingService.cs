using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Writes one six-field snapshot row every ten seconds on a background loop.
    /// Skips writes while the PLC connection is down.
    /// </summary>
    public sealed class DataLoggingService : IDataLoggingService, IAsyncDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private readonly ITankLogRepository _repository;
        private readonly TimeSpan _interval;
        private readonly TimeProvider _timeProvider;
        private readonly object _gate = new();

        private CancellationTokenSource? _cancellation;
        private Task? _loopTask;
        private bool _isRunning;

        public DataLoggingService(
            ITankMonitoringService monitoringService,
            ITankLogRepository repository)
            : this(monitoringService, repository, TimeSpan.FromSeconds(10), TimeProvider.System)
        {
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
            _interval = interval;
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

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                if (_isRunning)
                {
                    return Task.CompletedTask;
                }

                _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _isRunning = true;
                var token = _cancellation.Token;
                _loopTask = Task.Run(() => RunAsync(token), CancellationToken.None);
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

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        await Task.Delay(_interval, _timeProvider, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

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
