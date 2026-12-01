namespace ScadaHmiWaterTank.Models
{
    /// <summary>
    /// One persisted history row. The six fields are fixed by the tech-stack constraints.
    /// </summary>
    public sealed record TankLogEntry(
        DateTimeOffset Timestamp,
        double TankLevel,
        double FillCommand,
        double DrainCommand,
        bool TankFault,
        bool AlarmActive);
}
