namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Applies and reports Light/Dark Fluent theme changes across the WPF application.
    /// </summary>
    public interface IThemeService
    {
        bool IsDarkTheme { get; }

        event EventHandler<bool>? ThemeChanged;

        bool IsSystemDarkTheme();

        void ApplyTheme(bool isDark);
    }
}
