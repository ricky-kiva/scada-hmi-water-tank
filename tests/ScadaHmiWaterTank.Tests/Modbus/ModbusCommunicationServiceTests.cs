using System.Diagnostics;
using System.IO;
using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Modbus;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Tests.Modbus;

public sealed class ModbusCommunicationServiceTests
{
    [Fact]
    public async Task ConnectAsync_ReadsStateBeforeWritingDefaultThreshold()
    {
        var transport = CreateTransport(threshold: 0.0);
        var service = CreateService(transport);
        var connectionEvents = new List<bool>();
        var snapshots = new List<TankSnapshot>();
        service.ConnectionStateChanged += (_, connected) => connectionEvents.Add(connected);
        service.SnapshotReceived += (_, snapshot) => snapshots.Add(snapshot);

        await service.ConnectAsync();

        Assert.Equal(
            [
                "Connect",
                "ReadDiscreteInputs:0:4",
                "ReadInputRegisters:0:11",
                "ReadCoils:0:1",
                "ReadHoldingRegisters:0:6",
                "WriteMultipleRegisters:4:2"
            ],
            transport.Calls.Select(Describe));

        var write = transport.Calls[^1];
        Assert.Equal([0x42A0, 0x0000], write.Values);
        Assert.True(service.IsConnected);
        Assert.Equal([true], connectionEvents);
        Assert.Single(snapshots);

        var snapshot = Assert.IsType<TankSnapshot>(service.LatestSnapshot);
        Assert.Equal(42.5, snapshot.TankLevel);
        Assert.Equal(1.25, snapshot.TankLevelRateOfChange);
        Assert.Equal(MachineState.Running, snapshot.MachineState);
        Assert.True(snapshot.Alarm.TankFault);
        Assert.True(snapshot.Alarm.HighLevelAlarm);
        Assert.True(snapshot.Alarm.AlarmActive);
        Assert.Equal((ushort)7, snapshot.PlcHeartbeat);
        Assert.True(snapshot.SimCommsOk);
        Assert.True(snapshot.MachineCommand);
        Assert.Equal(80.0, snapshot.AlarmThreshold);
    }

    [Fact]
    public async Task ConnectAsync_AdoptsNonZeroThresholdIntoSnapshot()
    {
        var transport = CreateTransport(threshold: 65.0);
        var service = CreateService(transport);

        await service.ConnectAsync();

        Assert.Equal(65.0, Assert.IsType<TankSnapshot>(service.LatestSnapshot).AlarmThreshold);
    }

    [Fact]
    public async Task WriteAlarmThresholdAsync_UpdatesPublishedSnapshotThreshold()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();

        await service.WriteAlarmThresholdAsync(90.0);
        var snapshot = await service.ReadSnapshotAsync();

