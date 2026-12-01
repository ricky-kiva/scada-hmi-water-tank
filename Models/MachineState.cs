namespace ScadaHmiWaterTank.Models
{
    /// <summary>
    /// PLC-owned machine state, as mapped by the integration contract.
    /// </summary>
    public enum MachineState
    {
        Stopped = 0,
        Running = 1,
        Fault = 2
    }
}
