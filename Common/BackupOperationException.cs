namespace ScadaHmiWaterTank.Common
{
    /// <summary>
    /// Raised when a database backup export fails.
    /// </summary>
    public sealed class BackupOperationException : Exception
    {
        public BackupOperationException(string message)
            : base(message)
        {
        }

        public BackupOperationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
