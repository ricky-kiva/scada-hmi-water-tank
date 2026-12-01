namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Dispatches validated operator commands to the PLC.
    /// </summary>
    public interface IMachineControlService
    {
        Task SetMachineRunningAsync(bool running, CancellationToken cancellationToken = default);

        Task SetFillCommandAsync(double percent, CancellationToken cancellationToken = default);

        Task SetDrainCommandAsync(double percent, CancellationToken cancellationToken = default);

        Task SetAlarmThresholdAsync(double percent, CancellationToken cancellationToken = default);
    }
}