        Assert.Equal(90.0, snapshot.AlarmThreshold);
    }

    [Fact]
    public async Task ReadSnapshotAsync_WhenFaultAndMachineCommandIsTrue_WritesCoilFalse()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        transport.InputRegisters[8] = 2;
        transport.Coils[0] = true;
        transport.Calls.Clear();

        var snapshot = await service.ReadSnapshotAsync();

        Assert.Equal(MachineState.Fault, snapshot.MachineState);
        Assert.False(snapshot.MachineCommand);
        var reset = Assert.Single(
            transport.Calls,
            call => call.Operation == "WriteSingleCoil" && call.Address == 0);
        Assert.False(reset.BoolValue);
    }

    [Fact]
    public async Task ConnectAsync_AdoptsNonZeroThresholdWithoutWriting()
    {
        var transport = CreateTransport(threshold: 65.0);
        var service = CreateService(transport);

        await service.ConnectAsync();

        Assert.DoesNotContain(transport.Calls, call => call.Operation == "WriteMultipleRegisters");
        Assert.Equal("ReadHoldingRegisters:0:6", Describe(transport.Calls[^1]));
        Assert.True(service.IsConnected);
    }

    [Fact]
    public async Task ConnectAsync_ResetsMachineCommandWhenPlcIsNotRunning()
    {
        var transport = CreateTransport(threshold: 80.0);
        transport.Coils[0] = true;
        transport.InputRegisters[8] = 0;
        var service = CreateService(transport);

        await service.ConnectAsync();

        var reset = Assert.Single(
            transport.Calls,
            call => call.Operation == "WriteSingleCoil" && call.Address == 0);
        Assert.False(reset.BoolValue);
        Assert.False(Assert.IsType<TankSnapshot>(service.LatestSnapshot).MachineCommand);
    }

    [Fact]
    public async Task ReadSnapshotAsync_UsesOnlyTheThreePollBatches()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        transport.Calls.Clear();

        var snapshot = await service.ReadSnapshotAsync();

        Assert.Equal(
            ["ReadDiscreteInputs:0:4", "ReadInputRegisters:0:11", "ReadCoils:0:1"],
            transport.Calls.Select(Describe));
        Assert.Equal(42.5, snapshot.TankLevel);
    }

    [Fact]
    public async Task ReadSnapshotAsync_OnIoError_DisconnectsAndWrapsFailure()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        var connectionEvents = new List<bool>();
        service.ConnectionStateChanged += (_, connected) => connectionEvents.Add(connected);
        transport.ThrowOnRead = true;

        await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.ReadSnapshotAsync());

        Assert.False(service.IsConnected);
        Assert.Equal([false], connectionEvents);
    }

    [Fact]
    public async Task ReadSnapshotAsync_WhenRequestTimesOut_Disconnects()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport, Options(requestTimeoutMs: 50));
        await service.ConnectAsync();
        transport.ReadDelay = TimeSpan.FromSeconds(2);

        await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.ReadSnapshotAsync());

        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task ReadSnapshotAsync_WhenHeartbeatIsStale_Disconnects()
    {
        var clock = new FakeTimeProvider();
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport, Options(heartbeatTimeoutMs: 3000), clock);
        await service.ConnectAsync();

        clock.Advance(TimeSpan.FromMilliseconds(3001));

        await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.ReadSnapshotAsync());
        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task ReadSnapshotAsync_WhenHeartbeatChanges_ResetsStaleTimer()
    {
        var clock = new FakeTimeProvider();
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport, Options(heartbeatTimeoutMs: 3000), clock);
        await service.ConnectAsync();

        clock.Advance(TimeSpan.FromMilliseconds(2500));
        transport.InputRegisters[10] = 8;
        await service.ReadSnapshotAsync();

        clock.Advance(TimeSpan.FromMilliseconds(2500));
        await service.ReadSnapshotAsync();

        clock.Advance(TimeSpan.FromMilliseconds(3001));
        await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.ReadSnapshotAsync());
    }

    [Fact]
    public async Task Writes_UseFc16ForFloatCommandsAndClampPercentages()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        transport.Calls.Clear();

        await service.WriteFillCommandAsync(80.0);
        await service.WriteDrainCommandAsync(-5.0);
        await service.WriteAlarmThresholdAsync(150.0);
        await service.WriteMachineCommandAsync(true);

        var registerWrites = transport.Calls
            .Where(call => call.Operation == "WriteMultipleRegisters")
            .ToList();

        Assert.Equal(3, registerWrites.Count);
        Assert.Equal((ushort)0, registerWrites[0].Address);
        Assert.Equal([0x42A0, 0x0000], registerWrites[0].Values);
        Assert.Equal((ushort)2, registerWrites[1].Address);
        Assert.Equal([0x0000, 0x0000], registerWrites[1].Values);
        Assert.Equal((ushort)4, registerWrites[2].Address);
        Assert.Equal([0x42C8, 0x0000], registerWrites[2].Values);

        var coilWrite = Assert.Single(
            transport.Calls,
            call => call.Operation == "WriteSingleCoil");
        Assert.True(coilWrite.BoolValue);
    }

    [Fact]
    public async Task WriteFillCommandAsync_RejectsNonFiniteWithoutWriting()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        transport.Calls.Clear();

        await Assert.ThrowsAsync<ArgumentException>(() => service.WriteFillCommandAsync(double.NaN));

        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task StartPollingAsync_ReadsAtConfiguredIntervalAndStopsOnCancellation()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport, Options(pollingIntervalMs: 20));
        await service.ConnectAsync();

        var readTimes = new List<long>();
        var twoReads = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopwatch = Stopwatch.StartNew();
        service.SnapshotReceived += (_, _) =>
        {
            lock (readTimes)
            {
                readTimes.Add(stopwatch.ElapsedMilliseconds);
                if (readTimes.Count >= 2)
                {
                    twoReads.TrySetResult();
                }
            }
        };

        await service.StartPollingAsync();
        await twoReads.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await service.StopPollingAsync();

        int countAfterStop;
        lock (readTimes)
        {
            countAfterStop = readTimes.Count;
            Assert.True(readTimes[1] - readTimes[0] >= 10);
        }

        await Task.Delay(100);
        lock (readTimes)
        {
            Assert.Equal(countAfterStop, readTimes.Count);
        }

        Assert.True(service.IsConnected);
    }

    [Fact]
    public async Task ConnectAsync_CalledTwice_RepeatsReadBeforeWriteSequence()
    {
        var transport = CreateTransport(threshold: 0.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        await service.DisconnectAsync();
        Assert.False(service.IsConnected);

        transport.Calls.Clear();
        transport.InputRegisters[8] = 1;
        await service.ConnectAsync();

        Assert.Equal(
            [
                "Connect",
                "ReadDiscreteInputs:0:4",
                "ReadInputRegisters:0:11",
                "ReadCoils:0:1",
                "ReadHoldingRegisters:0:6",
                "WriteMultipleRegisters:4:2"
            ],
            transport.Calls.Select(Describe));
    }

    [Fact]
    public async Task ConnectAsync_WhenTransportFails_WrapsAsModbusException()
    {
        var transport = CreateTransport(threshold: 80.0);
        transport.ConnectException = new IOException("PLC unreachable");
        var service = CreateService(transport);

        var exception = await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.ConnectAsync());

        Assert.IsType<IOException>(exception.InnerException);
        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task WriteFillCommandAsync_OnIoError_DisconnectsAndWrapsFailure()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        transport.ThrowOnWrite = true;

        await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.WriteFillCommandAsync(50.0));

        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task Polling_StopsWhenExternalTokenIsCancelled()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport, Options(pollingIntervalMs: 20));
        await service.ConnectAsync();

        var readCount = 0;
        var firstRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.SnapshotReceived += (_, _) =>
        {
            Interlocked.Increment(ref readCount);
            firstRead.TrySetResult();
        };

        using var cancellation = new CancellationTokenSource();
        await service.StartPollingAsync(cancellation.Token);
        await firstRead.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        await Task.Delay(100);

        var countAfterCancel = Volatile.Read(ref readCount);
        await Task.Delay(100);

        Assert.Equal(countAfterCancel, Volatile.Read(ref readCount));
        Assert.True(service.IsConnected);
        await service.StopPollingAsync();
    }

    [Fact]
    public async Task ConnectAsync_WhenConnectionTimesOut_WrapsAsModbusException()
    {
        var transport = CreateTransport(threshold: 80.0);
        transport.ConnectDelay = TimeSpan.FromSeconds(2);
        var service = CreateService(transport, Options(requestTimeoutMs: 50));

        await Assert.ThrowsAsync<ModbusCommunicationException>(() => service.ConnectAsync());

        Assert.False(service.IsConnected);
    }

    [Fact]
    public async Task ConcurrentWrites_AreSerializedOnTheTransport()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();
        transport.WriteDelay = TimeSpan.FromMilliseconds(50);
        transport.ResetConcurrencyMetrics();

        await Task.WhenAll(
            service.WriteFillCommandAsync(10.0),
            service.WriteDrainCommandAsync(20.0));

        Assert.Equal(1, transport.MaxConcurrentOperations);
    }

    [Fact]
    public async Task ConnectAsync_AdoptsFillAndDrainSetpointsIntoSnapshot()
    {
        var transport = CreateTransport(threshold: 80.0);
        SetFloat(transport.HoldingRegisters, 0, 25.0);
        SetFloat(transport.HoldingRegisters, 2, 40.0);
        var service = CreateService(transport);

        await service.ConnectAsync();

        var snapshot = Assert.IsType<TankSnapshot>(service.LatestSnapshot);
        Assert.Equal(25.0, snapshot.FillCommand);
        Assert.Equal(40.0, snapshot.DrainCommand);
    }

    [Fact]
    public async Task WriteFillAndDrain_UpdatePublishedSnapshotSetpoints()
    {
        var transport = CreateTransport(threshold: 80.0);
        var service = CreateService(transport);
        await service.ConnectAsync();

        await service.WriteFillCommandAsync(30.0);
        await service.WriteDrainCommandAsync(45.0);
        var snapshot = await service.ReadSnapshotAsync();

        Assert.Equal(30.0, snapshot.FillCommand);
        Assert.Equal(45.0, snapshot.DrainCommand);
    }

    [Fact]
    public async Task ReadSnapshotAsync_DuringStoppedStartPending_PreservesMachineCommandTrue()
    {
        var transport = CreateTransport(threshold: 80.0);
        transport.InputRegisters[8] = 0; // STOPPED
        transport.Coils[0] = false;
        var service = CreateService(transport);
        await service.ConnectAsync();

        await service.WriteMachineCommandAsync(true);
        transport.Calls.Clear();

        // Simulate a poll arriving before the PLC scan transitions MachineState from 0 to 1
        var snapshot = await service.ReadSnapshotAsync();

        Assert.True(snapshot.MachineCommand);
        Assert.True(transport.Coils[0]);
        Assert.DoesNotContain(
            transport.Calls,
            call => call.Operation == "WriteSingleCoil" && call.Address == 0 && !call.BoolValue);
    }

    [Fact]
    public async Task ReadSnapshotAsync_WhenFaultTransitionsToStoppedWithCoilTrue_WritesCoilFalse()
    {
        var transport = CreateTransport(threshold: 80.0);
        transport.InputRegisters[8] = 2; // FAULT
        transport.Coils[0] = false;
        var service = CreateService(transport);
        await service.ConnectAsync();

        await service.ReadSnapshotAsync();
        transport.InputRegisters[8] = 0; // FAULT -> STOPPED auto-clear while Coil 0 was held TRUE
        transport.Coils[0] = true;
        transport.Calls.Clear();

        var snapshot = await service.ReadSnapshotAsync();

        Assert.Equal(MachineState.Stopped, snapshot.MachineState);
        Assert.False(snapshot.MachineCommand);
        var reset = Assert.Single(
            transport.Calls,
            call => call.Operation == "WriteSingleCoil" && call.Address == 0);
        Assert.False(reset.BoolValue);
    }

    private static ModbusCommunicationService CreateService(
        FakeModbusTransport transport,
        ModbusConnectionOptions? options = null,
        TimeProvider? timeProvider = null)
    {
        return new ModbusCommunicationService(
            options ?? Options(),
            () => transport,
            timeProvider);
    }

    private static ModbusConnectionOptions Options(
        int requestTimeoutMs = 2000,
        int pollingIntervalMs = 250,
        int heartbeatTimeoutMs = 3000)
    {
        return new ModbusConnectionOptions
        {
            Host = "127.0.0.1",
            Port = 502,
            UnitId = 1,
            RequestTimeoutMs = requestTimeoutMs,
            PollingIntervalMs = pollingIntervalMs,
            HeartbeatTimeoutMs = heartbeatTimeoutMs
        };
    }

    private static FakeModbusTransport CreateTransport(double threshold)
    {
        var transport = new FakeModbusTransport();
        SetFloat(transport.InputRegisters, 0, 42.5);
        SetFloat(transport.InputRegisters, 2, 1.25);
        SetFloat(transport.InputRegisters, 4, 30.0);
        SetFloat(transport.InputRegisters, 6, 10.0);
        transport.InputRegisters[8] = 1;
        transport.InputRegisters[9] = 1;
        transport.InputRegisters[10] = 7;
        transport.DiscreteInputs = [true, true, true, true];
        transport.Coils = [true];
        SetFloat(transport.HoldingRegisters, 4, threshold);
        return transport;
    }

    private static void SetFloat(ushort[] registers, int address, double value)
    {
        var encoded = ModbusRegisterConverter.EncodeFloat32(value);
        registers[address] = encoded[0];
        registers[address + 1] = encoded[1];
    }

    private static string Describe(TransportCall call)
    {
        return call.Operation switch
        {
            "ReadDiscreteInputs" or "ReadInputRegisters" or "ReadCoils" or "ReadHoldingRegisters"
                or "WriteMultipleRegisters" => $"{call.Operation}:{call.Address}:{call.Count}",
            _ => call.Operation
        };
    }
}

