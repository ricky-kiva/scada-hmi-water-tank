using System.Windows;
using Microsoft.Win32;

namespace ScadaHmiWaterTank.Services
{
    public sealed class ThemeService : IThemeService
    {
        private const string PersonalizeSubKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string FluentLightUri = "pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Light.xaml";
        private const string FluentDarkUri = "pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Dark.xaml";
        private const string ColorsLightUri = "Themes/Colors.Light.xaml";
        private const string ColorsDarkUri = "Themes/Colors.Dark.xaml";

        public bool IsDarkTheme { get; private set; }

        public event EventHandler<bool>? ThemeChanged;

        public bool IsSystemDarkTheme()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(PersonalizeSubKey);
                return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void ApplyTheme(bool isDark)
        {
            IsDarkTheme = isDark;

            var app = Application.Current;
            if (app is not null)
            {
                var fluentUri = new Uri(isDark ? FluentDarkUri : FluentLightUri, UriKind.Absolute);
                var colorsUri = new Uri(isDark ? ColorsDarkUri : ColorsLightUri, UriKind.Relative);

                ReplaceDictionary(
                    app.Resources.MergedDictionaries,
                    source => source.Contains("PresentationFramework.Fluent", StringComparison.OrdinalIgnoreCase),
                    fluentUri);
                ReplaceDictionary(
                    app.Resources.MergedDictionaries,
                    source => source.Contains("Themes/Colors.", StringComparison.OrdinalIgnoreCase),
                    colorsUri);
            }

            ThemeChanged?.Invoke(this, isDark);
        }

        private static void ReplaceDictionary(
            IList<ResourceDictionary> dictionaries,
            Func<string, bool> predicate,
            Uri replacementUri)
        {
            for (var index = 0; index < dictionaries.Count; index++)
            {
                var source = dictionaries[index].Source?.ToString();
                if (source is not null && predicate(source))
                {
                    dictionaries[index] = new ResourceDictionary { Source = replacementUri };
                    return;
                }
            }

            dictionaries.Add(new ResourceDictionary { Source = replacementUri });
        }
    }
}
