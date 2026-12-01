using System.IO;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Tests.Models;

public sealed class SettingsTests
{
    [Fact]
    public void Defaults_MatchContractConnectionPresets()
    {
        var settings = new Settings();

        Assert.Equal("127.0.0.1", settings.ModbusIpAddress);
        Assert.Equal(502, settings.ModbusPort);
        Assert.Equal((byte)1, settings.UnitId);
        Assert.Equal(250, settings.PollingIntervalMs);
        Assert.Equal(2000, settings.RequestTimeoutMs);
    }

    [Fact]
    public void DefaultBackupPath_IsWindowsDownloads()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");

        Assert.Equal(expected, new Settings().BackupExportPath);
    }

    [Fact]
    public void BentoLayout_StartsEmpty()
    {
        Assert.Empty(new Settings().BentoLayout);
    }
}
