using ScadaHmiWaterTank.Common;
using ScadaHmiWaterTank.Data;
using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Services;

namespace ScadaHmiWaterTank.Tests.Services;

internal sealed class FakeModbusCommunicationService : IModbusCommunicationService
{
    public bool IsConnected { get; private set; }

    public TankSnapshot? LatestSnapshot { get; set; }

    public bool ConnectCalled { get; private set; }

    public bool StartPollingCalled { get; private set; }

    public bool StopPollingCalled { get; private set; }

    public bool DisconnectCalled { get; private set; }

    public bool Disposed { get; private set; }

    public Exception? ConnectException { get; set; }

    public List<double> FillWrites { get; } = [];

    public List<double> DrainWrites { get; } = [];

    public List<double> ThresholdWrites { get; } = [];

    public List<bool> MachineWrites { get; } = [];

    public event EventHandler<TankSnapshot>? SnapshotReceived;

    public event EventHandler<bool>? ConnectionStateChanged;

    public void SetConnected()
    {
        IsConnected = true;
    }

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ConnectCalled = true;
        if (ConnectException is not null)
        {
            throw ConnectException;
        }

        IsConnected = true;
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        DisconnectCalled = true;
        IsConnected = false;
        return Task.CompletedTask;
    }

    public Task<TankSnapshot> ReadSnapshotAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(LatestSnapshot ?? new TankSnapshot());
    }

    public Task WriteFillCommandAsync(double percent, CancellationToken cancellationToken = default)
    {
        FillWrites.Add(percent);
        return Task.CompletedTask;
    }

    public Task WriteDrainCommandAsync(double percent, CancellationToken cancellationToken = default)
    {
        DrainWrites.Add(percent);
        return Task.CompletedTask;
    }

    public Task WriteAlarmThresholdAsync(double percent, CancellationToken cancellationToken = default)
    {
        ThresholdWrites.Add(percent);
        return Task.CompletedTask;
    }

    public Task WriteMachineCommandAsync(bool run, CancellationToken cancellationToken = default)
    {
        MachineWrites.Add(run);
        return Task.CompletedTask;
    }

    public Task StartPollingAsync(CancellationToken cancellationToken = default)
    {
        StartPollingCalled = true;
        return Task.CompletedTask;
    }

    public Task StopPollingAsync()
    {
        StopPollingCalled = true;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }

    public void RaiseSnapshot(TankSnapshot snapshot)
    {
        LatestSnapshot = snapshot;
        SnapshotReceived?.Invoke(this, snapshot);
    }

    public void RaiseConnection(bool connected)
    {
        IsConnected = connected;
        ConnectionStateChanged?.Invoke(this, connected);
    }
}

internal sealed class FakeTankMonitoringService : ITankMonitoringService
{
    public TankSnapshot? CurrentSnapshot { get; private set; }

    public bool IsConnected { get; private set; }

    public int StartCount { get; private set; }

    public int StopCount { get; private set; }

    public Exception? StartException { get; set; }

    public bool ConnectOnStart { get; set; }

    public event EventHandler<TankSnapshot>? SnapshotUpdated;

    public event EventHandler<bool>? ConnectionStateChanged;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        StartCount++;
        if (StartException is not null)
        {
            throw StartException;
        }

        if (ConnectOnStart)
        {
            IsConnected = true;
            ConnectionStateChanged?.Invoke(this, true);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        StopCount++;
        return Task.CompletedTask;
    }

    public void RaiseSnapshot(TankSnapshot snapshot)
    {
        CurrentSnapshot = snapshot;
        SnapshotUpdated?.Invoke(this, snapshot);
    }

    public void RaiseConnection(bool connected)
    {
        IsConnected = connected;
        ConnectionStateChanged?.Invoke(this, connected);
    }

    public void SetConnected(bool connected)
    {
        IsConnected = connected;
    }
}

internal sealed class FakeMachineControlService : IMachineControlService
{
    public List<bool> MachineCommands { get; } = [];

    public List<double> FillCommands { get; } = [];

    public List<double> DrainCommands { get; } = [];

    public List<double> ThresholdCommands { get; } = [];

    public Exception? Failure { get; set; }

    public Task SetMachineRunningAsync(bool running, CancellationToken cancellationToken = default)
    {
        ThrowIfConfigured();
        MachineCommands.Add(running);
        return Task.CompletedTask;
    }

    public Task SetFillCommandAsync(double percent, CancellationToken cancellationToken = default)
    {
        ThrowIfConfigured();
        FillCommands.Add(percent);
        return Task.CompletedTask;
    }

    public Task SetDrainCommandAsync(double percent, CancellationToken cancellationToken = default)
    {
        ThrowIfConfigured();
        DrainCommands.Add(percent);
        return Task.CompletedTask;
    }

    public Task SetAlarmThresholdAsync(double percent, CancellationToken cancellationToken = default)
    {
        ThrowIfConfigured();
        ThresholdCommands.Add(percent);
        return Task.CompletedTask;
    }

    private void ThrowIfConfigured()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}

internal sealed class FakeDataLoggingService : IDataLoggingService
{
    public bool IsRunning { get; private set; }

    public int StartCount { get; private set; }

    public int StopCount { get; private set; }

    public Exception? StartException { get; set; }

    public event EventHandler<DataLoggingException>? LoggingFailed;

    public event EventHandler? LoggingSucceeded;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        StartCount++;
        if (StartException is not null)
        {
            throw StartException;
        }

        IsRunning = true;
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        StopCount++;
        IsRunning = false;
        return Task.CompletedTask;
    }

    public void RaiseFailure(DataLoggingException exception)
    {
        LoggingFailed?.Invoke(this, exception);
    }

    public void RaiseSucceeded()
    {
        LoggingSucceeded?.Invoke(this, EventArgs.Empty);
    }
}

internal sealed class FakeDatabaseInitializer : IDatabaseInitializer
{
    public int InitializeCount { get; private set; }

    public Exception? Failure { get; set; }

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        InitializeCount++;
        if (Failure is not null)
        {
            throw Failure;
        }

        return Task.CompletedTask;
    }
}
