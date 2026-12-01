namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Exports a consistent SQLite backup to the configured folder.
    /// </summary>
    public interface IDatabaseBackupService
    {
        Task<string> CreateBackupAsync(string destinationFolder, CancellationToken cancellationToken = default);
    }
}
