using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class MachineControlViewModel : BentoTileViewModel, IDisposable
    {
        private readonly IMachineControlService _controlService;
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private bool _disposed;

        public MachineControlViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher)
            : base("machine", "Machine Control", 1, "\uE768")
        {
            ArgumentNullException.ThrowIfNull(controlService);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _controlService = controlService;
            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _isConnected = _monitoringService.IsConnected;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;
            _monitoringService.ConnectionStateChanged += OnConnectionStateChanged;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                Apply(snapshot);
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanStart))]
        [NotifyPropertyChangedFor(nameof(CanToggle))]
        [NotifyPropertyChangedFor(nameof(CircleLabel))]
        private bool _isRunning;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanStart))]
        [NotifyPropertyChangedFor(nameof(CanToggle))]
        private bool _isFault;

        [ObservableProperty]
        private bool _isConnected;

        [ObservableProperty]
        private string _stateText = "Stopped";

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public bool CanStart => !IsRunning && !IsFault;

        public bool CanToggle => IsRunning || !IsFault;

        public string CircleLabel => IsRunning ? "Running" : "Stopped";

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
            _monitoringService.ConnectionStateChanged -= OnConnectionStateChanged;
        }

        [RelayCommand]
        private async Task ToggleAsync()
        {
            if (IsRunning)
            {
                await StopAsync();
                return;
            }

            await StartAsync();
        }

        [RelayCommand]
        private async Task StartAsync()
        {
            if (!CanStart)
            {
                return;
            }

            await ExecuteAsync(() => _controlService.SetMachineRunningAsync(true));
        }

        [RelayCommand]
        private Task StopAsync()
        {
            return ExecuteAsync(() => _controlService.SetMachineRunningAsync(false));
        }

        private async Task ExecuteAsync(Func<Task> operation)
        {
            try
            {
                await operation();
                ErrorMessage = string.Empty;
            }
            catch (Exception exception)
            {
                ErrorMessage = exception.Message;
            }
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() => Apply(snapshot));
        }

        private void OnConnectionStateChanged(object? sender, bool connected)
        {
            _dispatcher.Invoke(() =>
            {
                IsConnected = connected;
                if (connected)
                {
                    ErrorMessage = string.Empty;
                }
            });
        }

        private void Apply(TankSnapshot snapshot)
        {
            IsRunning = snapshot.MachineState == MachineState.Running;
            IsFault = snapshot.MachineState == MachineState.Fault;
            StateText = snapshot.MachineState switch
            {
                MachineState.Running => "Running",
                MachineState.Fault => "Fault",
                _ => "Stopped"
            };
        }
    }
}
