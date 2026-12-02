using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Modbus;
using ScadaHmiWaterTank.Services;
using ScadaHmiWaterTank.Tests.ViewModels;

namespace ScadaHmiWaterTank.Tests.Services;

public sealed class TankMonitoringServiceTests
{
    private readonly FakeSettingsService _settings = new();

    [Fact]
    public async Task StartAsync_ConnectsStartsPollingAndPublishesProvider()
    {
        var snapshot = new TankSnapshot { TankLevel = 42 };
        var modbus = new FakeModbusCommunicationService { LatestSnapshot = snapshot };
        var provider = new ModbusConnectionProvider();
        var service = new TankMonitoringService(_settings, _ => modbus, provider);

        await service.StartAsync();

        Assert.True(modbus.ConnectCalled);
        Assert.True(modbus.StartPollingCalled);
        Assert.Same(modbus, provider.Current);
        Assert.True(service.IsConnected);
        Assert.Same(snapshot, service.CurrentSnapshot);
    }

    [Fact]
    public async Task StartAsync_UsesPersistedSettingsForOptions()
    {
        _settings.Current = new Settings
        {
            ModbusIpAddress = "10.0.0.7",
            ModbusPort = 1502,
            PollingIntervalMs = 350
        };
        ModbusConnectionOptions? captured = null;
        var modbus = new FakeModbusCommunicationService();
        var service = new TankMonitoringService(
            _settings,
            options =>
            {
                captured = options;
                return modbus;
            },
            new ModbusConnectionProvider());

        await service.StartAsync();

        Assert.NotNull(captured);
        Assert.Equal("10.0.0.7", captured.Host);
        Assert.Equal(1502, captured.Port);
        Assert.Equal(350, captured.PollingIntervalMs);
    }

