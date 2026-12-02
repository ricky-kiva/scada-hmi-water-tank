using System.Diagnostics;
using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using ScadaHmiWaterTank.Common;

namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Exports a consistent point-in-time copy of the SQLite tank history database using SQLite's online backup API.
    /// </summary>
    public sealed class DatabaseBackupService : IDatabaseBackupService, IDisposable
    {
        private const int BusyTimeoutMilliseconds = 5000;
        private static readonly TimeSpan BackupRetryBudget = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan BackupRetryDelay = TimeSpan.FromMilliseconds(25);
        private const int SqliteBusyErrorCode = 5;
        private const int SqliteLockedErrorCode = 6;

        private readonly string _sourceDatabasePath;
        private readonly TimeProvider _timeProvider;
        private readonly SemaphoreSlim _backupLock = new(1, 1);
        private bool _disposed;

        public DatabaseBackupService(string sourceDatabasePath)
            : this(sourceDatabasePath, TimeProvider.System)
        {
        }

        internal DatabaseBackupService(string sourceDatabasePath, TimeProvider timeProvider)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceDatabasePath);
            ArgumentNullException.ThrowIfNull(timeProvider);

            _sourceDatabasePath = Path.GetFullPath(sourceDatabasePath);
            _timeProvider = timeProvider;
        }

        public async Task<string> CreateBackupAsync(string destinationFolder, CancellationToken cancellationToken = default)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            cancellationToken.ThrowIfCancellationRequested();

            var normalizedFolder = ValidateAndNormalizeFolder(destinationFolder);
            if (!File.Exists(_sourceDatabasePath))
            {
                throw new BackupOperationException("No tank history database exists to back up yet.");
            }

            await _backupLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            string? destinationPath = null;
            try
            {
                return await Task.Run(() =>
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (File.Exists(normalizedFolder))
                    {
                        throw new BackupOperationException($"Backup destination '{normalizedFolder}' is a file, not a folder.");
                    }

                    Directory.CreateDirectory(normalizedFolder);

                    var startedAt = Stopwatch.GetTimestamp();
                    while (true)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        destinationPath = BuildUniqueBackupPath(normalizedFolder, _timeProvider.GetLocalNow());

                        try
                        {
                            ExecuteBackup(destinationPath, cancellationToken);
                            return destinationPath;
                        }
                        catch (SqliteException exception) when (
                            IsTransientLockError(exception)
                            && Stopwatch.GetElapsedTime(startedAt) < BackupRetryBudget)
                        {
                            TryDeletePartialFile(destinationPath);
                            destinationPath = null;
                            WaitForRetry(cancellationToken);
                        }
                    }
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                TryDeletePartialFile(destinationPath);
                throw;
            }
            catch (BackupOperationException)
            {
                TryDeletePartialFile(destinationPath);
                throw;
            }
            catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                TryDeletePartialFile(destinationPath);
                throw new BackupOperationException($"Failed to export database backup: {exception.Message}", exception);
            }
            finally
            {
                _backupLock.Release();
            }
        }

        private void ExecuteBackup(string destinationPath, CancellationToken cancellationToken)
        {
            var sourceConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = _sourceDatabasePath,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false,
                DefaultTimeout = 5
            }.ToString();

            var destinationConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = destinationPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            }.ToString();

            using var sourceConnection = new SqliteConnection(sourceConnectionString);
            using var destinationConnection = new SqliteConnection(destinationConnectionString);

            sourceConnection.Open();
            ConfigureBusyTimeout(sourceConnection);
            cancellationToken.ThrowIfCancellationRequested();

            destinationConnection.Open();
            cancellationToken.ThrowIfCancellationRequested();

            sourceConnection.BackupDatabase(destinationConnection);
        }

        private static void ConfigureBusyTimeout(SqliteConnection connection)
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA busy_timeout = {BusyTimeoutMilliseconds};";
            command.ExecuteNonQuery();
        }

        private static bool IsTransientLockError(SqliteException exception)
        {
            return exception.SqliteErrorCode is SqliteBusyErrorCode or SqliteLockedErrorCode;
        }

        private static void WaitForRetry(CancellationToken cancellationToken)
        {
            if (cancellationToken.CanBeCanceled)
            {
                cancellationToken.WaitHandle.WaitOne(BackupRetryDelay);
                cancellationToken.ThrowIfCancellationRequested();
                return;
            }

            Thread.Sleep(BackupRetryDelay);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _backupLock.Dispose();
        }

        private static string ValidateAndNormalizeFolder(string destinationFolder)
        {
            var trimmed = destinationFolder?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                throw new BackupOperationException("Choose a backup export folder before exporting.");
            }

            if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Path.IsPathFullyQualified(trimmed))
            {
                throw new BackupOperationException("Enter a valid, fully qualified backup export folder path.");
            }

            try
            {
                return Path.GetFullPath(trimmed);
            }
            catch (Exception exception)
            {
                throw new BackupOperationException("Enter a valid, fully qualified backup export folder path.", exception);
            }
        }

        private static string BuildUniqueBackupPath(string folder, DateTimeOffset timestamp)
        {
            var stamp = timestamp.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var candidate = Path.Combine(folder, $"tank-history-backup-{stamp}.db");
            if (!File.Exists(candidate))
            {
                return candidate;
            }

            for (var suffix = 1; ; suffix++)
            {
                candidate = Path.Combine(folder, $"tank-history-backup-{stamp}-{suffix}.db");
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        private static void TryDeletePartialFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
