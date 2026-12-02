using System.IO;
using Microsoft.Data.Sqlite;
using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;
using ScadaHmiWaterTank.Tests.Modbus;

namespace ScadaHmiWaterTank.Tests.Services;

public sealed class DatabaseBackupServiceTests : IAsyncLifetime
{
    private readonly string _rootDirectory;
    private readonly string _sourceDatabasePath;
    private readonly string _exportDirectory;

    public DatabaseBackupServiceTests()
    {
        _rootDirectory = Path.Combine(Path.GetTempPath(), "ScadaHmiWaterTank.Tests", Guid.NewGuid().ToString("N"));
        _sourceDatabasePath = Path.Combine(_rootDirectory, "source", "tank-history.db");
        _exportDirectory = Path.Combine(_rootDirectory, "exports");
    }

    public async Task InitializeAsync()
    {
        await new DatabaseInitializer(_sourceDatabasePath).InitializeAsync();
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_rootDirectory))
        {
            Directory.Delete(_rootDirectory, recursive: true);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task CreateBackupAsync_ExportsValidSqliteDatabaseWithAllRows()
    {
        var repository = new TankLogRepository(_sourceDatabasePath);
        var start = new DateTimeOffset(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        var first = new TankLogEntry(start, 45.5, 25.0, 0.0, false, false);
        var second = new TankLogEntry(start.AddSeconds(10), 86.2, 0.0, 40.0, true, true);
        await repository.InsertAsync(first);
        await repository.InsertAsync(second);

        var clock = new FakeTimeProvider();
        var service = new DatabaseBackupService(_sourceDatabasePath, clock);

        var backupPath = await service.CreateBackupAsync(_exportDirectory);

        Assert.True(File.Exists(backupPath));
        Assert.Equal(Path.GetFullPath(_exportDirectory), Path.GetDirectoryName(backupPath));
        Assert.EndsWith(".db", backupPath, StringComparison.OrdinalIgnoreCase);

        var backupRepository = new TankLogRepository(backupPath);
        var rows = await backupRepository.QueryAsync(start.AddMinutes(-1), start.AddMinutes(5));
        Assert.Equal([first, second], rows);
    }

    [Fact]
    public async Task CreateBackupAsync_SameSecondRepeatedCalls_GenerateUniqueFilesWithoutOverwriting()
    {
        var repository = new TankLogRepository(_sourceDatabasePath);
        await repository.InsertAsync(new TankLogEntry(DateTimeOffset.UtcNow, 50.0, 10.0, 0.0, false, false));

        var clock = new FakeTimeProvider();
        var service = new DatabaseBackupService(_sourceDatabasePath, clock);

        var firstBackup = await service.CreateBackupAsync(_exportDirectory);
        var secondBackup = await service.CreateBackupAsync(_exportDirectory);

        Assert.NotEqual(firstBackup, secondBackup);
        Assert.True(File.Exists(firstBackup));
        Assert.True(File.Exists(secondBackup));
    }

    [Fact]
    public async Task CreateBackupAsync_DuringConcurrentInserts_ProducesConsistentBackup()
    {
        var repository = new TankLogRepository(_sourceDatabasePath);
        var baseTime = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
        for (var i = 0; i < 5; i++)
        {
            await repository.InsertAsync(new TankLogEntry(baseTime.AddSeconds(i), 20.0 + i, 10.0, 0.0, false, false));
        }

        using var service = new DatabaseBackupService(_sourceDatabasePath);
        using var cts = new CancellationTokenSource();

        var writerTask = Task.Run(async () =>
        {
            for (var i = 5; i < 45 && !cts.Token.IsCancellationRequested; i++)
            {
                await repository.InsertAsync(
                    new TankLogEntry(baseTime.AddSeconds(i), 20.0 + i, 15.0, 5.0, false, false),
                    cts.Token);
                await Task.Delay(5, cts.Token);
            }
        });

        string firstBackup;
        string secondBackup;
        try
        {
            firstBackup = await service.CreateBackupAsync(_exportDirectory);
            await Task.Delay(30);
            secondBackup = await service.CreateBackupAsync(_exportDirectory);
            await writerTask;
        }
        finally
        {
            cts.Cancel();
            try
            {
                await writerTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        foreach (var backupPath in new[] { firstBackup, secondBackup })
        {
            await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = backupPath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            }.ToString());
            await connection.OpenAsync();

            await using var integrityCommand = connection.CreateCommand();
            integrityCommand.CommandText = "PRAGMA integrity_check;";
            var integrity = await integrityCommand.ExecuteScalarAsync() as string;
            Assert.Equal("ok", integrity);

            var exportedRows = await new TankLogRepository(backupPath).QueryAsync(
                baseTime.AddMinutes(-1),
                baseTime.AddMinutes(5));
            Assert.True(exportedRows.Count >= 5);
        }
    }

    [Fact]
    public async Task CreateBackupAsync_WhenDatabaseTemporarilyLocked_RetriesAndSucceeds()
    {
        var lockedDbPath = Path.Combine(_rootDirectory, "locked", "tank-history.db");
        Directory.CreateDirectory(Path.GetDirectoryName(lockedDbPath)!);

        var timestamp = new DateTimeOffset(2026, 12, 2, 14, 0, 0, TimeSpan.Zero);
        var entry = new TankLogEntry(timestamp, 64.0, 20.0, 0.0, false, false);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = lockedDbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        await using (var setupConnection = new SqliteConnection(connectionString))
        {
            await setupConnection.OpenAsync();
            await using var setupCommand = setupConnection.CreateCommand();
            setupCommand.CommandText =
                """
                PRAGMA journal_mode = DELETE;
                CREATE TABLE TankLog (
                    Timestamp TEXT NOT NULL,
                    TankLevel REAL NOT NULL,
                    FillCommand REAL NOT NULL,
                    DrainCommand REAL NOT NULL,
                    TankFault INTEGER NOT NULL,
                    AlarmActive INTEGER NOT NULL
                );
                INSERT INTO TankLog (Timestamp, TankLevel, FillCommand, DrainCommand, TankFault, AlarmActive)
                VALUES ($timestamp, $tankLevel, $fillCommand, $drainCommand, $tankFault, $alarmActive);
                """;
            setupCommand.Parameters.AddWithValue("$timestamp", entry.Timestamp.ToUniversalTime().ToString("O", System.Globalization.CultureInfo.InvariantCulture));
            setupCommand.Parameters.AddWithValue("$tankLevel", entry.TankLevel);
            setupCommand.Parameters.AddWithValue("$fillCommand", entry.FillCommand);
            setupCommand.Parameters.AddWithValue("$drainCommand", entry.DrainCommand);
            setupCommand.Parameters.AddWithValue("$tankFault", entry.TankFault);
            setupCommand.Parameters.AddWithValue("$alarmActive", entry.AlarmActive);
            await setupCommand.ExecuteNonQueryAsync();
        }

        await using var lockConnection = new SqliteConnection(connectionString);
        await lockConnection.OpenAsync();

        await using (var lockCommand = lockConnection.CreateCommand())
        {
            lockCommand.CommandText = "BEGIN EXCLUSIVE;";
            await lockCommand.ExecuteNonQueryAsync();
        }

        using var service = new DatabaseBackupService(lockedDbPath);
        var backupTask = service.CreateBackupAsync(_exportDirectory);

        await Task.Delay(150);

        await using (var commitCommand = lockConnection.CreateCommand())
        {
            commitCommand.CommandText = "COMMIT;";
            await commitCommand.ExecuteNonQueryAsync();
        }

        var backupPath = await backupTask;

        Assert.True(File.Exists(backupPath));
        var rows = await new TankLogRepository(backupPath).QueryAsync(
            timestamp.AddMinutes(-1),
            timestamp.AddMinutes(1));
        Assert.Equal([entry], rows);
    }

    [Fact]
    public async Task CreateBackupAsync_CreatesMissingDestinationDirectory()
    {
        var nestedExportDirectory = Path.Combine(_rootDirectory, "nested", "backups");
        var service = new DatabaseBackupService(_sourceDatabasePath);

        var backupPath = await service.CreateBackupAsync(nestedExportDirectory);

        Assert.True(Directory.Exists(nestedExportDirectory));
        Assert.True(File.Exists(backupPath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("relative/path")]
    public async Task CreateBackupAsync_InvalidDestinationFolder_ThrowsBackupOperationException(string destinationFolder)
    {
        var service = new DatabaseBackupService(_sourceDatabasePath);

        await Assert.ThrowsAsync<BackupOperationException>(() => service.CreateBackupAsync(destinationFolder));
    }

    [Fact]
    public async Task CreateBackupAsync_DestinationIsExistingFile_ThrowsBackupOperationException()
    {
        Directory.CreateDirectory(_rootDirectory);
        var filePath = Path.Combine(_rootDirectory, "not-a-directory.txt");
        await File.WriteAllTextAsync(filePath, "occupied");
        var service = new DatabaseBackupService(_sourceDatabasePath);

        await Assert.ThrowsAsync<BackupOperationException>(() => service.CreateBackupAsync(filePath));
    }

    [Fact]
    public async Task CreateBackupAsync_WhenSourceDatabaseMissing_ThrowsBackupOperationException()
    {
        var missingDb = Path.Combine(_rootDirectory, "missing", "nonexistent.db");
        var service = new DatabaseBackupService(missingDb);

        await Assert.ThrowsAsync<BackupOperationException>(() => service.CreateBackupAsync(_exportDirectory));
        Assert.False(Directory.Exists(_exportDirectory) && Directory.EnumerateFiles(_exportDirectory).Any());
    }

    [Fact]
    public async Task CreateBackupAsync_WhenCanceled_ThrowsOperationCanceledException()
    {
        var service = new DatabaseBackupService(_sourceDatabasePath);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CreateBackupAsync(_exportDirectory, cts.Token));
    }
}
