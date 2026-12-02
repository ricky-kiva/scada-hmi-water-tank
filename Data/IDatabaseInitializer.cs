using System.IO;

namespace ScadaHmiWaterTank.Data
{
    /// <summary>
    /// Initializes the local SQLite schema before logging or trend queries run.
    /// </summary>
    public interface IDatabaseInitializer
    {
        Task InitializeAsync(CancellationToken cancellationToken = default);
    }

    public static class DatabasePaths
    {
        public static string Default { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ScadaHmiWaterTank",
            "tank-history.db");
    }
}
