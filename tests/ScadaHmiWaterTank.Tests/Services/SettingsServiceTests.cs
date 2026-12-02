using System.IO;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.Tests.Services;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly string _settingsPath;

    public SettingsServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "ScadaHmiWaterTank.Tests", Guid.NewGuid().ToString("N"));
        _settingsPath = Path.Combine(_directory, "settings.json");
    }

    [Fact]
    public void Load_WhenFileMissing_ReturnsDefaults()
    {
        var service = new SettingsService(_settingsPath);

        var settings = service.Load();

        Assert.Equal("127.0.0.1", settings.ModbusIpAddress);
        Assert.Equal(502, settings.ModbusPort);
        Assert.False(File.Exists(_settingsPath));
    }

    [Fact]
    public void SaveThenLoad_RoundTripsAllFields()
    {
        var original = new Settings
        {
            ModbusIpAddress = "192.168.1.10",
            ModbusPort = 1502,
            UnitId = 7,
            PollingIntervalMs = 400,
            RequestTimeoutMs = 1500,
            BackupExportPath = @"D:\Backups\Tank",
            BentoLayout = ["tank-level", "alarm-status", "trend"]
        };

        new SettingsService(_settingsPath).Save(original);
        var loaded = new SettingsService(_settingsPath).Load();

        Assert.Equal(original.ModbusIpAddress, loaded.ModbusIpAddress);
        Assert.Equal(original.ModbusPort, loaded.ModbusPort);
        Assert.Equal(original.UnitId, loaded.UnitId);
        Assert.Equal(original.PollingIntervalMs, loaded.PollingIntervalMs);
        Assert.Equal(original.RequestTimeoutMs, loaded.RequestTimeoutMs);
        Assert.Equal(original.BackupExportPath, loaded.BackupExportPath);
        Assert.Equal(original.BentoLayout, loaded.BentoLayout);
    }

    [Fact]
    public void Load_WhenJsonMalformed_ReturnsDefaults()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_settingsPath, "{ not valid json");

        var settings = new SettingsService(_settingsPath).Load();

        Assert.Equal("127.0.0.1", settings.ModbusIpAddress);
        Assert.Equal(502, settings.ModbusPort);
    }

    [Fact]
    public void Load_WhenJsonContainsNulls_AppliesDefaults()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            _settingsPath,
            """{"ModbusIpAddress":null,"BackupExportPath":null,"BentoLayout":null}""");

        var settings = new SettingsService(_settingsPath).Load();

        Assert.Equal("127.0.0.1", settings.ModbusIpAddress);
        Assert.Equal(new Settings().BackupExportPath, settings.BackupExportPath);
        Assert.Empty(settings.BentoLayout);
    }

    [Fact]
    public async Task Save_ConcurrentCalls_PersistCleanlyWithoutFileLockFailure()
    {
        var service = new SettingsService(_settingsPath);

        var tasks = Enumerable.Range(1, 24).Select(index => Task.Run(() =>
        {
            service.Save(new Settings
            {
                ModbusPort = 1500 + index,
                PollingIntervalMs = 250
            });
            _ = service.Load();
        }));

        await Task.WhenAll(tasks);

        var final = service.Load();
        Assert.InRange(final.ModbusPort, 1501, 1524);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
