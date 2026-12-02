using System.Globalization;
using System.IO;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class SettingsViewModel : ObservableObject
    {
        public const int MinAutoRetryMinutes = 1;
        public const int MaxAutoRetryMinutes = 60;
        public const int MinLoggingSeconds = 10;
        public const int MaxLoggingSeconds = 60;
        public const int MinRetentionDays = 1;
        public const int MaxRetentionDays = 365000;
        public const string PlcRepositoryUrl = "https://github.com/ricky-kiva/plc-water-tank";

        private readonly ISettingsService _settingsService;
        private readonly IDatabaseBackupService? _backupService;
        private readonly Action<string> _openExternalUrl;
        private bool _isSyncingNumericText;

        public SettingsViewModel(ISettingsService settingsService)
            : this(settingsService, backupService: null, openExternalUrl: null)
        {
        }

        public SettingsViewModel(ISettingsService settingsService, Action<string> openExternalUrl)
            : this(settingsService, backupService: null, openExternalUrl: openExternalUrl ?? throw new ArgumentNullException(nameof(openExternalUrl)))
        {
        }

        public SettingsViewModel(
            ISettingsService settingsService,
            IDatabaseBackupService? backupService,
            Action<string>? openExternalUrl = null)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            _settingsService = settingsService;
            _backupService = backupService;
            _openExternalUrl = openExternalUrl ?? (_ => { });
            Reload();
        }

        [ObservableProperty]
        private string _modbusIpAddress = "127.0.0.1";

        [ObservableProperty]
        private int _modbusPort = 502;

        [ObservableProperty]
        private string _modbusPortText = "502";

        [ObservableProperty]
        private int _pollingIntervalMs = 250;

        [ObservableProperty]
        private string _pollingIntervalText = "250";

        [ObservableProperty]
        private bool _autoRetryEnabled = true;

        [ObservableProperty]
        private int _autoRetryIntervalMinutes = 2;

        [ObservableProperty]
        private string _autoRetryIntervalText = "2";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(LoggingIntervalSummary))]
        private int _loggingIntervalSeconds = 10;

        [ObservableProperty]
        private int _logRetentionDays = 7;

        [ObservableProperty]
        private string _logRetentionDaysText = "7";

        [ObservableProperty]
        private bool _disableAutoLogDeletion;

        [ObservableProperty]
        private string _backupExportPath = string.Empty;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ExportBackupCommand))]
        private bool _isExportingBackup;

        [ObservableProperty]
        private string _backupStatusMessage = string.Empty;

        [ObservableProperty]
        private bool _hasBackupSuccess;

        [ObservableProperty]
        private bool _hasBackupError;

        [ObservableProperty]
        private string _validationMessage = string.Empty;

        public bool CanExportBackup => !IsExportingBackup;

        public string LoggingIntervalSummary => $"{LoggingIntervalSeconds} s";

        public event EventHandler? Saved;

        public void Reload()
        {
            ApplyModel(_settingsService.Load());
        }

        [RelayCommand]
        private void Reset()
        {
            ApplyModel(new Settings());
        }

        [RelayCommand]
        private void OpenPlcRepository()
        {
            _openExternalUrl(PlcRepositoryUrl);
        }

        partial void OnModbusIpAddressChanged(string value) => ClearValidation();

        partial void OnModbusPortChanged(int value)
            => SyncTextFromInt(value, text => ModbusPortText = text);

        partial void OnModbusPortTextChanged(string value)
            => SyncIntFromText(value, parsed => ModbusPort = parsed);

        partial void OnPollingIntervalMsChanged(int value)
            => SyncTextFromInt(value, text => PollingIntervalText = text);

        partial void OnPollingIntervalTextChanged(string value)
            => SyncIntFromText(value, parsed => PollingIntervalMs = parsed);

        partial void OnAutoRetryEnabledChanged(bool value) => ClearValidation();

        partial void OnAutoRetryIntervalMinutesChanged(int value)
            => SyncTextFromInt(value, text => AutoRetryIntervalText = text);

        partial void OnAutoRetryIntervalTextChanged(string value)
            => SyncIntFromText(value, parsed => AutoRetryIntervalMinutes = parsed);

        partial void OnLoggingIntervalSecondsChanged(int value) => ClearValidation();

        partial void OnLogRetentionDaysChanged(int value)
            => SyncTextFromInt(value, text => LogRetentionDaysText = text);

        partial void OnLogRetentionDaysTextChanged(string value)
            => SyncIntFromText(value, parsed => LogRetentionDays = parsed);

        partial void OnDisableAutoLogDeletionChanged(bool value) => ClearValidation();

        partial void OnBackupExportPathChanged(string value)
        {
            ClearValidation();
            ClearBackupStatus();
        }

        [RelayCommand(CanExecute = nameof(CanExportBackup))]
        private async Task ExportBackupAsync()
        {
            ClearBackupStatus();

            if (!TryValidateBackupExportPath(BackupExportPath, out var normalizedFolder, out var errorMessage))
            {
                HasBackupError = true;
                BackupStatusMessage = errorMessage;
                return;
            }

            if (_backupService is null)
            {
                HasBackupError = true;
                BackupStatusMessage = "Database backup service is unavailable.";
                return;
            }

            IsExportingBackup = true;
            try
            {
                var exportedPath = await _backupService.CreateBackupAsync(normalizedFolder);
                HasBackupSuccess = true;
                BackupStatusMessage = $"Backup exported to {exportedPath}";
            }
            catch (Exception exception)
            {
                HasBackupError = true;
                BackupStatusMessage = exception.Message;
            }
            finally
            {
                IsExportingBackup = false;
            }
        }

        [RelayCommand]
        private void Save()
        {
            if (!Validate(
                out var port,
                out var pollingIntervalMs,
                out var autoRetryIntervalMinutes,
                out var logRetentionDays,
                out var normalizedBackupPath))
            {
                return;
            }

            var current = _settingsService.Current;
            _settingsService.Save(current with
            {
                ModbusIpAddress = ModbusIpAddress.Trim(),
                ModbusPort = port,
                PollingIntervalMs = pollingIntervalMs,
                AutoRetryEnabled = AutoRetryEnabled,
                AutoRetryIntervalMinutes = autoRetryIntervalMinutes,
                LoggingIntervalSeconds = LoggingIntervalSeconds,
                LogRetentionDays = logRetentionDays,
                DisableAutoLogDeletion = DisableAutoLogDeletion,
                BackupExportPath = normalizedBackupPath
            });

            Saved?.Invoke(this, EventArgs.Empty);
        }

        private void ApplyModel(Settings settings)
        {
            RunWithoutSyncRecursion(() =>
            {
                ModbusIpAddress = settings.ModbusIpAddress;
                ModbusPort = settings.ModbusPort;
                ModbusPortText = settings.ModbusPort.ToString(CultureInfo.InvariantCulture);
                PollingIntervalMs = settings.PollingIntervalMs;
                PollingIntervalText = settings.PollingIntervalMs.ToString(CultureInfo.InvariantCulture);
                AutoRetryEnabled = settings.AutoRetryEnabled;
                AutoRetryIntervalMinutes = settings.AutoRetryIntervalMinutes;
                AutoRetryIntervalText = settings.AutoRetryIntervalMinutes.ToString(CultureInfo.InvariantCulture);
                LoggingIntervalSeconds = settings.LoggingIntervalSeconds;
                LogRetentionDays = settings.LogRetentionDays;
                LogRetentionDaysText = settings.LogRetentionDays.ToString(CultureInfo.InvariantCulture);
                DisableAutoLogDeletion = settings.DisableAutoLogDeletion;
                BackupExportPath = settings.BackupExportPath;
            });

            ValidationMessage = string.Empty;
            ClearBackupStatus();
        }

        private void RunWithoutSyncRecursion(Action action)
        {
            if (_isSyncingNumericText)
            {
                return;
            }

            _isSyncingNumericText = true;
            try
            {
                action();
            }
            finally
            {
                _isSyncingNumericText = false;
            }
        }

        private void SyncTextFromInt(int value, Action<string> assignText)
        {
            RunWithoutSyncRecursion(() => assignText(value.ToString(CultureInfo.InvariantCulture)));
            ClearValidation();
        }

        private void SyncIntFromText(string text, Action<int> assignInt)
        {
            RunWithoutSyncRecursion(() =>
            {
                if (int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    assignInt(parsed);
                }
            });
            ClearValidation();
        }

        private void ClearValidation()
        {
            if (!string.IsNullOrEmpty(ValidationMessage))
            {
                ValidationMessage = string.Empty;
            }
        }

        private void ClearBackupStatus()
        {
            HasBackupSuccess = false;
            HasBackupError = false;
            if (!string.IsNullOrEmpty(BackupStatusMessage))
            {
                BackupStatusMessage = string.Empty;
            }
        }

        private bool Validate(
            out int port,
            out int pollingIntervalMs,
            out int autoRetryIntervalMinutes,
            out int logRetentionDays,
            out string normalizedBackupPath)
        {
            port = 0;
            pollingIntervalMs = 0;
            autoRetryIntervalMinutes = 0;
            logRetentionDays = 0;
            normalizedBackupPath = string.Empty;

            if (!IPAddress.TryParse(ModbusIpAddress?.Trim(), out _))
            {
                ValidationMessage = "Enter a valid IPv4 or IPv6 address (e.g. 127.0.0.1).";
                return false;
            }

            if (!int.TryParse(ModbusPortText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out port)
                || port is < 1 or > 65535)
            {
                ValidationMessage = "PLC port must be a whole number between 1 and 65535.";
                return false;
            }

            if (!int.TryParse(PollingIntervalText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out pollingIntervalMs)
                || pollingIntervalMs is < 200 or > 500)
            {
                ValidationMessage = "Polling interval must be a whole number between 200 and 500 ms.";
                return false;
            }

            if (!int.TryParse(AutoRetryIntervalText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out autoRetryIntervalMinutes)
                || autoRetryIntervalMinutes is < MinAutoRetryMinutes or > MaxAutoRetryMinutes)
            {
                ValidationMessage = $"Auto-retry interval must be between {MinAutoRetryMinutes} and {MaxAutoRetryMinutes} minutes.";
                return false;
            }

            if (LoggingIntervalSeconds is < MinLoggingSeconds or > MaxLoggingSeconds)
            {
                ValidationMessage = $"Logging interval must be between {MinLoggingSeconds} and {MaxLoggingSeconds} seconds.";
                return false;
            }

            if (!int.TryParse(LogRetentionDaysText?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out logRetentionDays)
                || logRetentionDays < MinRetentionDays
                || logRetentionDays > MaxRetentionDays)
            {
                ValidationMessage = $"Log retention must be a whole number of at least {MinRetentionDays} day.";
                return false;
            }

            if (!TryValidateBackupExportPath(BackupExportPath, out normalizedBackupPath, out var backupPathError))
            {
                ValidationMessage = backupPathError;
                return false;
            }

            ValidationMessage = string.Empty;
            return true;
        }

        private static bool TryValidateBackupExportPath(
            string? rawPath,
            out string normalizedBackupPath,
            out string errorMessage)
        {
            normalizedBackupPath = string.Empty;
            errorMessage = string.Empty;

            var candidatePath = rawPath?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(candidatePath))
            {
                errorMessage = "Choose a backup export folder.";
                return false;
            }

            if (candidatePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathFullyQualified(candidatePath))
            {
                errorMessage = "Enter a valid, fully qualified backup folder path.";
                return false;
            }

            try
            {
                normalizedBackupPath = Path.GetFullPath(candidatePath);
                return true;
            }
            catch (Exception)
            {
                errorMessage = "Enter a valid, fully qualified backup folder path.";
                return false;
            }
        }
    }
}
