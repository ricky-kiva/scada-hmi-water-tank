using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using Reqnroll;
using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;
using ScadaHmiWaterTank.Tests.Modbus;
using ScadaHmiWaterTank.Tests.Services;
using ScadaHmiWaterTank.Tests.ViewModels;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Tests.StepDefinitions;

[Binding]
public sealed class ScadaHmiBehaviorsSteps : IAsyncDisposable
{
    private readonly string _workDirectory;
    private readonly string _databasePath;
    private readonly string _exportDirectory;
    private readonly FakeTimeProvider _clock = new();
    private readonly FakeSettingsService _settings = new();
    private readonly ImmediateUiDispatcher _dispatcher = new();
    private readonly FakeModbusCommunicationService _modbus = new();
    private readonly ModbusConnectionProvider _connectionProvider = new();

    private DatabaseInitializer _databaseInitializer = null!;
    private TankLogRepository _repository = null!;
    private TankMonitoringService _monitoringService = null!;
    private MachineControlService _controlService = null!;
    private DataLoggingService _loggingService = null!;
    private DatabaseBackupService _backupService = null!;

    private TankLevelViewModel _tankLevelViewModel = null!;
    private MachineControlViewModel _machineControlViewModel = null!;
    private FillDrainViewModel _fillDrainViewModel = null!;
    private AlarmStatusViewModel _alarmStatusViewModel = null!;
    private TrendViewModel _trendViewModel = null!;
    private RateOfChangeTrendViewModel _rateTrendViewModel = null!;
    private MainViewModel _mainViewModel = null!;
    private SettingsViewModel _settingsViewModel = null!;

    private TaskCompletionSource _loggingSucceededSignal = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ScadaHmiBehaviorsSteps()
    {
        _workDirectory = Path.Combine(
            Path.GetTempPath(),
            "ScadaHmiWaterTank.Reqnroll",
            Guid.NewGuid().ToString("N"));
        _databasePath = Path.Combine(_workDirectory, "data", "tank-history.db");
        _exportDirectory = Path.Combine(_workDirectory, "exports");
        _settings.Current = new Settings
        {
            BackupExportPath = _exportDirectory,
            LoggingIntervalSeconds = 10
        };
    }

