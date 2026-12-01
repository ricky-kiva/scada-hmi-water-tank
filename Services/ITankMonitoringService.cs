using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Exposes the latest PLC snapshot to the dashboard and coordinates live monitoring.
    /// </summary>
    public interface ITankMonitoringService
    {
        TankSnapshot? CurrentSnapshot { get; }

        bool IsConnected { get; }

        event EventHandler<TankSnapshot>? SnapshotUpdated;

        event EventHandler<bool>? ConnectionStateChanged;

        Task StartAsync(CancellationToken cancellationToken = default);

        Task StopAsync();
    }
}
