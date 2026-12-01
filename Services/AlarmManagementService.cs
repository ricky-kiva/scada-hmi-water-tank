using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Mirrors PLC-owned alarm flags without evaluating thresholds locally.
    /// </summary>
    public sealed class AlarmManagementService : IAlarmManagementService, IDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private bool _disposed;

        public AlarmManagementService(ITankMonitoringService monitoringService)
        {
            ArgumentNullException.ThrowIfNull(monitoringService);
            _monitoringService = monitoringService;
            CurrentAlarm = _monitoringService.CurrentSnapshot?.Alarm ?? AlarmState.Normal;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;
        }

        public AlarmState CurrentAlarm { get; private set; }

        public event EventHandler<AlarmState>? AlarmChanged;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
            _disposed = true;
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            CurrentAlarm = snapshot.Alarm;
            AlarmChanged?.Invoke(this, CurrentAlarm);
        }
    }
}
