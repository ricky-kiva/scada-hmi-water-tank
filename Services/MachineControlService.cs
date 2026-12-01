using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Modbus;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Validates operator percentages and forwards them to the active Modbus client.
    /// </summary>
    public sealed class MachineControlService : IMachineControlService
    {
        private readonly IModbusConnectionProvider _connectionProvider;

        public MachineControlService(IModbusConnectionProvider connectionProvider)
        {
            ArgumentNullException.ThrowIfNull(connectionProvider);
            _connectionProvider = connectionProvider;
        }

        public Task SetMachineRunningAsync(bool running, CancellationToken cancellationToken = default)
        {
            return GetConnectedClient().WriteMachineCommandAsync(running, cancellationToken);
        }

        public Task SetFillCommandAsync(double percent, CancellationToken cancellationToken = default)
        {
            var clamped = ModbusRegisterConverter.ClampPercent(percent);
            return GetConnectedClient().WriteFillCommandAsync(clamped, cancellationToken);
        }

        public Task SetDrainCommandAsync(double percent, CancellationToken cancellationToken = default)
        {
            var clamped = ModbusRegisterConverter.ClampPercent(percent);
            return GetConnectedClient().WriteDrainCommandAsync(clamped, cancellationToken);
        }

        public Task SetAlarmThresholdAsync(double percent, CancellationToken cancellationToken = default)
        {
            var clamped = ModbusRegisterConverter.ClampPercent(percent);
            return GetConnectedClient().WriteAlarmThresholdAsync(clamped, cancellationToken);
        }

        private IModbusCommunicationService GetConnectedClient()
        {
            var client = _connectionProvider.Current;
            if (client is null || !client.IsConnected)
            {
                throw new ModbusCommunicationException("The Modbus client is not connected.");
            }

            return client;
        }
    }
}
