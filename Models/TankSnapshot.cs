namespace ScadaHmiWaterTank.Models
{
    /// <summary>
    /// One PLC-to-SCADA read cycle, matching the batch reads defined by the contract.
    /// </summary>
    public sealed record TankSnapshot
    {
        public DateTimeOffset Timestamp { get; init; }

        public double TankLevel { get; init; }

        public double TankLevelRateOfChange { get; init; }

        public double ActualFillOutput { get; init; }

        public double ActualDrainOutput { get; init; }

        public double FillCommand { get; init; }

        public double DrainCommand { get; init; }

        public double AlarmThreshold { get; init; } = 80.0;

        public MachineState MachineState { get; init; } = MachineState.Stopped;

        public AlarmState Alarm { get; init; } = AlarmState.Normal;

        public ushort PlcHeartbeat { get; init; }

        public bool SimCommsOk { get; init; }

        public bool MachineCommand { get; init; }
    }
}
