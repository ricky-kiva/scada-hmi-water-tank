using System.IO;

namespace ScadaHmiWaterTank.Models
{
    /// <summary>
    /// User-configurable application settings. Defaults follow the PLC-SCADA contract.
    /// </summary>
    public sealed record Settings
    {
        public string ModbusIpAddress { get; init; } = "127.0.0.1";

        public int ModbusPort { get; init; } = 502;

        public byte UnitId { get; init; } = 1;

        public int PollingIntervalMs { get; init; } = 250;

        public int RequestTimeoutMs { get; init; } = 2000;

        public bool AutoRetryEnabled { get; init; } = true;

        public int AutoRetryIntervalMinutes { get; init; } = 2;

        public int LoggingIntervalSeconds { get; init; } = 10;

        public int LogRetentionDays { get; init; } = 7;

        public bool DisableAutoLogDeletion { get; init; }

        public bool? IsDarkTheme { get; init; }

        public string BackupExportPath { get; init; } = GetDefaultBackupExportPath();

        public IReadOnlyList<string> BentoLayout { get; init; } = Array.Empty<string>();

        private static string GetDefaultBackupExportPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads");
        }
    }
}
