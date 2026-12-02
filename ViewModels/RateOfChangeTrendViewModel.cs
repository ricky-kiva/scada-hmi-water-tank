using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    /// <summary>
    /// Live in-memory rolling 10-minute trend for PLC TankLevelRateOfChange (never logged to SQLite).
    /// </summary>
    public sealed partial class RateOfChangeTrendViewModel : BentoTileViewModel, IDisposable
    {
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private readonly TimeProvider _timeProvider;
        private bool _disposed;

        public RateOfChangeTrendViewModel(
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher)
            : this(monitoringService, dispatcher, TimeProvider.System)
        {
        }

        internal RateOfChangeTrendViewModel(
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher,
            TimeProvider timeProvider)
            : base("rate-trend", "Rate of Change Trend", 2, "\uEC4A")
        {
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);
            ArgumentNullException.ThrowIfNull(timeProvider);

            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _timeProvider = timeProvider;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;

            if (_monitoringService.CurrentSnapshot is { } snapshot)
            {
                Apply(snapshot);
            }
        }

        public ObservableCollection<TrendPoint> Points { get; } = [];

        [ObservableProperty]
        private string _latestRateText = "Steady";

        [ObservableProperty]
        private string _sampleCountText = "0 samples";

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
            _dispatcher.Invoke(() => Apply(snapshot));
        }

        private void Apply(TankSnapshot snapshot)
        {
            var timestamp = snapshot.Timestamp == default ? _timeProvider.GetUtcNow() : snapshot.Timestamp;
            if (!TrendViewModel.AppendRollingPoint(Points, timestamp, snapshot.TankLevelRateOfChange))
            {
                return;
            }

            var rate = snapshot.TankLevelRateOfChange;
            LatestRateText = Math.Abs(rate) < 0.05
                ? "Steady"
                : rate > 0
                    ? $"+{rate:0.0} %/s"
                    : $"{rate:0.0} %/s";
            SampleCountText = Points.Count == 1 ? "1 sample" : $"{Points.Count} samples";
        }
    }
}
