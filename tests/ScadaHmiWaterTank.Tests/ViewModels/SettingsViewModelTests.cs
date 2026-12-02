using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Tests.ViewModels;

public sealed class SettingsViewModelTests
{
    private readonly FakeSettingsService _settings = new();

    [Fact]
    public void Constructor_LoadsCurrentSettings()
    {
        _settings.Current = new Settings
        {
            ModbusIpAddress = "10.0.0.5",
            ModbusPort = 1502,
            PollingIntervalMs = 400,
            BackupExportPath = @"D:\Backups"
        };

        var viewModel = new SettingsViewModel(_settings);

        Assert.Equal("10.0.0.5", viewModel.ModbusIpAddress);
        Assert.Equal(1502, viewModel.ModbusPort);
        Assert.Equal(400, viewModel.PollingIntervalMs);
        Assert.Equal(@"D:\Backups", viewModel.BackupExportPath);
        Assert.Empty(viewModel.ValidationMessage);
    }

    [Fact]
    public void Save_ValidValues_PersistsAndPreservesLayout()
    {
        _settings.Current = new Settings
        {
            UnitId = 3,
            RequestTimeoutMs = 1800,
            BentoLayout = ["tank", "trend"]
        };
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "192.168.0.10",
            ModbusPort = 1502,
            PollingIntervalMs = 350,
            BackupExportPath = @"D:\Exports"
        };
        var saved = false;
        viewModel.Saved += (_, _) => saved = true;

        viewModel.SaveCommand.Execute(null);

