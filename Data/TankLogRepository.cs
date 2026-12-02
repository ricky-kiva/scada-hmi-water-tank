using System.Globalization;
using Microsoft.Data.Sqlite;
using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Data
{
    /// <summary>
    /// SQLite implementation of the six-field tank history table. All values are parameterized.
    /// </summary>
    public sealed class TankLogRepository : ITankLogRepository
    {
        private readonly string _connectionString;

        public TankLogRepository(string databasePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();
        }

        public async Task InsertAsync(TankLogEntry entry, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(entry);

            try
            {
                await using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                await using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    INSERT INTO TankLog (Timestamp, TankLevel, FillCommand, DrainCommand, TankFault, AlarmActive)
                    VALUES ($timestamp, $tankLevel, $fillCommand, $drainCommand, $tankFault, $alarmActive);
                    """;
                command.Parameters.AddWithValue("$timestamp", ToStorageTimestamp(entry.Timestamp));
                command.Parameters.AddWithValue("$tankLevel", entry.TankLevel);
                command.Parameters.AddWithValue("$fillCommand", entry.FillCommand);
                command.Parameters.AddWithValue("$drainCommand", entry.DrainCommand);
                command.Parameters.AddWithValue("$tankFault", entry.TankFault);
                command.Parameters.AddWithValue("$alarmActive", entry.AlarmActive);

                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (SqliteException exception)
            {
                throw new DatabaseOperationException("Failed to insert a tank history row.", exception);
            }
        }

        public async Task<IReadOnlyList<TankLogEntry>> QueryAsync(
            DateTimeOffset from,
            DateTimeOffset to,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                await using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    SELECT Timestamp, TankLevel, FillCommand, DrainCommand, TankFault, AlarmActive
                    FROM TankLog
                    WHERE Timestamp >= $from AND Timestamp <= $to
                    ORDER BY Timestamp ASC;
                    """;
                command.Parameters.AddWithValue("$from", ToStorageTimestamp(from));
                command.Parameters.AddWithValue("$to", ToStorageTimestamp(to));

                var entries = new List<TankLogEntry>();
                await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    entries.Add(new TankLogEntry(
                        DateTimeOffset.Parse(
                            reader.GetString(0),
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.RoundtripKind),
                        reader.GetDouble(1),
                        reader.GetDouble(2),
                        reader.GetDouble(3),
                        reader.GetBoolean(4),
                        reader.GetBoolean(5)));
                }

                return entries;
            }
            catch (SqliteException exception)
            {
                throw new DatabaseOperationException("Failed to query the tank history table.", exception);
            }
        }

        public async Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default)
        {
            try
            {
                await using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                await using var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM TankLog WHERE Timestamp < $cutoff;";
                command.Parameters.AddWithValue("$cutoff", ToStorageTimestamp(cutoff));

                return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (SqliteException exception)
            {
                throw new DatabaseOperationException("Failed to prune expired tank history rows.", exception);
            }
        }

        private static string ToStorageTimestamp(DateTimeOffset value)
        {
            return value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        }
    }
}
