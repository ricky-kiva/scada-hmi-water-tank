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
            if (_serviceProvider is { } serviceProvider)
            {
                _serviceProvider = null;
                try
                {
                    Task.Run(async () =>
                    {
                        try
                        {
                            var mainViewModel = serviceProvider.GetService<MainViewModel>();
                            if (mainViewModel is not null)
                            {
                                await mainViewModel.ShutdownAsync().ConfigureAwait(false);
                            }
                        }
                        finally
                        {
                            await serviceProvider.DisposeAsync().ConfigureAwait(false);
                        }
                    }).Wait(TimeSpan.FromSeconds(5));
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Debug.WriteLine($"Shutdown failed: {exception}");
                }
            }

            base.OnExit(e);
        }
    }
}
