namespace ScadaHmiWaterTank.Common
{
    /// <summary>
    /// Raised when the periodic snapshot logger fails.
    /// </summary>
    public sealed class DataLoggingException : Exception
    {
        public DataLoggingException(string message)
            : base(message)
        {
        }

        public DataLoggingException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