internal sealed record TransportCall(
    string Operation,
    ushort Address = 0,
    ushort Count = 0,
    ushort[]? Values = null,
    bool BoolValue = false);

internal sealed class FakeModbusTransport : IModbusClientTransport
{
    public List<TransportCall> Calls { get; } = [];

    public bool IsConnected { get; private set; }

    public bool ThrowOnRead { get; set; }

    public bool ThrowOnWrite { get; set; }

    public TimeSpan ReadDelay { get; set; }

    public TimeSpan WriteDelay { get; set; }

    public int MaxConcurrentOperations { get; private set; }

    private int _activeOperations;
    private readonly object _concurrencyGate = new();

    public void ResetConcurrencyMetrics()
    {
        lock (_concurrencyGate)
        {
            MaxConcurrentOperations = 0;
        }
    }

    public Exception? ConnectException { get; set; }

    public TimeSpan ConnectDelay { get; set; }

    public bool[] DiscreteInputs { get; set; } = new bool[4];

    public ushort[] InputRegisters { get; set; } = new ushort[11];

    public bool[] Coils { get; set; } = new bool[1];

    public ushort[] HoldingRegisters { get; set; } = new ushort[6];

    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        Calls.Add(new("Connect"));
        if (ConnectException is not null)
        {
            throw ConnectException;
        }

