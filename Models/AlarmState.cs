namespace ScadaHmiWaterTank.Models
{
    /// <summary>
    /// Alarm and fault flags read from the PLC. The PLC is the single source of truth;
    /// SCADA never derives these values from the tank level.
    /// </summary>
    public sealed record AlarmState
    {
        public bool TankFault { get; init; }

        public bool HighLevelAlarm { get; init; }

        public bool AlarmActive { get; init; }

        public AlarmCode Code { get; init; } = AlarmCode.None;

        public static AlarmState Normal { get; } = new();
    }
}
