namespace ScadaHmiWaterTank.Common
{
    /// <summary>
    /// Raised when the Modbus TCP client cannot connect, read, or write.
    /// </summary>
    public sealed class ModbusCommunicationException : Exception
    {
        public ModbusCommunicationException(string message)
            : base(message)
        {
        }

        public ModbusCommunicationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