        if (ConnectDelay > TimeSpan.Zero)
        {
            await Task.Delay(ConnectDelay, cancellationToken);
        }

        IsConnected = true;
    }

    public Task DisconnectAsync()
    {
        Calls.Add(new("Disconnect"));
        IsConnected = false;
        return Task.CompletedTask;
    }

    public async Task<bool[]> ReadDiscreteInputsAsync(
        ushort startAddress,
        ushort count,
        CancellationToken cancellationToken)
    {
        Calls.Add(new("ReadDiscreteInputs", startAddress, count));
        EnterOperation();
        try
        {
            await SimulateReadAsync(cancellationToken);
            return Slice(DiscreteInputs, startAddress, count);
        }
        finally
        {
            ExitOperation();
        }
    }

    public async Task<ushort[]> ReadInputRegistersAsync(
        ushort startAddress,
        ushort count,
        CancellationToken cancellationToken)
    {
        Calls.Add(new("ReadInputRegisters", startAddress, count));
        EnterOperation();
        try
        {
            await SimulateReadAsync(cancellationToken);
            return Slice(InputRegisters, startAddress, count);
        }
        finally
        {
            ExitOperation();
        }
    }

    public async Task<bool[]> ReadCoilsAsync(
        ushort startAddress,
        ushort count,
        CancellationToken cancellationToken)
    {
        Calls.Add(new("ReadCoils", startAddress, count));
        EnterOperation();
        try
        {
            await SimulateReadAsync(cancellationToken);
            return Slice(Coils, startAddress, count);
        }
        finally
        {
            ExitOperation();
        }
    }

    public async Task<ushort[]> ReadHoldingRegistersAsync(
        ushort startAddress,
        ushort count,
        CancellationToken cancellationToken)
    {
        Calls.Add(new("ReadHoldingRegisters", startAddress, count));
        EnterOperation();
        try
        {
            await SimulateReadAsync(cancellationToken);
            return Slice(HoldingRegisters, startAddress, count);
        }
        finally
        {
            ExitOperation();
        }
    }

    public async Task WriteSingleCoilAsync(
        ushort address,
        bool value,
        CancellationToken cancellationToken)
    {
        Calls.Add(new("WriteSingleCoil", address, 1, null, value));
        EnterOperation();
        try
        {
            await SimulateWriteAsync(cancellationToken);
            if (address < Coils.Length)
            {
                Coils[address] = value;
            }
        }
        finally
        {
            ExitOperation();
        }
    }

    public async Task WriteMultipleRegistersAsync(
        ushort startAddress,
        ushort[] values,
        CancellationToken cancellationToken)
    {
        Calls.Add(new("WriteMultipleRegisters", startAddress, (ushort)values.Length, values.ToArray()));
        EnterOperation();
        try
        {
            await SimulateWriteAsync(cancellationToken);
        }
        finally
        {
            ExitOperation();
        }
    }

    public ValueTask DisposeAsync()
    {
        IsConnected = false;
        return ValueTask.CompletedTask;
    }

    private async Task SimulateReadAsync(CancellationToken cancellationToken)
    {
        if (ThrowOnRead)
        {
            throw new IOException("Simulated I/O failure.");
        }

        if (ReadDelay > TimeSpan.Zero)
        {
            await Task.Delay(ReadDelay, cancellationToken);
        }
    }

    private async Task SimulateWriteAsync(CancellationToken cancellationToken)
    {
        if (ThrowOnWrite)
        {
            throw new IOException("Simulated write failure.");
        }

        if (WriteDelay > TimeSpan.Zero)
        {
            await Task.Delay(WriteDelay, cancellationToken);
        }
    }

    private void EnterOperation()
    {
        var active = Interlocked.Increment(ref _activeOperations);
        lock (_concurrencyGate)
        {
            if (active > MaxConcurrentOperations)
            {
                MaxConcurrentOperations = active;
            }
        }
    }

    private void ExitOperation()
    {
        Interlocked.Decrement(ref _activeOperations);
    }

    private static T[] Slice<T>(T[] source, ushort startAddress, ushort count)
    {
        var result = new T[count];
        var available = Math.Max(0, Math.Min(count, source.Length - startAddress));
        if (available > 0)
        {
            Array.Copy(source, startAddress, result, 0, available);
        }

        return result;
    }
}

