namespace ScadaHmiWaterTank.Models
{
    /// <summary>
    /// Bitmask for the PLC <c>AlarmCode</c> input register.
    /// </summary>
    [Flags]
    public enum AlarmCode
    {
        None = 0,
        HighLevelAlarm = 1,
        TankFault = 2
    }
}