    [Fact]
    public async Task StartAsync_ForwardsSnapshotAndConnectionEvents()
    {
        var modbus = new FakeModbusCommunicationService();
        var service = new TankMonitoringService(_settings, _ => modbus, new ModbusConnectionProvider());
        await service.StartAsync();

        var snapshots = new List<TankSnapshot>();
        var connections = new List<bool>();
        service.SnapshotUpdated += (_, snapshot) => snapshots.Add(snapshot);
        service.ConnectionStateChanged += (_, connected) => connections.Add(connected);

        var next = new TankSnapshot { TankLevel = 77 };
        modbus.RaiseSnapshot(next);
        modbus.RaiseConnection(false);

        Assert.Same(next, Assert.Single(snapshots));
        Assert.Same(next, service.CurrentSnapshot);
        Assert.Equal([false], connections);
        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task StopAsync_StopsPollingDisconnectsAndClearsProvider()
    {
        var modbus = new FakeModbusCommunicationService();
        var provider = new ModbusConnectionProvider();
        var service = new TankMonitoringService(_settings, _ => modbus, provider);
        await service.StartAsync();

        await service.StopAsync();

        Assert.True(modbus.StopPollingCalled);
        Assert.True(modbus.DisconnectCalled);
        Assert.True(modbus.Disposed);
        Assert.Null(provider.Current);
        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task StartAsync_WhenConnectFails_CleansUpAndRethrows()
    {
        var modbus = new FakeModbusCommunicationService
        {
            ConnectException = new ModbusCommunicationException("PLC unreachable")
        };
        var provider = new ModbusConnectionProvider();
        var service = new TankMonitoringService(_settings, _ => modbus, provider);

        await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.StartAsync());

        Assert.Null(provider.Current);
        Assert.True(modbus.Disposed);
        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task StartAsync_AfterMidSessionDisconnect_CreatesFreshClientAndReconnects()
    {
        var first = new FakeModbusCommunicationService();
        var second = new FakeModbusCommunicationService();
        var clients = new Queue<FakeModbusCommunicationService>([first, second]);
        var provider = new ModbusConnectionProvider();
        var service = new TankMonitoringService(_settings, _ => clients.Dequeue(), provider);

        await service.StartAsync();
        first.RaiseConnection(false);
        Assert.False(service.IsConnected);

        await service.StartAsync();

        Assert.True(first.Disposed);
        Assert.True(second.ConnectCalled);
        Assert.True(service.IsConnected);
        Assert.Same(second, provider.Current);
    }
}

public sealed class MachineControlServiceTests
{
    private readonly FakeModbusCommunicationService _modbus = new();
    private readonly ModbusConnectionProvider _provider = new();

    public MachineControlServiceTests()
    {
        _modbus.SetConnected();
        _provider.Current = _modbus;
    }

    [Theory]
    [InlineData(-5.0, 0.0)]
    [InlineData(50.0, 50.0)]
    [InlineData(150.0, 100.0)]
    public async Task SetFillAndDrain_ClampToPercentRange(double input, double expected)
    {
        var service = new MachineControlService(_provider);

        await service.SetFillCommandAsync(input);
        await service.SetDrainCommandAsync(input);
        await service.SetAlarmThresholdAsync(input);

        Assert.Equal(expected, _modbus.FillWrites[^1]);
        Assert.Equal(expected, _modbus.DrainWrites[^1]);
        Assert.Equal(expected, _modbus.ThresholdWrites[^1]);
    }

    [Fact]
    public async Task SetFillCommandAsync_RejectsNonFiniteWithoutWriting()
    {
        var service = new MachineControlService(_provider);

        await Assert.ThrowsAsync<ArgumentException>(() => service.SetFillCommandAsync(double.NaN));

        Assert.Empty(_modbus.FillWrites);
    }

    [Fact]
    public async Task SetMachineRunningAsync_DelegatesCoilWrite()
    {
        var service = new MachineControlService(_provider);

        await service.SetMachineRunningAsync(true);
        await service.SetMachineRunningAsync(false);

        Assert.Equal([true, false], _modbus.MachineWrites);
    }

    [Fact]
    public async Task Commands_WhenDisconnected_ThrowModbusException()
    {
        var service = new MachineControlService(new ModbusConnectionProvider());

        await Assert.ThrowsAsync<ModbusCommunicationException>(
            () => service.SetFillCommandAsync(50));
    }
}

public sealed class AlarmManagementServiceTests
{
    [Fact]
    public void Snapshot_MirrorsPlcFlagsWithoutLocalEvaluation()
    {
        var monitoring = new FakeTankMonitoringService();
        using var service = new AlarmManagementService(monitoring);
        var alarm = new AlarmState
        {
            TankFault = false,
            HighLevelAlarm = false,
            AlarmActive = false,
            Code = AlarmCode.None
        };

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            TankLevel = 100.0,
            AlarmThreshold = 10.0,
            Alarm = alarm
        });

        Assert.Equal(alarm, service.CurrentAlarm);
    }

    [Fact]
    public void AlarmChanged_RaisesForEachPlcUpdate()
    {
        var monitoring = new FakeTankMonitoringService();
        using var service = new AlarmManagementService(monitoring);
        var raised = new List<AlarmState>();
        service.AlarmChanged += (_, alarm) => raised.Add(alarm);

        var active = new AlarmState { TankFault = true, AlarmActive = true, Code = AlarmCode.TankFault };
        monitoring.RaiseSnapshot(new TankSnapshot { Alarm = active });

        Assert.Same(active, Assert.Single(raised));
        Assert.Same(active, service.CurrentAlarm);
    }

    [Fact]
    public void Constructor_InitializesFromCurrentSnapshot()
    {
        var monitoring = new FakeTankMonitoringService();
        var active = new AlarmState { HighLevelAlarm = true, AlarmActive = true, Code = AlarmCode.HighLevelAlarm };
        monitoring.RaiseSnapshot(new TankSnapshot { Alarm = active });

        using var service = new AlarmManagementService(monitoring);

        Assert.Same(active, service.CurrentAlarm);
    }
}
