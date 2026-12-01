namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Gives command services access to the currently connected Modbus client without
    /// duplicating connection ownership.
    /// </summary>
    public interface IModbusConnectionProvider
    {
        IModbusCommunicationService? Current { get; }
    }

    internal sealed class ModbusConnectionProvider : IModbusConnectionProvider
    {
        public IModbusCommunicationService? Current { get; set; }
    }
}
