using ScadaHmiWaterTank.Common;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Persists the fixed ten-second snapshot history without blocking the UI thread.
    /// </summary>
    public interface IDataLoggingService
    {
        bool IsRunning { get; }

        event EventHandler<DataLoggingException>? LoggingFailed;

        event EventHandler? LoggingSucceeded;

        Task StartAsync(CancellationToken cancellationToken = default);

        Task StopAsync();
    }
}
