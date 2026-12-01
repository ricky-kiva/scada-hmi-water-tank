using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class FillDrainViewModel : BentoTileViewModel, IDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private readonly PercentCommandChannel _fillChannel;
        private readonly PercentCommandChannel _drainChannel;

        private bool _suppressSchedule;
        private bool _disposed;
        private double _fillCommand;
        private double _drainCommand;
        private double _actualFillOutput;
        private double _actualDrainOutput;

        public FillDrainViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher)
            : this(controlService, monitoringService, dispatcher, TimeSpan.FromMilliseconds(120))
        {
        }

        internal FillDrainViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher,
            TimeSpan debounce)
            : base("fill-drain", "Fill & drain valves", 2, "\uE9E9")
        {
            ArgumentNullException.ThrowIfNull(controlService);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _fillChannel = new PercentCommandChannel(
                value => controlService.SetFillCommandAsync(value),
                debounce);
            _drainChannel = new PercentCommandChannel(
                value => controlService.SetDrainCommandAsync(value),
                debounce);
            _fillChannel.WriteFailed += OnWriteFailed;
            _drainChannel.WriteFailed += OnWriteFailed;
            _fillChannel.WriteSucceeded += OnWriteSucceeded;
            _drainChannel.WriteSucceeded += OnWriteSucceeded;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                ApplySnapshot(snapshot);
            }
        }

        public double FillCommand
        {
            get => _fillCommand;
            set
            {
                if (!double.IsFinite(value))
                {
                    return;
                }

                var clamped = Math.Clamp(value, 0.0, 100.0);
                if (!SetProperty(ref _fillCommand, clamped))
                {
                    return;
                }

                OnPropertyChanged(nameof(FillText));
                OnPropertyChanged(nameof(IsFillCommandActive));
                if (!_suppressSchedule)
                {
                    _fillChannel.Schedule(clamped);
                }
            }
        }

        public double DrainCommand
        {
            get => _drainCommand;
            set
            {
                if (!double.IsFinite(value))
                {
                    return;
                }

                var clamped = Math.Clamp(value, 0.0, 100.0);
                if (!SetProperty(ref _drainCommand, clamped))
                {
                    return;
                }

                OnPropertyChanged(nameof(DrainText));
                OnPropertyChanged(nameof(IsDrainCommandActive));
                if (!_suppressSchedule)
                {
                    _drainChannel.Schedule(clamped);
                }
            }
        }

        public string FillText => $"{FillCommand:0.0} %";

        public string DrainText => $"{DrainCommand:0.0} %";

        public string ActualFillText => $"Actual {_actualFillOutput:0.0} %";

        public string ActualDrainText => $"Actual {_actualDrainOutput:0.0} %";

        public bool IsFillCommandActive => FillCommand > 0.0;

        public bool IsDrainCommandActive => DrainCommand > 0.0;

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public async Task FlushFillAsync()
        {
            await _fillChannel.FlushAsync();
        }

        public async Task FlushDrainAsync()
        {
            await _drainChannel.FlushAsync();
        }

        public async Task FlushAsync()
        {
            await Task.WhenAll(FlushFillAsync(), FlushDrainAsync());
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
            _fillChannel.WriteFailed -= OnWriteFailed;
            _drainChannel.WriteFailed -= OnWriteFailed;
            _fillChannel.WriteSucceeded -= OnWriteSucceeded;
            _drainChannel.WriteSucceeded -= OnWriteSucceeded;
            _fillChannel.Dispose();
            _drainChannel.Dispose();
        }

        [RelayCommand]
        private async Task FillOffAsync()
        {
            SetFillWithoutScheduling(0);
            await _fillChannel.WriteImmediateAsync(0);
        }

        [RelayCommand]
        private async Task DrainOffAsync()
        {
            SetDrainWithoutScheduling(0);
            await _drainChannel.WriteImmediateAsync(0);
        }

        private void SetFillWithoutScheduling(double value)
        {
            _suppressSchedule = true;
            try
            {
                FillCommand = value;
            }
            finally
            {
                _suppressSchedule = false;
            }
        }

        private void SetDrainWithoutScheduling(double value)
        {
            _suppressSchedule = true;
            try
            {
                DrainCommand = value;
            }
            finally
            {
                _suppressSchedule = false;
            }
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() => ApplySnapshot(snapshot));
        }

        private void ApplySnapshot(TankSnapshot snapshot)
        {
            if (!_fillChannel.HasPending)
            {
                SetFillWithoutScheduling(snapshot.FillCommand);
            }

            if (!_drainChannel.HasPending)
            {
                SetDrainWithoutScheduling(snapshot.DrainCommand);
            }

            _actualFillOutput = double.IsFinite(snapshot.ActualFillOutput)
                ? Math.Clamp(snapshot.ActualFillOutput, 0.0, 100.0)
                : 0.0;
            _actualDrainOutput = double.IsFinite(snapshot.ActualDrainOutput)
                ? Math.Clamp(snapshot.ActualDrainOutput, 0.0, 100.0)
                : 0.0;
            OnPropertyChanged(nameof(ActualFillText));
            OnPropertyChanged(nameof(ActualDrainText));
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
