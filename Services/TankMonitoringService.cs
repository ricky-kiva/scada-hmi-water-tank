using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Modbus;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Owns the live Modbus connection and forwards snapshots to dashboard consumers.
    /// </summary>
    internal sealed class TankMonitoringService : ITankMonitoringService, IAsyncDisposable
    {
        private readonly ISettingsService _settingsService;
        private readonly Func<ModbusConnectionOptions, IModbusCommunicationService> _modbusFactory;
        private readonly ModbusConnectionProvider _connectionProvider;
        private readonly SemaphoreSlim _gate = new(1, 1);

        private IModbusCommunicationService? _modbus;

        public TankMonitoringService(
            ISettingsService settingsService,
            Func<ModbusConnectionOptions, IModbusCommunicationService> modbusFactory,
            ModbusConnectionProvider connectionProvider)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            ArgumentNullException.ThrowIfNull(modbusFactory);
            ArgumentNullException.ThrowIfNull(connectionProvider);

            _settingsService = settingsService;
            _modbusFactory = modbusFactory;
            _connectionProvider = connectionProvider;
        }

        public TankSnapshot? CurrentSnapshot { get; private set; }

        public bool IsConnected { get; private set; }

        public event EventHandler<TankSnapshot>? SnapshotUpdated;

        public event EventHandler<bool>? ConnectionStateChanged;

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (_modbus is not null)
                {
                    return;
                }

                var options = ModbusConnectionOptions.FromSettings(_settingsService.Load());
                var modbus = _modbusFactory(options);
                modbus.SnapshotReceived += OnSnapshotReceived;
                modbus.ConnectionStateChanged += OnConnectionStateChanged;

                try
                {
                    await modbus.ConnectAsync(cancellationToken).ConfigureAwait(false);
                    await modbus.StartPollingAsync(cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    modbus.SnapshotReceived -= OnSnapshotReceived;
                    modbus.ConnectionStateChanged -= OnConnectionStateChanged;
                    await modbus.DisposeAsync().ConfigureAwait(false);
                    throw;
                }

                _modbus = modbus;
                _connectionProvider.Current = modbus;
                CurrentSnapshot = modbus.LatestSnapshot;
                IsConnected = modbus.IsConnected;
                ConnectionStateChanged?.Invoke(this, IsConnected);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task StopAsync()
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                var modbus = _modbus;
                if (modbus is null)
                {
                    return;
                }

                _modbus = null;
                modbus.SnapshotReceived -= OnSnapshotReceived;
                modbus.ConnectionStateChanged -= OnConnectionStateChanged;

                try
                {
                    await modbus.StopPollingAsync().ConfigureAwait(false);
                    await modbus.DisconnectAsync().ConfigureAwait(false);
                }
                finally
                {
                    await modbus.DisposeAsync().ConfigureAwait(false);
                    _connectionProvider.Current = null;
                    IsConnected = false;
                    ConnectionStateChanged?.Invoke(this, false);
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            await StopAsync().ConfigureAwait(false);
            _gate.Dispose();
        }

        private void OnSnapshotReceived(object? sender, TankSnapshot snapshot)
        {
            CurrentSnapshot = snapshot;
            SnapshotUpdated?.Invoke(this, snapshot);
        }

        private void OnConnectionStateChanged(object? sender, bool connected)
        {
            IsConnected = connected;
            ConnectionStateChanged?.Invoke(this, connected);
        }
    }
}
