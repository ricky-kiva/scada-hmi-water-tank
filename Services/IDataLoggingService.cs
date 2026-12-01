namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Persists the fixed ten-second snapshot history without blocking the UI thread.
    /// </summary>
    public interface IDataLoggingService
    {
        Task StartAsync(CancellationToken cancellationToken = default);

        Task StopAsync();
    }
}
