using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.ViewModels
{
    public sealed partial class SettingsViewModel : ObservableObject
    {
        private readonly ISettingsService _settingsService;

        public SettingsViewModel(ISettingsService settingsService)
        {
            ArgumentNullException.ThrowIfNull(settingsService);
            _settingsService = settingsService;
            Reload();
        }

        [ObservableProperty]
        private string _modbusIpAddress = "127.0.0.1";

        [ObservableProperty]
        private int _modbusPort = 502;

        [ObservableProperty]
        private int _pollingIntervalMs = 250;

        [ObservableProperty]
        private string _backupExportPath = string.Empty;

        [ObservableProperty]
        private string _validationMessage = string.Empty;

        public event EventHandler? Saved;

        public void Reload()
        {
            var settings = _settingsService.Load();
            ModbusIpAddress = settings.ModbusIpAddress;
            ModbusPort = settings.ModbusPort;
            PollingIntervalMs = settings.PollingIntervalMs;
            BackupExportPath = settings.BackupExportPath;
            ValidationMessage = string.Empty;
        }

        [RelayCommand]
        private void Save()
        {
            if (!Validate())
            {
                return;
            }

            var current = _settingsService.Current;
            _settingsService.Save(current with
            {
                ModbusIpAddress = ModbusIpAddress.Trim(),
                ModbusPort = ModbusPort,
                PollingIntervalMs = PollingIntervalMs,
                BackupExportPath = BackupExportPath.Trim()
            });

            Saved?.Invoke(this, EventArgs.Empty);
        }

        private bool Validate()
        {
            if (!IPAddress.TryParse(ModbusIpAddress?.Trim(), out _))
            {
                ValidationMessage = "Enter a valid IP address.";
                return false;
            }

            if (ModbusPort is < 1 or > 65535)
            {
                ValidationMessage = "Port must be between 1 and 65535.";
                return false;
            }

            if (PollingIntervalMs is < 200 or > 500)
            {
                ValidationMessage = "Polling interval must be between 200 and 500 ms.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(BackupExportPath))
            {
                ValidationMessage = "Choose a backup export folder.";
                return false;
            }

            ValidationMessage = string.Empty;
            return true;
        }
    }
}
