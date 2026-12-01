using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Loads and persists user settings as JSON under the local application data folder.
    /// </summary>
    public interface ISettingsService
    {
        Settings Current { get; }

        Settings Load();

        void Save(Settings settings);
    }
}