internal sealed class FakeTimeProvider : TimeProvider
{
    private long _timestamp;
    private DateTimeOffset _utcNow = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly List<FakeTimer> _timers = [];

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    internal int TimerCount
    {
        get
        {
            lock (_timers)
            {
                return _timers.Count;
            }
        }
    }

    public override long GetTimestamp()
    {
        return _timestamp;
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _utcNow;
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new FakeTimer(this, callback, state, dueTime, period);
        lock (_timers)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    public void Advance(TimeSpan delta)
    {
        _timestamp += delta.Ticks;
        _utcNow += delta;

        List<FakeTimer> snapshot;
        lock (_timers)
        {
            snapshot = _timers.ToList();
        }

        foreach (var timer in snapshot)
        {
            timer.OnAdvance(_timestamp);
        }
    }

    private void RemoveTimer(FakeTimer timer)
    {
        lock (_timers)
        {
            _timers.Remove(timer);
        }
    }

    private sealed class FakeTimer : ITimer
    {
        private readonly FakeTimeProvider _owner;
        private readonly TimerCallback _callback;
        private readonly object? _state;
        private long _nextTick;
        private TimeSpan _period;
        private bool _disposed;

        public FakeTimer(
            FakeTimeProvider owner,
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            _owner = owner;
            _callback = callback;
            _state = state;
            _period = period;
            _nextTick = dueTime == Timeout.InfiniteTimeSpan
                ? long.MaxValue
                : owner._timestamp + dueTime.Ticks;
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (_disposed)
            {
                return false;
            }

            _period = period;
            _nextTick = dueTime == Timeout.InfiniteTimeSpan
                ? long.MaxValue
                : _owner._timestamp + dueTime.Ticks;
            return true;
        }

        public void OnAdvance(long currentTimestamp)
        {
            if (_disposed || currentTimestamp < _nextTick)
            {
                return;
            }

            _nextTick = _period == Timeout.InfiniteTimeSpan || _period <= TimeSpan.Zero
                ? long.MaxValue
                : currentTimestamp + _period.Ticks;
            _callback(_state);
        }

        public void Dispose()
        {
            _disposed = true;
            _owner.RemoveTimer(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