    [Given("the HMI dashboard is connected to the PLC with machine state {string}")]
    public async Task GivenConnectedWithMachineState(string machineStateText)
    {
        await InitializeDashboardAsync(connectSuccessfully: true, startLogging: false);
        var state = Enum.Parse<MachineState>(machineStateText, ignoreCase: false);
        _modbus.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = _clock.GetUtcNow(),
            MachineState = state,
            AlarmThreshold = 80.0,
            Alarm = state == MachineState.Fault
                ? new AlarmState { TankFault = true, AlarmActive = true, Code = AlarmCode.TankFault }
                : AlarmState.Normal
        });
    }

    [Given("the HMI dashboard is connected to the PLC with logging enabled at {int} seconds")]
    public async Task GivenConnectedWithLogging(int intervalSeconds)
    {
        _settings.Current = _settings.Current with { LoggingIntervalSeconds = intervalSeconds };
        await InitializeDashboardAsync(connectSuccessfully: true, startLogging: true);
    }

    [Given("the PLC endpoint is unreachable")]
    public async Task GivenPlcEndpointUnreachable()
    {
        _modbus.ConnectException = new ModbusCommunicationException("Connection refused by PLC.");
        await InitializeDashboardAsync(connectSuccessfully: false, startLogging: false);
    }

    [When("the dashboard initializes")]
    public async Task WhenTheDashboardInitializes()
    {
        await _mainViewModel.InitializeAsync();
    }

    [When("the operator toggles the machine start-stop control")]
    public async Task WhenOperatorTogglesMachine()
    {
        await _machineControlViewModel.ToggleCommand.ExecuteAsync(null);
    }

    [When("the PLC reports machine state {string}")]
    public void WhenPlcReportsMachineState(string machineStateText)
    {
        var state = Enum.Parse<MachineState>(machineStateText, ignoreCase: false);
        _modbus.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = _clock.GetUtcNow(),
            MachineState = state
        });
    }

    [When("the operator sets the fill valve slider to {double}")]
    public void WhenOperatorSetsFillSlider(double value)
    {
        _fillDrainViewModel.FillCommand = value;
    }

    [When("the fill valve command flushes to the PLC")]
    public async Task WhenFillCommandFlushes()
    {
        await _fillDrainViewModel.FlushFillAsync();
    }

    [When("the operator presses the fill valve OFF button")]
    public async Task WhenOperatorPressesFillOff()
    {
        await _fillDrainViewModel.FillOffCommand.ExecuteAsync(null);
    }

    [When("the operator sets the drain valve slider to {double}")]
    public void WhenOperatorSetsDrainSlider(double value)
    {
        _fillDrainViewModel.DrainCommand = value;
    }

    [When("the drain valve command flushes to the PLC")]
    public async Task WhenDrainCommandFlushes()
    {
        await _fillDrainViewModel.FlushDrainAsync();
    }

    [When("the operator presses the drain valve OFF button")]
    public async Task WhenOperatorPressesDrainOff()
    {
        await _fillDrainViewModel.DrainOffCommand.ExecuteAsync(null);
    }

    [When("the PLC adopts an alarm threshold of {double} percent")]
    public void WhenPlcAdoptsThreshold(double threshold)
    {
        _modbus.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = _clock.GetUtcNow(),
            AlarmThreshold = threshold
        });
    }

    [When("the operator changes the alarm threshold to {double} percent")]
    public void WhenOperatorChangesThreshold(double threshold)
    {
        _alarmStatusViewModel.AlarmThreshold = threshold;
    }

    [When("the alarm threshold command flushes to the PLC")]
    public async Task WhenThresholdFlushes()
    {
        await _alarmStatusViewModel.FlushThresholdAsync();
    }

    [When("the PLC reports tank level {double} percent at threshold {double} percent with alarm {string}")]
    public void WhenPlcReportsAlarm(double level, double threshold, string alarmMode)
    {
        var alarm = alarmMode switch
        {
            "HighLevelAlarm" => new AlarmState { HighLevelAlarm = true, AlarmActive = true, Code = AlarmCode.HighLevelAlarm },
            "TankFault" => new AlarmState { TankFault = true, AlarmActive = true, Code = AlarmCode.TankFault },
            _ => AlarmState.Normal
        };

        _modbus.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = _clock.GetUtcNow(),
            TankLevel = level,
            AlarmThreshold = threshold,
            Alarm = alarm
        });
    }

    [When("the PLC reports tank fault with machine state {string}")]
    public void WhenPlcReportsTankFault(string machineStateText)
    {
        var state = Enum.Parse<MachineState>(machineStateText, ignoreCase: false);
        _modbus.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = _clock.GetUtcNow(),
            MachineState = state,
            Alarm = new AlarmState { TankFault = true, AlarmActive = true, Code = AlarmCode.TankFault }
        });
    }

    [When("the PLC publishes live tank level {double} percent and rate of change {double} percent per second")]
    public void WhenPlcPublishesLiveLevelAndRate(double level, double rate)
    {
        _clock.Advance(TimeSpan.FromSeconds(1));
        _modbus.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = _clock.GetUtcNow(),
            TankLevel = level,
            TankLevelRateOfChange = rate,
            MachineState = MachineState.Running
        });
    }

    [When("the PLC publishes tank level {double}, fill {double}, drain {double}, fault {word}, alarm {word}")]
    public void WhenPlcPublishesLoggingSnapshot(double level, double fill, double drain, string faultText, string alarmText)
    {
        var fault = bool.Parse(faultText);
        var alarmActive = bool.Parse(alarmText);
        _modbus.RaiseSnapshot(new TankSnapshot
        {
            Timestamp = _clock.GetUtcNow(),
            TankLevel = level,
            FillCommand = fill,
            DrainCommand = drain,
            Alarm = new AlarmState
            {
                TankFault = fault,
                HighLevelAlarm = alarmActive && !fault,
                AlarmActive = alarmActive,
                Code = fault ? AlarmCode.TankFault : alarmActive ? AlarmCode.HighLevelAlarm : AlarmCode.None
            }
        });
    }

    [When("{int} seconds elapse on the logging clock")]
    public async Task WhenSecondsElapseOnLoggingClock(int seconds)
    {
        _loggingSucceededSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (_clock.TimerCount == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(5);
        }

        _clock.Advance(TimeSpan.FromSeconds(seconds));
        await _loggingSucceededSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [When("a connected machine command fails due to Modbus communication loss")]
    public async Task WhenMachineCommandFails()
    {
        _modbus.RaiseConnection(false);
        await _machineControlViewModel.StartCommand.ExecuteAsync(null);
    }

    [When("the operator exports a database backup from Settings")]
    public async Task WhenOperatorExportsBackupFromSettings()
    {
        await _settingsViewModel.ExportBackupCommand.ExecuteAsync(null);
    }

    [Then("the PLC receives a machine run command of {word}")]
    public void ThenPlcReceivesMachineRun(string expectedText)
    {
        var expected = bool.Parse(expectedText);
        Assert.NotEmpty(_modbus.MachineWrites);
        Assert.Equal(expected, _modbus.MachineWrites[^1]);
    }

    [Then("the machine tile displays running state and disables start")]
    public void ThenMachineTileDisplaysRunning()
    {
        Assert.True(_machineControlViewModel.IsRunning);
        Assert.Equal("Running", _machineControlViewModel.StateText);
        Assert.False(_machineControlViewModel.CanStart);
    }

    [Then("the machine tile displays stopped state and enables start")]
    public void ThenMachineTileDisplaysStopped()
    {
        Assert.False(_machineControlViewModel.IsRunning);
        Assert.Equal("Stopped", _machineControlViewModel.StateText);
        Assert.True(_machineControlViewModel.CanStart);
    }

    [Then("the PLC receives a fill valve setpoint of {double}")]
    public void ThenPlcReceivesFillSetpoint(double expected)
    {
        Assert.NotEmpty(_modbus.FillWrites);
        Assert.Equal(expected, _modbus.FillWrites[^1]);
    }

    [Then("the fill valve setpoint resets to {double} immediately")]
    public void ThenFillSetpointResets(double expected)
    {
        Assert.Equal(expected, _fillDrainViewModel.FillCommand);
    }

    [Then("the PLC receives a drain valve setpoint of {double}")]
    public void ThenPlcReceivesDrainSetpoint(double expected)
    {
        Assert.NotEmpty(_modbus.DrainWrites);
        Assert.Equal(expected, _modbus.DrainWrites[^1]);
    }

    [Then("the drain valve setpoint resets to {double} immediately")]
    public void ThenDrainSetpointResets(double expected)
    {
        Assert.Equal(expected, _fillDrainViewModel.DrainCommand);
    }

    [Then("the alarm tile adopts a threshold of {double} percent without sending a write")]
    public void ThenAlarmTileAdoptsThresholdWithoutWrite(double expected)
    {
        Assert.Equal(expected, _alarmStatusViewModel.AlarmThreshold);
        Assert.Empty(_modbus.ThresholdWrites);
    }

    [Then("the PLC receives an alarm threshold setpoint of {double}")]
    public void ThenPlcReceivesThreshold(double expected)
    {
        Assert.NotEmpty(_modbus.ThresholdWrites);
        Assert.Equal(expected, _modbus.ThresholdWrites[^1]);
    }

    [Then("the alarm tile shows normal status without an active alarm")]
    public void ThenAlarmTileShowsNormal()
    {
        Assert.False(_alarmStatusViewModel.AlarmActive);
        Assert.False(_alarmStatusViewModel.HighLevelAlarm);
        Assert.False(_alarmStatusViewModel.TankFault);
        Assert.Equal("Normal", _alarmStatusViewModel.LampText);
    }

    [Then("the alarm tile shows an active high-level alarm")]
    public void ThenAlarmTileShowsHighLevel()
    {
        Assert.True(_alarmStatusViewModel.AlarmActive);
        Assert.True(_alarmStatusViewModel.HighLevelAlarm);
        Assert.Equal("High Level", _alarmStatusViewModel.LampText);
    }

    [Then("the alarm tile shows an active tank fault")]
    public void ThenAlarmTileShowsTankFault()
    {
        Assert.True(_alarmStatusViewModel.AlarmActive);
        Assert.True(_alarmStatusViewModel.TankFault);
        Assert.Equal("Tank Fault", _alarmStatusViewModel.LampText);
    }

    [Then("the machine tile resets running state and locks start")]
    public void ThenMachineTileResetsRunningAndLocksStart()
    {
        Assert.False(_machineControlViewModel.IsRunning);
        Assert.True(_machineControlViewModel.IsFault);
        Assert.False(_machineControlViewModel.CanStart);
    }

    [Then("the tank level tile displays {double} percent")]
    public void ThenTankLevelTileDisplays(double expectedLevel)
    {
        Assert.Equal(expectedLevel, _tankLevelViewModel.TankLevel);
        Assert.Equal(
            string.Format(CultureInfo.CurrentCulture, "{0:0.0} %", expectedLevel),
            _tankLevelViewModel.LevelText);
    }

    [Then("the trend tiles record the live tank level {double} and rate of change {double}")]
    public void ThenTrendTilesRecord(double expectedLevel, double expectedRate)
    {
        Assert.NotEmpty(_trendViewModel.Points);
        Assert.Equal(expectedLevel, _trendViewModel.Points[^1].TankLevel);
        Assert.NotEmpty(_rateTrendViewModel.Points);
        Assert.Equal(expectedRate, _rateTrendViewModel.Points[^1].TankLevel);
    }

    [Then("the SQLite tank history contains {int} row with level {double}, fill {double}, drain {double}, fault {word}, and alarm {word}")]
    public async Task ThenSqliteHistoryContainsRow(
        int expectedCount,
        double expectedLevel,
        double expectedFill,
        double expectedDrain,
        string expectedFaultText,
        string expectedAlarmText)
    {
        var expectedFault = bool.Parse(expectedFaultText);
        var expectedAlarm = bool.Parse(expectedAlarmText);
        var rows = await _repository.QueryAsync(_clock.GetUtcNow().AddMinutes(-5), _clock.GetUtcNow().AddMinutes(5));
        Assert.Equal(expectedCount, rows.Count);
        var row = rows[0];
        Assert.Equal(expectedLevel, row.TankLevel);
        Assert.Equal(expectedFill, row.FillCommand);
        Assert.Equal(expectedDrain, row.DrainCommand);
        Assert.Equal(expectedFault, row.TankFault);
        Assert.Equal(expectedAlarm, row.AlarmActive);
    }

    [Then("the dashboard reports a disconnected alert status")]
    public void ThenDashboardReportsDisconnectedAlert()
    {
        Assert.False(_mainViewModel.IsConnected);
        Assert.True(_mainViewModel.HasStatusAlert);
        Assert.Contains("disconnected", _mainViewModel.StatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Then("the machine tile displays the communication error without crashing")]
    public void ThenMachineTileDisplaysError()
    {
        Assert.NotEmpty(_machineControlViewModel.ErrorMessage);
    }

    [Then("the Settings dialog reports backup export success")]
    public void ThenSettingsReportsBackupSuccess()
    {
        Assert.True(_settingsViewModel.HasBackupSuccess);
        Assert.False(_settingsViewModel.HasBackupError);
        Assert.Contains(".db", _settingsViewModel.BackupStatusMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Then("the exported SQLite backup file exists and contains {int} logged row at level {double}")]
    public async Task ThenExportedBackupContainsRow(int expectedCount, double expectedLevel)
    {
        Assert.True(Directory.Exists(_exportDirectory));
        var files = Directory.GetFiles(_exportDirectory, "tank-history-backup-*.db");
        var backupFile = Assert.Single(files);

        var exportedRepo = new TankLogRepository(backupFile);
        var rows = await exportedRepo.QueryAsync(_clock.GetUtcNow().AddMinutes(-5), _clock.GetUtcNow().AddMinutes(5));
        Assert.Equal(expectedCount, rows.Count);
        Assert.Equal(expectedLevel, rows[0].TankLevel);
    }

    private async Task InitializeDashboardAsync(bool connectSuccessfully, bool startLogging)
    {
        _databaseInitializer = new DatabaseInitializer(_databasePath);
        _repository = new TankLogRepository(_databasePath);
        _monitoringService = new TankMonitoringService(_settings, _ => _modbus, _connectionProvider);
        _controlService = new MachineControlService(_connectionProvider);
        _loggingService = new DataLoggingService(_monitoringService, _repository, _settings, _clock);
        _loggingService.LoggingSucceeded += (_, _) => _loggingSucceededSignal.TrySetResult();
        _backupService = new DatabaseBackupService(_databasePath, _clock);

        _tankLevelViewModel = new TankLevelViewModel(_monitoringService, _dispatcher);
        _machineControlViewModel = new MachineControlViewModel(_controlService, _monitoringService, _dispatcher);
        _fillDrainViewModel = new FillDrainViewModel(_controlService, _monitoringService, _dispatcher, TimeSpan.FromMilliseconds(15));
        _alarmStatusViewModel = new AlarmStatusViewModel(_controlService, _monitoringService, _dispatcher, TimeSpan.FromMilliseconds(15));
        _trendViewModel = new TrendViewModel(_repository, _monitoringService, _dispatcher, _clock);
        _rateTrendViewModel = new RateOfChangeTrendViewModel(_monitoringService, _dispatcher, _clock);

        var loggingToWire = startLogging
            ? (IDataLoggingService)_loggingService
            : new FakeDataLoggingService();

        _mainViewModel = new MainViewModel(
            _settings,
            _dispatcher,
            [
                _tankLevelViewModel,
                _machineControlViewModel,
                _fillDrainViewModel,
                _alarmStatusViewModel,
                _trendViewModel,
                _rateTrendViewModel
            ],
            _monitoringService,
            loggingToWire,
            _databaseInitializer,
            new FakeThemeService(),
            _ => { },
            _clock);

        _settingsViewModel = new SettingsViewModel(_settings, _backupService, _ => { });

        if (connectSuccessfully || startLogging)
        {
            await _mainViewModel.InitializeAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_mainViewModel is not null)
        {
            await _mainViewModel.ShutdownAsync();
            _mainViewModel.Dispose();
        }

        _tankLevelViewModel?.Dispose();
        _machineControlViewModel?.Dispose();
        _fillDrainViewModel?.Dispose();
        _alarmStatusViewModel?.Dispose();
        _trendViewModel?.Dispose();
        _rateTrendViewModel?.Dispose();

        if (_loggingService is not null)
        {
            await _loggingService.DisposeAsync();
        }

        if (_monitoringService is not null)
        {
            await _monitoringService.DisposeAsync();
        }

        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_workDirectory))
        {
            Directory.Delete(_workDirectory, recursive: true);
        }
    }
}
