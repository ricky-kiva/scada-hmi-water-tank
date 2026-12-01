using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Presents PLC-owned alarm and fault state to the UI.
    /// </summary>
    public interface IAlarmManagementService
    {
        AlarmState CurrentAlarm { get; }

        event EventHandler<AlarmState>? AlarmChanged;
    }
}
