namespace ScadaHmiWaterTank.Common
{
    /// <summary>
    /// Raised when a SQLite operation fails.
    /// </summary>
    public sealed class DatabaseOperationException : Exception
    {
        public DatabaseOperationException(string message)
            : base(message)
        {
        }

        public DatabaseOperationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
