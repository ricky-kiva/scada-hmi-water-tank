using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class TrendViewModel : BentoTileViewModel, IDisposable
    {
        private static readonly TimeSpan TrendWindow = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan LivePointInterval = TimeSpan.FromSeconds(1);

        private readonly ITankLogRepository _repository;
        private readonly ITankMonitoringService _monitoringService;
        private readonly IUiDispatcher _dispatcher;
        private readonly TimeProvider _timeProvider;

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
            : base("trend", "Tank level trend", 2)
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

        public ObservableCollection<TrendPoint> Points { get; } = [];

        [ObservableProperty]
        private string _errorMessage = string.Empty;

        public async Task InitializeAsync()
        {
            try
            {
                var now = _timeProvider.GetUtcNow();
                var rows = await _repository.QueryAsync(now - TrendWindow, now);

                _dispatcher.Invoke(() =>
                {
                    Points.Clear();
                    foreach (var row in rows.OrderBy(row => row.Timestamp))
                    {
                        if (row.Timestamp >= now - TrendWindow)
                        {
                            Points.Add(new TrendPoint(row.Timestamp, row.TankLevel));
                        }
                    }

                    if (_monitoringService.CurrentSnapshot is { } snapshot)
                    {
                        AddLivePoint(snapshot, now);
                    }
                });
            }
            catch (Exception exception)
            {
                _dispatcher.Invoke(() => ErrorMessage = exception.Message);
            }
        }

        public void Dispose()
        {
            _monitoringService.SnapshotUpdated -= OnSnapshotUpdated;
        }

        private void OnSnapshotUpdated(object? sender, TankSnapshot snapshot)
        {
            _dispatcher.Invoke(() =>
            {
                var now = _timeProvider.GetUtcNow();
                AddLivePoint(snapshot, now);
            });
        }

        private void AddLivePoint(TankSnapshot snapshot, DateTimeOffset now)
        {
            if (!double.IsFinite(snapshot.TankLevel))
            {
                return;
            }

            var timestamp = snapshot.Timestamp == default ? now : snapshot.Timestamp;
            if (Points.Count > 0 && timestamp - Points[^1].Timestamp < LivePointInterval)
            {
                return;
            }

            Points.Add(new TrendPoint(timestamp, snapshot.TankLevel));

            var cutoff = timestamp - TrendWindow;
            while (Points.Count > 0 && Points[0].Timestamp < cutoff)
            {
                Points.RemoveAt(0);
            }
        }
    }
}
