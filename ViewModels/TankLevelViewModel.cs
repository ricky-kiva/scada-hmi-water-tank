using CommunityToolkit.Mvvm.ComponentModel;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class TankLevelViewModel : BentoTileViewModel, IDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;

        public TankLevelViewModel(ITankMonitoringService monitoringService, IUiDispatcher dispatcher)
            : base("tank", "Tank level", 1, "\uEC49")
        {
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                Apply(snapshot);
            }
        }

        [ObservableProperty]
        private double _tankLevel;

        [ObservableProperty]
        private double _alarmThreshold = 80.0;

        [ObservableProperty]
        private bool _isAlarmActive;

        [ObservableProperty]
        private string _levelText = "0.0 %";

        [ObservableProperty]
        private string _rateOfChangeText = "Steady";

        [ObservableProperty]
        private string _thresholdText = "Limit 80.0 %";

        public void Dispose()
        {
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() => Apply(snapshot));
        }

        private void Apply(TankSnapshot snapshot)
        {
            var level = double.IsFinite(snapshot.TankLevel) ? Math.Clamp(snapshot.TankLevel, 0.0, 100.0) : 0.0;
            var threshold = double.IsFinite(snapshot.AlarmThreshold)
                ? Math.Clamp(snapshot.AlarmThreshold, 0.0, 100.0)
                : 80.0;
            var rate = double.IsFinite(snapshot.TankLevelRateOfChange) ? snapshot.TankLevelRateOfChange : 0.0;

            TankLevel = level;
            AlarmThreshold = threshold;
            IsAlarmActive = snapshot.Alarm.AlarmActive;
            LevelText = $"{level:0.0} %";
            ThresholdText = $"Limit {threshold:0.0} %";
            RateOfChangeText = Math.Abs(rate) < 0.05
                ? "Steady"
                : rate > 0
                    ? $"+{rate:0.0} %/s"
                    : $"{rate:0.0} %/s";
        }
    }
}
