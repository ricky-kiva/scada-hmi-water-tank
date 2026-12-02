using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Data
{
    /// <summary>
    /// Reads and writes the six-field tank history table.
    /// </summary>
    public interface ITankLogRepository
    {
        Task InsertAsync(TankLogEntry entry, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<TankLogEntry>> QueryAsync(
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default);

        Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);
    }
}