        Assert.True(saved);
        Assert.Equal("192.168.0.10", _settings.Current.ModbusIpAddress);
        Assert.Equal(1502, _settings.Current.ModbusPort);
        Assert.Equal(350, _settings.Current.PollingIntervalMs);
        Assert.Equal(@"D:\Exports", _settings.Current.BackupExportPath);
        Assert.Equal((byte)3, _settings.Current.UnitId);
        Assert.Equal(1800, _settings.Current.RequestTimeoutMs);
        Assert.Equal(["tank", "trend"], _settings.Current.BentoLayout);
    }

    [Theory]
    [InlineData("", "valid")]
    [InlineData("not-an-ip", "valid")]
    [InlineData("127.0.0.1", "")]
    [InlineData("127.0.0.1", "0")]
    [InlineData("127.0.0.1", "70000")]
    public void Save_InvalidIpPortOrPoll_DoesNotPersist(string ip, string scenario)
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = ip,
            ModbusPort = scenario == "" ? 0 : scenario == "70000" ? 70000 : 502,
            PollingIntervalMs = scenario == "250" ? 250 : 100
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(0, _settings.SaveCount);
        Assert.NotEmpty(viewModel.ValidationMessage);
    }

    [Theory]
    [InlineData(199)]
    [InlineData(501)]
    public void Save_PollOutsideContractRange_DoesNotPersist(int pollingIntervalMs)
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "127.0.0.1",
            ModbusPort = 502,
            PollingIntervalMs = pollingIntervalMs
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(0, _settings.SaveCount);
        Assert.Contains("200", viewModel.ValidationMessage);
    }

    [Fact]
    public void Save_EmptyBackupPath_DoesNotPersist()
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "127.0.0.1",
            ModbusPort = 502,
            PollingIntervalMs = 250,
            BackupExportPath = " "
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(0, _settings.SaveCount);
        Assert.NotEmpty(viewModel.ValidationMessage);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("70000")]
    public void Save_InvalidPortText_DoesNotPersistAndShowsValidationMessage(string portText)
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "127.0.0.1",
            ModbusPortText = portText,
            PollingIntervalText = "250",
            BackupExportPath = @"D:\Exports"
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(0, _settings.SaveCount);
        Assert.Contains("port", viewModel.ValidationMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("fast")]
    [InlineData("199")]
    public void Save_InvalidPollingIntervalText_DoesNotPersistAndShowsValidationMessage(string pollingText)
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "127.0.0.1",
            ModbusPortText = "502",
            PollingIntervalText = pollingText,
            BackupExportPath = @"D:\Exports"
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(0, _settings.SaveCount);
        Assert.Contains("200", viewModel.ValidationMessage);
    }

    [Fact]
    public void Save_ValidTextInputs_UpdatesNumericPropertiesAndPersists()
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "10.1.2.3",
            ModbusPortText = "1502",
            PollingIntervalText = "300",
            BackupExportPath = @"D:\Exports"
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(1, _settings.SaveCount);
        Assert.Equal(1502, viewModel.ModbusPort);
        Assert.Equal(300, viewModel.PollingIntervalMs);
        Assert.Equal(1502, _settings.Current.ModbusPort);
        Assert.Equal(300, _settings.Current.PollingIntervalMs);
    }

    [Fact]
    public void Save_InvalidPathCharacters_DoesNotPersist()
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "127.0.0.1",
            ModbusPortText = "502",
            PollingIntervalText = "250",
            BackupExportPath = "bad\0path"
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(0, _settings.SaveCount);
        Assert.NotEmpty(viewModel.ValidationMessage);
    }

    [Fact]
    public void Constructor_LoadsAutoRetryAndLoggingDefaults()
    {
        var viewModel = new SettingsViewModel(_settings);

        Assert.True(viewModel.AutoRetryEnabled);
        Assert.Equal(120, viewModel.AutoRetryIntervalSeconds);
        Assert.Equal(10, viewModel.LoggingIntervalSeconds);
    }

    [Fact]
    public void Save_PersistsAutoRetryAndLoggingIntervals()
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "127.0.0.1",
            ModbusPortText = "502",
            PollingIntervalText = "250",
            BackupExportPath = @"D:\Exports",
            AutoRetryEnabled = false,
            AutoRetryIntervalText = "45",
            LoggingIntervalSeconds = 30
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(1, _settings.SaveCount);
        Assert.False(_settings.Current.AutoRetryEnabled);
        Assert.Equal(45, _settings.Current.AutoRetryIntervalSeconds);
        Assert.Equal(30, _settings.Current.LoggingIntervalSeconds);
    }

    [Theory]
    [InlineData("4", 10)]
    [InlineData("3601", 10)]
    [InlineData("abc", 10)]
    [InlineData("120", 9)]
    [InlineData("120", 61)]
    public void Save_InvalidAutoRetryOrLoggingInterval_DoesNotPersist(string retryText, int loggingSeconds)
    {
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "127.0.0.1",
            ModbusPortText = "502",
            PollingIntervalText = "250",
            BackupExportPath = @"D:\Exports",
            AutoRetryEnabled = true,
            AutoRetryIntervalText = retryText,
            LoggingIntervalSeconds = loggingSeconds
        };

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(0, _settings.SaveCount);
        Assert.NotEmpty(viewModel.ValidationMessage);
    }

    [Fact]
    public void ResetCommand_RestoresContractDefaultsWithoutSaving()
    {
        var defaults = new Settings();
        var viewModel = new SettingsViewModel(_settings)
        {
            ModbusIpAddress = "10.0.0.9",
            ModbusPortText = "1502",
            PollingIntervalText = "400",
            BackupExportPath = @"D:\Custom",
            AutoRetryEnabled = false,
            AutoRetryIntervalText = "30",
            LoggingIntervalSeconds = 45,
            ValidationMessage = "stale"
        };

        viewModel.ResetCommand.Execute(null);

        Assert.Equal(defaults.ModbusIpAddress, viewModel.ModbusIpAddress);
        Assert.Equal(defaults.ModbusPort, viewModel.ModbusPort);
        Assert.Equal(defaults.PollingIntervalMs, viewModel.PollingIntervalMs);
        Assert.Equal(defaults.BackupExportPath, viewModel.BackupExportPath);
        Assert.True(viewModel.AutoRetryEnabled);
        Assert.Equal(120, viewModel.AutoRetryIntervalSeconds);
        Assert.Equal(10, viewModel.LoggingIntervalSeconds);
        Assert.Empty(viewModel.ValidationMessage);
        Assert.Equal(0, _settings.SaveCount);
    }
}
