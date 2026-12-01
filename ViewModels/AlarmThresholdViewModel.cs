using CommunityToolkit.Mvvm.ComponentModel;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class AlarmThresholdViewModel : BentoTileViewModel, IDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private readonly PercentCommandChannel _channel;

        private bool _suppressSchedule;
        private double _alarmThreshold = 80.0;

        public AlarmThresholdViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher)
            : this(controlService, monitoringService, dispatcher, TimeSpan.FromMilliseconds(120))
        {
        }

        internal AlarmThresholdViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher,
            TimeSpan debounce)
            : base("threshold", "Alarm threshold", 1)
        {
            ArgumentNullException.ThrowIfNull(controlService);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _channel = new PercentCommandChannel(
                value => controlService.SetAlarmThresholdAsync(value),
                debounce);
            _channel.WriteFailed += OnWriteFailed;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                ApplyThreshold(snapshot);
            }
        }

        public double AlarmThreshold
        {
            get => _alarmThreshold;
            set
            {
                var clamped = Math.Clamp(value, 0.0, 100.0);
                if (!SetProperty(ref _alarmThreshold, clamped))
                {
                    return;
                }

                OnPropertyChanged(nameof(ThresholdText));
                if (!_suppressSchedule)
                {
                    _channel.Schedule(clamped);
                }
            }
        }

        public string ThresholdText => $"{AlarmThreshold:0.0} %";

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public Task FlushAsync()
        {
            return _channel.FlushAsync();
        }

        public void Dispose()
        {
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
            _channel.WriteFailed -= OnWriteFailed;
            _channel.Dispose();
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() => ApplyThreshold(snapshot));
        }

        private void ApplyThreshold(TankSnapshot snapshot)
        {
            if (_channel.HasPending)
            {
                return;
            }

            _suppressSchedule = true;
            AlarmThreshold = snapshot.AlarmThreshold;
            _suppressSchedule = false;
        }

        private void OnWriteFailed(object? sender, string message)
        {
            _dispatcher.Invoke(() => ErrorMessage = message);
        }
    }
}
