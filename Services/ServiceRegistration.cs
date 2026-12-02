using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Modbus;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Composition root registrations shared by the application and tests.
    /// </summary>
    public static class ServiceRegistration
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddSingleton<ISettingsService>(_ => new SettingsService());
            services.AddSingleton<IThemeService, ThemeService>();
            services.AddSingleton<IUiDispatcher, WpfUiDispatcher>();

            services.AddSingleton<ModbusConnectionProvider>();
            services.AddSingleton<IModbusConnectionProvider>(
                provider => provider.GetRequiredService<ModbusConnectionProvider>());
            services.AddSingleton<ITankMonitoringService>(
                provider => new TankMonitoringService(
                    provider.GetRequiredService<ISettingsService>(),
                    options => new ModbusCommunicationService(options),
                    provider.GetRequiredService<ModbusConnectionProvider>()));
            services.AddSingleton<IMachineControlService>(
                provider => new MachineControlService(
                    provider.GetRequiredService<IModbusConnectionProvider>()));
            services.AddSingleton<IAlarmManagementService>(
                provider => new AlarmManagementService(
                    provider.GetRequiredService<ITankMonitoringService>()));

            services.AddSingleton<IDatabaseInitializer>(
                _ => new DatabaseInitializer(DatabasePaths.Default));
            services.AddSingleton<ITankLogRepository>(
                _ => new TankLogRepository(DatabasePaths.Default));
            services.AddSingleton<IDatabaseBackupService>(
                _ => new DatabaseBackupService(DatabasePaths.Default));
            services.AddSingleton<IDataLoggingService>(
                provider => new DataLoggingService(
                    provider.GetRequiredService<ITankMonitoringService>(),
                    provider.GetRequiredService<ITankLogRepository>(),
                    provider.GetRequiredService<ISettingsService>()));

            services.AddSingleton<BentoTileViewModel>(
                provider => new TankLevelViewModel(
                    provider.GetRequiredService<ITankMonitoringService>(),
                    provider.GetRequiredService<IUiDispatcher>()));
            services.AddSingleton<BentoTileViewModel>(
                provider => new MachineControlViewModel(
                    provider.GetRequiredService<IMachineControlService>(),
                    provider.GetRequiredService<ITankMonitoringService>(),
                    provider.GetRequiredService<IUiDispatcher>()));
            services.AddSingleton<BentoTileViewModel>(
                provider => new FillDrainViewModel(
                    provider.GetRequiredService<IMachineControlService>(),
                    provider.GetRequiredService<ITankMonitoringService>(),
                    provider.GetRequiredService<IUiDispatcher>()));
            services.AddSingleton<BentoTileViewModel>(
                provider => new AlarmStatusViewModel(
                    provider.GetRequiredService<IMachineControlService>(),
                    provider.GetRequiredService<ITankMonitoringService>(),
                    provider.GetRequiredService<IUiDispatcher>()));
            services.AddSingleton<BentoTileViewModel>(
                provider => new TrendViewModel(
                    provider.GetRequiredService<ITankLogRepository>(),
                    provider.GetRequiredService<ITankMonitoringService>(),
                    provider.GetRequiredService<IUiDispatcher>()));
            services.AddSingleton<BentoTileViewModel>(
                provider => new RateOfChangeTrendViewModel(
                    provider.GetRequiredService<ITankMonitoringService>(),
                    provider.GetRequiredService<IUiDispatcher>()));

            services.AddSingleton<Action<string>>(_ => LaunchHttpsUrl);
            services.AddTransient(
                provider => new SettingsViewModel(
                    provider.GetRequiredService<ISettingsService>(),
                    provider.GetRequiredService<IDatabaseBackupService>(),
                    provider.GetRequiredService<Action<string>>()));
            services.AddSingleton<Func<SettingsViewModel>>(
                provider => () => provider.GetRequiredService<SettingsViewModel>());
            services.AddSingleton<MainViewModel>();
            services.AddSingleton<MainWindow>();

            return services;
        }

        private static void LaunchHttpsUrl(string url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri)
                && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
        }
    }
}
