using Microsoft.Extensions.DependencyInjection;
using ScadaHmiWaterTank.Services;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Tests.Services;

public sealed class ServiceRegistrationTests
{
    [Fact]
    public async Task AddApplicationServices_ResolvesCoreServicesAndViewModels()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        await using var provider = services.BuildServiceProvider();

        Assert.IsType<DatabaseBackupService>(provider.GetRequiredService<IDatabaseBackupService>());
        Assert.IsType<DataLoggingService>(provider.GetRequiredService<IDataLoggingService>());
        Assert.IsType<TankMonitoringService>(provider.GetRequiredService<ITankMonitoringService>());
        Assert.IsType<MachineControlService>(provider.GetRequiredService<IMachineControlService>());
        Assert.IsType<AlarmManagementService>(provider.GetRequiredService<IAlarmManagementService>());

        var settingsFactory = provider.GetRequiredService<Func<SettingsViewModel>>();
        var firstSettings = settingsFactory();
        var secondSettings = settingsFactory();
        Assert.NotNull(firstSettings);
        Assert.NotSame(firstSettings, secondSettings);

        var mainViewModel = provider.GetRequiredService<MainViewModel>();
        Assert.Equal(
            ["tank", "machine", "fill-drain", "alarm", "trend", "rate-trend"],
            mainViewModel.Tiles.Select(tile => tile.Id));
    }
}
