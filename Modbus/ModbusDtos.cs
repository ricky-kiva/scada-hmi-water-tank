using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Modbus
{
    /// <summary>
    /// Connection and timing options derived from persisted settings.
    /// </summary>
    public sealed record ModbusConnectionOptions
    {
        public string Host { get; init; } = "127.0.0.1";

        public int Port { get; init; } = 502;

        public byte UnitId { get; init; } = 1;

        public int RequestTimeoutMs { get; init; } = 2000;

        public int PollingIntervalMs { get; init; } = 250;

        public int HeartbeatTimeoutMs { get; init; } = 3000;

        public static ModbusConnectionOptions FromSettings(Settings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            return new ModbusConnectionOptions
            {
                Host = settings.ModbusIpAddress,
                Port = settings.ModbusPort,
                UnitId = settings.UnitId,
                RequestTimeoutMs = settings.RequestTimeoutMs,
                PollingIntervalMs = settings.PollingIntervalMs
            };
        }
    }

    internal static class ModbusRegisterMap
    {
        public const ushort DiscreteInputStart = 0;
        public const ushort DiscreteInputCount = 4;
        public const ushort InputRegisterStart = 0;
        public const ushort InputRegisterCount = 11;
        public const ushort CoilStart = 0;
        public const ushort CoilCount = 1;
        public const ushort HoldingRegisterStart = 0;
        public const ushort HoldingRegisterCount = 6;

        public const ushort FillCommandAddress = 0;
        public const ushort DrainCommandAddress = 2;
        public const ushort AlarmThresholdAddress = 4;
        public const ushort MachineCommandAddress = 0;

        public const double DefaultAlarmThreshold = 80.0;
    }
}
