using Microsoft.Extensions.DependencyInjection;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Composition root registrations shared by the application and future tests.
    /// </summary>
    public static class ServiceRegistration
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddSingleton<ISettingsService>(_ => new SettingsService());
            services.AddSingleton<IUiDispatcher, WpfUiDispatcher>();

            services.AddTransient<SettingsViewModel>();
            services.AddSingleton<Func<SettingsViewModel>>(
                provider => () => provider.GetRequiredService<SettingsViewModel>());

            services.AddSingleton<MainViewModel>();
            services.AddSingleton<MainWindow>();

            return services;
        }
    }
}
