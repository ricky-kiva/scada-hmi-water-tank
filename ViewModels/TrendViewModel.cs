using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class TrendViewModel : BentoTileViewModel, IDisposable
    {
        internal static readonly TimeSpan TrendWindow = TimeSpan.FromMinutes(10);
        internal static readonly TimeSpan LivePointInterval = TimeSpan.FromSeconds(1);

        private readonly ITankLogRepository _repository;
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private readonly TimeProvider _timeProvider;
        private readonly BatchObservableCollection<TrendPoint> _points = new();
        private bool _disposed;

        public TrendViewModel(
            ITankLogRepository repository,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher)
            : this(repository, monitoringService, dispatcher, TimeProvider.System)
        {
        }

        internal TrendViewModel(
            ITankLogRepository repository,
            ITankMonitoringService monitoringService,
            IUiDispatcher dispatcher,
            TimeProvider timeProvider)
            : base("trend", "Tank Level Trend", 2, "\uE9D9")
        {
            ArgumentNullException.ThrowIfNull(repository);
            ArgumentNullException.ThrowIfNull(monitoringService);
            ArgumentNullException.ThrowIfNull(dispatcher);
            ArgumentNullException.ThrowIfNull(timeProvider);

            _repository = repository;
            _monitoringService = monitoringService;
            _dispatcher = dispatcher;
            _timeProvider = timeProvider;
            _monitoringService.SnapshotUpdated += OnSnapshotUpdated;
        }

        public ObservableCollection<TrendPoint> Points => _points;

        [ObservableProperty]
        private double _alarmThreshold = 80.0;

        [ObservableProperty]
        private string _latestLevelText = "—";

        [ObservableProperty]
        private string _sampleCountText = "0 samples";

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public async Task InitializeAsync()
        {
            try
            {
                var now = _timeProvider.GetUtcNow();
                var cutoff = now - TrendWindow;
                var rows = await _repository.QueryAsync(cutoff, now);

                _dispatcher.Invoke(() =>
                {
                    var initial = rows
                        .Where(row => row.Timestamp >= cutoff && double.IsFinite(row.TankLevel))
                        .OrderBy(row => row.Timestamp)
                        .Select(row => new TrendPoint(row.Timestamp, row.TankLevel))
                        .ToList();

                    if (_monitoringService.CurrentSnapshot is { } snapshot
                        && double.IsFinite(snapshot.TankLevel))
                    {
                        var timestamp = snapshot.Timestamp == default ? now : snapshot.Timestamp;
                        if (initial.Count == 0 || timestamp - initial[^1].Timestamp >= LivePointInterval)
                        {
                            initial.Add(new TrendPoint(timestamp, snapshot.TankLevel));
                        }

                        UpdateThreshold(snapshot);
                    }

                    _points.ReplaceAll(initial);
                    UpdateSummaryLabels();
                    ErrorMessage = string.Empty;
                });
            }
            catch (Exception exception)
            {
                _dispatcher.Invoke(() => ErrorMessage = exception.Message);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
        }

        internal static bool AppendRollingPoint(
            IList<TrendPoint> points,
            DateTimeOffset timestamp,
            double value)
        {
            if (!double.IsFinite(value))
            {
                return false;
            }

            if (points.Count > 0 && timestamp - points[^1].Timestamp < LivePointInterval)
            {
                return false;
            }

            points.Add(new TrendPoint(timestamp, value));

            var cutoff = timestamp - TrendWindow;
            while (points.Count > 0 && points[0].Timestamp < cutoff)
            {
                points.RemoveAt(0);
            }

            return true;
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() =>
            {
                var now = _timeProvider.GetUtcNow();
                UpdateThreshold(snapshot);
                var timestamp = snapshot.Timestamp == default ? now : snapshot.Timestamp;
                if (AppendRollingPoint(_points, timestamp, snapshot.TankLevel))
                {
                    UpdateSummaryLabels();
                }
            });
        }

        private void UpdateThreshold(TankSnapshot snapshot)
        {
            if (double.IsFinite(snapshot.AlarmThreshold))
            {
                AlarmThreshold = Math.Clamp(snapshot.AlarmThreshold, 0.0, 100.0);
            }
        }

        private void UpdateSummaryLabels()
        {
            var count = _points.Count;
            SampleCountText = count == 1 ? "1 sample" : $"{count} samples";
            LatestLevelText = count > 0 ? $"{_points[^1].TankLevel:0.0} %" : "—";
        }

        private sealed class BatchObservableCollection<T> : ObservableCollection<T>
        {
            public void ReplaceAll(IEnumerable<T> items)
            {
                CheckReentrancy();
                Items.Clear();
                foreach (var item in items)
                {
                    Items.Add(item);
                }

                OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
                OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
                OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
            }
        }
    }
}
