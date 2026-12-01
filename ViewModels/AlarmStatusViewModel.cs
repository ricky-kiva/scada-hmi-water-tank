using CommunityToolkit.Mvvm.ComponentModel;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class AlarmStatusViewModel : BentoTileViewModel, IDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private bool _disposed;

        public AlarmStatusViewModel(ITankMonitoringService monitoringService, IUiDispatcher dispatcher)
            : base("alarm", "Alarm status", 1, "\uEA8F")
        {
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                Apply(snapshot.Alarm);
            }
        }

        [ObservableProperty]
        private bool _alarmActive;

        [ObservableProperty]
        private bool _tankFault;

        [ObservableProperty]
        private bool _highLevelAlarm;

        [ObservableProperty]
        private string _statusText = "Normal";

        [ObservableProperty]
        private string _alarmCodeText = "Code 0";

        [ObservableProperty]
        private string _faultText = "Clear";

        [ObservableProperty]
        private string _highLevelText = "Normal";

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() => Apply(snapshot.Alarm));
        }

        private void Apply(AlarmState alarm)
        {
            AlarmActive = alarm.AlarmActive;
            TankFault = alarm.TankFault;
            HighLevelAlarm = alarm.HighLevelAlarm;
            StatusText = AlarmActive ? "Alarm active" : "Normal";
            AlarmCodeText = $"Code {(int)alarm.Code}";
            FaultText = TankFault ? "Active" : "Clear";
            HighLevelText = HighLevelAlarm ? "Active" : "Normal";
        }
    }
}
