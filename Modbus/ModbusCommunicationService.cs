using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.Modbus
{
    /// <summary>
    /// Contract-driven Modbus TCP client. Owns transport lifecycle, polling, and failure detection.
    /// </summary>
    public sealed class ModbusCommunicationService : IModbusCommunicationService
    {
        private readonly ModbusConnectionOptions _options;
        private readonly Func<IModbusClientTransport> _transportFactory;
        private readonly TimeProvider _timeProvider;
        private readonly object _sync = new();
        private readonly SemaphoreSlim _requestLock = new(1, 1);

        private TankSnapshot? _latestSnapshot;
        private IModbusClientTransport? _transport;
        private CancellationTokenSource? _pollingCancellation;
        private Task? _pollingTask;
        private bool _isConnected;
        private MachineState? _lastMachineState;
        private ushort? _lastHeartbeat;
        private long _lastHeartbeatTimestamp;
        private double _alarmThreshold = ModbusRegisterMap.DefaultAlarmThreshold;
        private double _fillCommand;
        private double _drainCommand;

        public ModbusCommunicationService(ModbusConnectionOptions options)
            : this(options, () => new NModbusTcpTransport(options))
        {
        }

        internal ModbusCommunicationService(
            ModbusConnectionOptions options,
            Func<IModbusClientTransport> transportFactory,
            TimeProvider? timeProvider = null)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(transportFactory);

            _options = options;
            _transportFactory = transportFactory;
            _timeProvider = timeProvider ?? TimeProvider.System;
        }

        public bool IsConnected
        {
            get
            {
                lock (_sync)
                {
                    return _isConnected;
                }
            }
        }

        public TankSnapshot? LatestSnapshot => Volatile.Read(ref _latestSnapshot);

        public event EventHandler<TankSnapshot>? SnapshotReceived;

        public event EventHandler<bool>? ConnectionStateChanged;

        public async Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            await DisconnectAsync(cancellationToken).ConfigureAwait(false);

            var transport = _transportFactory();

            try
            {
                using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                connectTimeout.CancelAfter(_options.RequestTimeoutMs);

                try
                {
                    await transport.ConnectAsync(connectTimeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new ModbusCommunicationException(
                        $"Connecting to {_options.Host}:{_options.Port} exceeded the {_options.RequestTimeoutMs} ms timeout.");
                }

                lock (_sync)
                {
                    _transport = transport;
                }

                var (snapshot, holdingRegisters) = await ReadConnectStateAsync(cancellationToken)
                    .ConfigureAwait(false);

                var threshold = ModbusRegisterConverter.DecodeFloat32(holdingRegisters.AsSpan(4, 2));
                var fillCommand = ModbusRegisterConverter.DecodeFloat32(holdingRegisters.AsSpan(0, 2));
                var drainCommand = ModbusRegisterConverter.DecodeFloat32(holdingRegisters.AsSpan(2, 2));
                SetFillCommand(fillCommand);
                SetDrainCommand(drainCommand);

                if (threshold == 0.0)
                {
                    SetAlarmThreshold(ModbusRegisterMap.DefaultAlarmThreshold);
                    await WriteRegistersCoreAsync(
                            ModbusRegisterMap.AlarmThresholdAddress,
                            ModbusRegisterConverter.EncodePercent(GetAlarmThreshold()),
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                else
                {
                    SetAlarmThreshold(threshold);
                }

                snapshot = snapshot with
                {
                    AlarmThreshold = GetAlarmThreshold(),
                    FillCommand = fillCommand,
                    DrainCommand = drainCommand
                };
                snapshot = await NormalizeMachineCommandAsync(snapshot, isConnectSync: true, cancellationToken)
                    .ConfigureAwait(false);

                lock (_sync)
                {
                    _isConnected = true;
                    _lastHeartbeat = snapshot.PlcHeartbeat;
                    _lastHeartbeatTimestamp = _timeProvider.GetTimestamp();
                }

                Publish(snapshot);
                ConnectionStateChanged?.Invoke(this, true);
            }
            catch (Exception exception)
            {
                await CleanupTransportAsync(transport).ConfigureAwait(false);

                if (exception is ModbusCommunicationException or OperationCanceledException)
                {
                    throw;
                }

                throw new ModbusCommunicationException("Failed to connect to the PLC.", exception);
            }
        }

        public async Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            await StopPollingAsync().ConfigureAwait(false);
            await MarkDisconnectedAsync().ConfigureAwait(false);
        }

        public async Task<TankSnapshot> ReadSnapshotAsync(CancellationToken cancellationToken = default)
        {
            EnsureConnected();

            try
            {
                var snapshot = await ReadPollStateAsync(cancellationToken).ConfigureAwait(false);
                EnsureHeartbeatHealthy(snapshot);
                snapshot = await NormalizeMachineCommandAsync(snapshot, isConnectSync: false, cancellationToken)
                    .ConfigureAwait(false);
                Publish(snapshot);
                return snapshot;
            }
            catch (ModbusCommunicationException)
            {
                await MarkDisconnectedAsync().ConfigureAwait(false);
                throw;
            }
        }

        public async Task WriteFillCommandAsync(
            double percent,
            CancellationToken cancellationToken = default)
        {
            var clamped = ModbusRegisterConverter.ClampPercent(percent);
            var values = ModbusRegisterConverter.EncodeFloat32(clamped);
            await WriteCheckedAsync(
                    (transport, token) => transport.WriteMultipleRegistersAsync(
                        ModbusRegisterMap.FillCommandAddress,
                        values,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            SetFillCommand(clamped);
        }

        public async Task WriteDrainCommandAsync(
            double percent,
            CancellationToken cancellationToken = default)
        {
            var clamped = ModbusRegisterConverter.ClampPercent(percent);
            var values = ModbusRegisterConverter.EncodeFloat32(clamped);
            await WriteCheckedAsync(
                    (transport, token) => transport.WriteMultipleRegistersAsync(
                        ModbusRegisterMap.DrainCommandAddress,
                        values,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            SetDrainCommand(clamped);
        }

        public async Task WriteAlarmThresholdAsync(
            double percent,
            CancellationToken cancellationToken = default)
        {
            var clamped = ModbusRegisterConverter.ClampPercent(percent);
            var values = ModbusRegisterConverter.EncodeFloat32(clamped);
            await WriteCheckedAsync(
                    (transport, token) => transport.WriteMultipleRegistersAsync(
                        ModbusRegisterMap.AlarmThresholdAddress,
                        values,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            SetAlarmThreshold(clamped);
        }

        public async Task WriteMachineCommandAsync(
            bool run,
            CancellationToken cancellationToken = default)
        {
            await WriteCheckedAsync(
                    (transport, token) => transport.WriteSingleCoilAsync(
                        ModbusRegisterMap.MachineCommandAddress,
                        run,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public Task StartPollingAsync(CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                if (_pollingTask is { IsCompleted: false })
                {
                    return Task.CompletedTask;
                }

                _pollingCancellation?.Dispose();
                var pollingCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _pollingCancellation = pollingCancellation;
                var token = pollingCancellation.Token;
                _pollingTask = Task.Run(() => PollLoopAsync(token), CancellationToken.None);
            }

            return Task.CompletedTask;
        }

        public async Task StopPollingAsync()
        {
            CancellationTokenSource? pollingCancellation;
            Task? pollingTask;

            lock (_sync)
            {
                pollingCancellation = _pollingCancellation;
                pollingTask = _pollingTask;
                _pollingCancellation = null;
                _pollingTask = null;
            }

            pollingCancellation?.Cancel();

            if (pollingTask is not null)
            {
                try
                {
                    await pollingTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            pollingCancellation?.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            await DisconnectAsync().ConfigureAwait(false);
        }

        private async Task PollLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var snapshot = await ReadPollStateAsync(cancellationToken).ConfigureAwait(false);
                    EnsureHeartbeatHealthy(snapshot);
                    snapshot = await NormalizeMachineCommandAsync(snapshot, isConnectSync: false, cancellationToken)
                        .ConfigureAwait(false);
                    Publish(snapshot);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (ModbusCommunicationException)
                {
                    await MarkDisconnectedAsync().ConfigureAwait(false);
                    break;
                }
                catch (Exception)
                {
                    await MarkDisconnectedAsync().ConfigureAwait(false);
                    break;
                }

                try
                {
                    await Task.Delay(
                            TimeSpan.FromMilliseconds(_options.PollingIntervalMs),
                            _timeProvider,
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private async Task<(TankSnapshot Snapshot, ushort[] HoldingRegisters)> ReadConnectStateAsync(
            CancellationToken cancellationToken)
        {
            var inputs = await ExecuteAsync(
                    (transport, token) => transport.ReadDiscreteInputsAsync(
                        ModbusRegisterMap.DiscreteInputStart,
                        ModbusRegisterMap.DiscreteInputCount,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            var inputRegisters = await ExecuteAsync(
                    (transport, token) => transport.ReadInputRegistersAsync(
                        ModbusRegisterMap.InputRegisterStart,
                        ModbusRegisterMap.InputRegisterCount,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            var coils = await ExecuteAsync(
                    (transport, token) => transport.ReadCoilsAsync(
                        ModbusRegisterMap.CoilStart,
                        ModbusRegisterMap.CoilCount,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            var holdingRegisters = await ExecuteAsync(
                    (transport, token) => transport.ReadHoldingRegistersAsync(
                        ModbusRegisterMap.HoldingRegisterStart,
                        ModbusRegisterMap.HoldingRegisterCount,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            return (BuildSnapshot(inputs, inputRegisters, coils), holdingRegisters);
        }

        private async Task<TankSnapshot> ReadPollStateAsync(CancellationToken cancellationToken)
        {
            var inputs = await ExecuteAsync(
                    (transport, token) => transport.ReadDiscreteInputsAsync(
                        ModbusRegisterMap.DiscreteInputStart,
                        ModbusRegisterMap.DiscreteInputCount,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            var inputRegisters = await ExecuteAsync(
                    (transport, token) => transport.ReadInputRegistersAsync(
                        ModbusRegisterMap.InputRegisterStart,
                        ModbusRegisterMap.InputRegisterCount,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            var coils = await ExecuteAsync(
                    (transport, token) => transport.ReadCoilsAsync(
                        ModbusRegisterMap.CoilStart,
                        ModbusRegisterMap.CoilCount,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);

            return BuildSnapshot(inputs, inputRegisters, coils);
        }

        private TankSnapshot BuildSnapshot(
            bool[] inputs,
            ushort[] inputRegisters,
            bool[] coils)
        {
            if (inputs.Length != ModbusRegisterMap.DiscreteInputCount
                || inputRegisters.Length != ModbusRegisterMap.InputRegisterCount
                || coils.Length != ModbusRegisterMap.CoilCount)
            {
                throw new ModbusCommunicationException("The PLC returned an unexpected batch read length.");
            }

            return new TankSnapshot
            {
                Timestamp = _timeProvider.GetUtcNow(),
                TankLevel = ModbusRegisterConverter.DecodeFloat32(inputRegisters.AsSpan(0, 2)),
                TankLevelRateOfChange = ModbusRegisterConverter.DecodeFloat32(inputRegisters.AsSpan(2, 2)),
                ActualFillOutput = ModbusRegisterConverter.DecodeFloat32(inputRegisters.AsSpan(4, 2)),
                ActualDrainOutput = ModbusRegisterConverter.DecodeFloat32(inputRegisters.AsSpan(6, 2)),
                FillCommand = GetFillCommand(),
                DrainCommand = GetDrainCommand(),
                AlarmThreshold = GetAlarmThreshold(),
                MachineState = MapMachineState(inputRegisters[8]),
                Alarm = new AlarmState
                {
                    TankFault = inputs[0],
                    HighLevelAlarm = inputs[1],
                    AlarmActive = inputs[2],
                    Code = (AlarmCode)inputRegisters[9]
                },
                PlcHeartbeat = inputRegisters[10],
                SimCommsOk = inputs[3],
                MachineCommand = coils[0]
            };
        }

        private double GetAlarmThreshold()
        {
            lock (_sync)
            {
                return _alarmThreshold;
            }
        }

        private void SetAlarmThreshold(double value)
        {
            lock (_sync)
            {
                _alarmThreshold = value;
            }
        }

        private double GetFillCommand()
        {
            lock (_sync)
            {
                return _fillCommand;
            }
        }

        private void SetFillCommand(double value)
        {
            lock (_sync)
            {
                _fillCommand = value;
            }
        }

        private double GetDrainCommand()
        {
            lock (_sync)
            {
                return _drainCommand;
            }
        }

        private void SetDrainCommand(double value)
        {
            lock (_sync)
            {
                _drainCommand = value;
            }
        }

        private void EnsureHeartbeatHealthy(TankSnapshot snapshot)
        {
            var now = _timeProvider.GetTimestamp();

            lock (_sync)
            {
                if (_lastHeartbeat != snapshot.PlcHeartbeat)
                {
                    _lastHeartbeat = snapshot.PlcHeartbeat;
                    _lastHeartbeatTimestamp = now;
                    return;
                }

                var elapsed = _timeProvider.GetElapsedTime(_lastHeartbeatTimestamp, now);
                if (elapsed > TimeSpan.FromMilliseconds(_options.HeartbeatTimeoutMs))
                {
                    throw new ModbusCommunicationException(
                        $"PLC heartbeat has not changed for more than {_options.HeartbeatTimeoutMs} ms.");
                }
            }
        }

        private async Task<TankSnapshot> NormalizeMachineCommandAsync(
            TankSnapshot snapshot,
            bool isConnectSync,
            CancellationToken cancellationToken)
        {
            MachineState? previousState;
            lock (_sync)
            {
                previousState = _lastMachineState;
                _lastMachineState = snapshot.MachineState;
            }

            var shouldResetCoil = snapshot.MachineCommand
                && ((isConnectSync && snapshot.MachineState != MachineState.Running)
                    || snapshot.MachineState == MachineState.Fault
                    || (previousState == MachineState.Fault && snapshot.MachineState == MachineState.Stopped));

            if (!shouldResetCoil)
            {
                return snapshot;
            }

            await WriteCoilCoreAsync(
                    ModbusRegisterMap.MachineCommandAddress,
                    false,
                    cancellationToken)
                .ConfigureAwait(false);

            return snapshot with { MachineCommand = false };
        }

        private async Task WriteCheckedAsync(
            Func<IModbusClientTransport, CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            EnsureConnected();

            try
            {
                await ExecuteVoidAsync(operation, cancellationToken).ConfigureAwait(false);
            }
            catch (ModbusCommunicationException)
            {
                await MarkDisconnectedAsync().ConfigureAwait(false);
                throw;
            }
        }

        private async Task WriteRegistersCoreAsync(
            ushort startAddress,
            ushort[] values,
            CancellationToken cancellationToken)
        {
            await ExecuteVoidAsync(
                    (transport, token) => transport.WriteMultipleRegistersAsync(
                        startAddress,
                        values,
                        token),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task WriteCoilCoreAsync(
            ushort address,
            bool value,
            CancellationToken cancellationToken)
        {
            await ExecuteVoidAsync(
                    (transport, token) => transport.WriteSingleCoilAsync(address, value, token),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<T> ExecuteAsync<T>(
            Func<IModbusClientTransport, CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken)
        {
            var transport = GetTransport();

            using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCancellation.CancelAfter(_options.RequestTimeoutMs);

            try
            {
                await _requestLock.WaitAsync(timeoutCancellation.Token).ConfigureAwait(false);

                try
                {
                    return await operation(transport, timeoutCancellation.Token).ConfigureAwait(false);
                }
                finally
                {
                    _requestLock.Release();
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ModbusCommunicationException(
                    $"Modbus request exceeded the {_options.RequestTimeoutMs} ms timeout.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new ModbusCommunicationException("Modbus request failed.", exception);
            }
        }

        private async Task ExecuteVoidAsync(
            Func<IModbusClientTransport, CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                    async (transport, token) =>
                    {
                        await operation(transport, token).ConfigureAwait(false);
                        return true;
                    },
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private void EnsureConnected()
        {
            lock (_sync)
            {
                if (!_isConnected || _transport is null)
                {
                    throw new ModbusCommunicationException("The Modbus client is not connected.");
                }
            }
        }

        private IModbusClientTransport GetTransport()
        {
            lock (_sync)
            {
                return _transport
                    ?? throw new ModbusCommunicationException("The Modbus client is not connected.");
            }
        }

        private async Task MarkDisconnectedAsync()
        {
            IModbusClientTransport? transport;

            lock (_sync)
            {
                transport = _transport;
                _transport = null;
            }

            if (transport is null)
            {
                SetDisconnectedWithoutTransport();
                return;
            }

            await CleanupTransportAsync(transport).ConfigureAwait(false);
        }

        private async Task CleanupTransportAsync(IModbusClientTransport transport)
        {
            bool wasConnected;

            lock (_sync)
            {
                wasConnected = _isConnected;
                _isConnected = false;
                _lastMachineState = null;
                _lastHeartbeat = null;
                if (ReferenceEquals(_transport, transport))
                {
                    _transport = null;
                }
            }

            try
            {
                await transport.DisconnectAsync().ConfigureAwait(false);
            }
            catch
            {
            }

            try
            {
                await transport.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
            }

            if (wasConnected)
            {
                ConnectionStateChanged?.Invoke(this, false);
            }
        }

        private void SetDisconnectedWithoutTransport()
        {
            bool wasConnected;

            lock (_sync)
            {
                wasConnected = _isConnected;
                _isConnected = false;
                _lastMachineState = null;
                _lastHeartbeat = null;
            }

            if (wasConnected)
            {
                ConnectionStateChanged?.Invoke(this, false);
            }
        }

        private void Publish(TankSnapshot snapshot)
        {
            Volatile.Write(ref _latestSnapshot, snapshot);
            SnapshotReceived?.Invoke(this, snapshot);
        }

        private static MachineState MapMachineState(ushort value)
        {
            return value switch
            {
                1 => MachineState.Running,
                2 => MachineState.Fault,
                _ => MachineState.Stopped
            };
        }
    }
}
