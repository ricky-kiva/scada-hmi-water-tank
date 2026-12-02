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
            : base("fill-drain", "Fill & Drain Valves", 1, "\uE9E9")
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
                if (!IsEditingFill)
                {
                    FillInputText = $"{clamped:0.0}";
                }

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
                if (!IsEditingDrain)
                {
                    DrainInputText = $"{clamped:0.0}";
                }

                if (!_suppressSchedule)
                {
                    _drainChannel.Schedule(clamped);
                }
            }
        }

        public string FillText => $"{FillCommand:0.0} %";

        public string DrainText => $"{DrainCommand:0.0} %";

        [ObservableProperty]
        private string _fillInputText = "0.0";

        [ObservableProperty]
        private string _drainInputText = "0.0";

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public bool IsEditingFill { get; set; }

        public bool IsEditingDrain { get; set; }

        public async Task CommitFillInputAsync()
        {
            IsEditingFill = false;
            if (!PercentCommandChannel.TryParseClampedPercent(FillInputText, out var parsed))
            {
                FillInputText = $"{FillCommand:0.0}";
                return;
            }

            SetFillWithoutScheduling(parsed);
            FillInputText = $"{parsed:0.0}";
            await _fillChannel.WriteImmediateAsync(parsed);
        }

        public async Task CommitDrainInputAsync()
        {
            IsEditingDrain = false;
            if (!PercentCommandChannel.TryParseClampedPercent(DrainInputText, out var parsed))
            {
                DrainInputText = $"{DrainCommand:0.0}";
                return;
            }

            SetDrainWithoutScheduling(parsed);
            DrainInputText = $"{parsed:0.0}";
            await _drainChannel.WriteImmediateAsync(parsed);
        }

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
            IsEditingFill = false;
            SetFillWithoutScheduling(0);
            FillInputText = $"{0.0:0.0}";
            await _fillChannel.WriteImmediateAsync(0);
        }

        [RelayCommand]
        private async Task DrainOffAsync()
        {
            IsEditingDrain = false;
            SetDrainWithoutScheduling(0);
            DrainInputText = $"{0.0:0.0}";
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
            if (!_fillChannel.HasPending && !IsEditingFill)
            {
                SetFillWithoutScheduling(snapshot.FillCommand);
            }

            if (!_drainChannel.HasPending && !IsEditingDrain)
            {
                SetDrainWithoutScheduling(snapshot.DrainCommand);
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
