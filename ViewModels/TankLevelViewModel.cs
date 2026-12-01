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
            : base("tank", "Tank level", 1)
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
        private string _levelText = "0.0 %";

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
            TankLevel = snapshot.TankLevel;
            LevelText = $"{TankLevel:0.0} %";
        }
    }
}
