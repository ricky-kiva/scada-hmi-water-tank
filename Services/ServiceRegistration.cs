using Microsoft.Extensions.DependencyInjection;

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
            services.AddSingleton<MainWindow>();

            return services;
        }
    }
}
