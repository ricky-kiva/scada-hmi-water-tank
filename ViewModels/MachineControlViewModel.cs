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

        public MachineControlViewModel(
            IMachineControlService controlService,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher)
            : base("machine", "Machine", 1)
        {
            ArgumentNullException.ThrowIfNull(controlService);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _controlService = controlService;
            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                Apply(snapshot);
            }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanStart))]
        private bool _isRunning;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanStart))]
        private bool _isFault;

        [ObservableProperty]
        private string _stateText = "Stopped";

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public bool CanStart => !IsRunning && !IsFault;

        public void Dispose()
        {
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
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
