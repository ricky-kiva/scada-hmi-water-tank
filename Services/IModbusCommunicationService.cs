using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Owns the Modbus TCP transport, polling loop, and failure detection.
    /// </summary>
    public interface IModbusCommunicationService : IAsyncDisposable
    {
        bool IsConnected { get; }

        TankSnapshot? LatestSnapshot { get; }

        event EventHandler<TankSnapshot>? SnapshotReceived;

        event EventHandler<bool>? ConnectionStateChanged;

        Task ConnectAsync(CancellationToken cancellationToken = default);

        Task DisconnectAsync(CancellationToken cancellationToken = default);

        Task<TankSnapshot> ReadSnapshotAsync(CancellationToken cancellationToken = default);

        Task WriteFillCommandAsync(double percent, CancellationToken cancellationToken = default);

        Task WriteDrainCommandAsync(double percent, CancellationToken cancellationToken = default);

        Task WriteAlarmThresholdAsync(double percent, CancellationToken cancellationToken = default);

        Task WriteMachineCommandAsync(bool run, CancellationToken cancellationToken = default);

        Task StartPollingAsync(CancellationToken cancellationToken = default);

        Task StopPollingAsync();
    }
}
