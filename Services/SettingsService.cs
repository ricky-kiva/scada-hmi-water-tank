using System.IO;
using System.Text.Json;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Persists settings to <c>%LocalAppData%\ScadaHmiWaterTank\settings.json</c>.
    /// A missing or unreadable file falls back to contract defaults.
    /// </summary>
    public sealed class SettingsService : ISettingsService
    {
        public static string DefaultSettingsFilePath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ScadaHmiWaterTank",
            "settings.json");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private readonly string _settingsFilePath;

        public SettingsService(string? settingsFilePath = null)
        {
            _settingsFilePath = string.IsNullOrWhiteSpace(settingsFilePath)
                ? DefaultSettingsFilePath
                : settingsFilePath;
        }

        public Settings Current { get; private set; } = new();

        public Settings Load()
        {
            if (!File.Exists(_settingsFilePath))
            {
                Current = new Settings();
                return Current;
            }

            try
            {
                var json = File.ReadAllText(_settingsFilePath);
                Current = Normalize(JsonSerializer.Deserialize<Settings>(json, JsonOptions));
            }
            catch (JsonException)
            {
                Current = new Settings();
            }
            catch (IOException)
            {
                Current = new Settings();
            }

            return Current;
        }

        private static Settings Normalize(Settings? settings)
        {
            if (settings is null)
            {
                return new Settings();
            }

            var defaults = new Settings();

            return settings with
            {
                ModbusIpAddress = string.IsNullOrWhiteSpace(settings.ModbusIpAddress)
                    ? defaults.ModbusIpAddress
                    : settings.ModbusIpAddress,
                AutoRetryIntervalMinutes = settings.AutoRetryIntervalMinutes is >= 1 and <= 60
                    ? settings.AutoRetryIntervalMinutes
                    : defaults.AutoRetryIntervalMinutes,
                LoggingIntervalSeconds = settings.LoggingIntervalSeconds is >= 10 and <= 60
                    ? settings.LoggingIntervalSeconds
                    : defaults.LoggingIntervalSeconds,
                LogRetentionDays = settings.LogRetentionDays is >= 1 and <= 365
                    ? settings.LogRetentionDays
                    : defaults.LogRetentionDays,
                BackupExportPath = string.IsNullOrWhiteSpace(settings.BackupExportPath)
                    ? defaults.BackupExportPath
                    : settings.BackupExportPath,
                BentoLayout = settings.BentoLayout ?? Array.Empty<string>()
            };
        }

        public void Save(Settings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);

            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempFilePath = _settingsFilePath + ".tmp";
            File.WriteAllText(tempFilePath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(tempFilePath, _settingsFilePath, overwrite: true);

            Current = settings;
        }
    }
}
