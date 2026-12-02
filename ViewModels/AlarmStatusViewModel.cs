using CommunityToolkit.Mvvm.ComponentModel;
using ScadaHmiWaterTank.Modbus;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class AlarmStatusViewModel : BentoTileViewModel, IDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private readonly PercentCommandChannel _thresholdChannel;

        private bool _suppressSchedule;
        private bool _disposed;
        private double _alarmThreshold = ModbusRegisterMap.DefaultAlarmThreshold;

        public AlarmStatusViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher)
            : this(controlService, monitoringService, dispatcher, TimeSpan.FromMilliseconds(120))
        {
        }

        internal AlarmStatusViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher,
            TimeSpan debounce)
            : base("alarm", "Alarm Status", 1, "\uEA8F")
        {
            ArgumentNullException.ThrowIfNull(controlService);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _thresholdChannel = new PercentCommandChannel(
                value => controlService.SetAlarmThresholdAsync(value),
                debounce);
            _thresholdChannel.WriteFailed += OnWriteFailed;
            _thresholdChannel.WriteSucceeded += OnWriteSucceeded;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                Apply(snapshot);
            }
        }

        [ObservableProperty]
        private bool _alarmActive;

        [ObservableProperty]
        private bool _tankFault;

        [ObservableProperty]
        private bool _highLevelAlarm;

        [ObservableProperty]
        private string _lampText = "Normal";

        [ObservableProperty]
        private string _thresholdInputText = "80.0";

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public bool IsEditingThreshold { get; set; }

        public double AlarmThreshold
        {
            get => _alarmThreshold;
            set
            {
                if (!double.IsFinite(value))
                {
                    return;
                }

                var clamped = Math.Clamp(value, 0.0, 100.0);
                if (!SetProperty(ref _alarmThreshold, clamped))
                {
                    return;
                }

                OnPropertyChanged(nameof(ThresholdText));
                if (!IsEditingThreshold)
                {
                    ThresholdInputText = $"{clamped:0.0}";
                }

                if (!_suppressSchedule)
                {
                    _thresholdChannel.Schedule(clamped);
                }
            }
        }

        public string ThresholdText => $"{AlarmThreshold:0.0} %";

        public Task FlushThresholdAsync()
        {
            return _thresholdChannel.FlushAsync();
        }

        public async Task CommitThresholdInputAsync()
        {
            IsEditingThreshold = false;
            if (!PercentCommandChannel.TryParseClampedPercent(ThresholdInputText, out var parsed))
            {
                ThresholdInputText = $"{AlarmThreshold:0.0}";
                return;
            }

            SetThresholdWithoutScheduling(parsed);
            ThresholdInputText = $"{parsed:0.0}";
            await _thresholdChannel.WriteImmediateAsync(parsed);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
            _thresholdChannel.WriteFailed -= OnWriteFailed;
            _thresholdChannel.WriteSucceeded -= OnWriteSucceeded;
            _thresholdChannel.Dispose();
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() => Apply(snapshot));
        }

        private void Apply(TankSnapshot snapshot)
        {
            var alarm = snapshot.Alarm;
            AlarmActive = alarm.AlarmActive;
            TankFault = alarm.TankFault;
            HighLevelAlarm = alarm.HighLevelAlarm;
            LampText = alarm.TankFault
                ? "Tank Fault"
                : alarm.HighLevelAlarm
                    ? "High Level"
                    : alarm.AlarmActive
                        ? "Alarm"
                        : "Normal";

            if (!_thresholdChannel.HasPending && !IsEditingThreshold)
            {
                SetThresholdWithoutScheduling(snapshot.AlarmThreshold);
            }
        }

        private void SetThresholdWithoutScheduling(double value)
        {
            _suppressSchedule = true;
            try
            {
                AlarmThreshold = value;
            }
            finally
            {
                _suppressSchedule = false;
            }
        }

        private void OnWriteFailed(object? sender, string message)
        {
            _dispatcher.Invoke(() => ErrorMessage = message);
        }

        private void OnWriteSucceeded(object? sender, EventArgs e)
        {
            _dispatcher.Invoke(() =>
            {
                if (!string.IsNullOrEmpty(ErrorMessage))
                {
                    ErrorMessage = string.Empty;
                }
            });
        }
    }
}
