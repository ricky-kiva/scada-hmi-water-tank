using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using ScadaHmiWaterTank.Common;

namespace ScadaHmiWaterTank.Data
{
    /// <summary>
    /// Creates and migrates the local SQLite schema. Initialization is idempotent.
    /// </summary>
    public sealed class DatabaseInitializer : IDatabaseInitializer
    {
        public const int CurrentSchemaVersion = 1;

        private readonly string _connectionString;
        private readonly string? _directory;

        public DatabaseInitializer(string databasePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();
            _directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        }

        public async Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                if (!string.IsNullOrEmpty(_directory))
                {
                    Directory.CreateDirectory(_directory);
                }

                await using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

                await ExecuteNonTransactionPragmaAsync(connection, "PRAGMA journal_mode = WAL;", cancellationToken)
                    .ConfigureAwait(false);
                await ExecuteNonTransactionPragmaAsync(connection, "PRAGMA synchronous = NORMAL;", cancellationToken)
                    .ConfigureAwait(false);

                using var transaction = connection.BeginTransaction();

                await ExecuteAsync(
                    connection,
                    transaction,
                    """
                    CREATE TABLE IF NOT EXISTS SchemaVersion (
                        Version INTEGER NOT NULL PRIMARY KEY,
                        AppliedAt TEXT NOT NULL
                    );
                    """,
                    cancellationToken).ConfigureAwait(false);

                var version = await GetSchemaVersionAsync(connection, transaction, cancellationToken)
                    .ConfigureAwait(false);

                if (version > CurrentSchemaVersion)
                {
                    throw new DatabaseOperationException(
                        $"Database schema version {version} is newer than supported version {CurrentSchemaVersion}.");
                }

                if (version < 1)
                {
                    await ApplyVersion1Async(connection, transaction, cancellationToken).ConfigureAwait(false);
                }

                transaction.Commit();
            }
            catch (SqliteException exception)
            {
                throw new DatabaseOperationException("Failed to initialize the SQLite database.", exception);
            }
        }

        private static async Task ApplyVersion1Async(
            SqliteConnection connection,
            SqliteTransaction transaction,
            CancellationToken cancellationToken)
        {
            await ExecuteAsync(
                connection,
                transaction,
                """
                CREATE TABLE IF NOT EXISTS TankLog (
                    Timestamp TEXT NOT NULL,
                    TankLevel REAL NOT NULL,
                    FillCommand REAL NOT NULL,
                    DrainCommand REAL NOT NULL,
                    TankFault INTEGER NOT NULL,
                    AlarmActive INTEGER NOT NULL
                );
                """,
                cancellationToken).ConfigureAwait(false);

            await ExecuteAsync(
                connection,
                transaction,
                "CREATE INDEX IF NOT EXISTS IX_TankLog_Timestamp ON TankLog (Timestamp);",
                cancellationToken).ConfigureAwait(false);

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                "INSERT OR IGNORE INTO SchemaVersion (Version, AppliedAt) VALUES ($version, $appliedAt);";
            command.Parameters.AddWithValue("$version", CurrentSchemaVersion);
            command.Parameters.AddWithValue(
                "$appliedAt",
                DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        private static async Task<int> GetSchemaVersionAsync(
            SqliteConnection connection,
            SqliteTransaction transaction,
            CancellationToken cancellationToken)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT COALESCE(MAX(Version), 0) FROM SchemaVersion;";

            var result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return Convert.ToInt32(result, CultureInfo.InvariantCulture);
        }

        private static async Task ExecuteAsync(
            SqliteConnection connection,
            SqliteTransaction transaction,
            string sql,
            CancellationToken cancellationToken)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        private static async Task ExecuteNonTransactionPragmaAsync(
            SqliteConnection connection,
            string sql,
            CancellationToken cancellationToken)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
