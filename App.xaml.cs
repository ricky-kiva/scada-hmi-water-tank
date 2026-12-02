using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ScadaHmiWaterTank.Services;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank
{
    public partial class App : Application
    {
        private ServiceProvider? _serviceProvider;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var services = new ServiceCollection();
            services.AddApplicationServices();
            _serviceProvider = services.BuildServiceProvider();

            var settings = _serviceProvider.GetRequiredService<ISettingsService>().Load();
            var themeService = _serviceProvider.GetRequiredService<IThemeService>();
            themeService.ApplyTheme(settings.IsDarkTheme ?? themeService.IsSystemDarkTheme());

            _serviceProvider.GetRequiredService<MainWindow>().Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_serviceProvider is not null)
            {
                try
                {
                    _serviceProvider.GetService<MainViewModel>()?
                        .ShutdownAsync()
                        .GetAwaiter()
                        .GetResult();
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Debug.WriteLine($"Shutdown failed: {exception}");
                }
            }

            _serviceProvider?.Dispose();
            base.OnExit(e);
        }
    }
}
