using ScadaHmiWaterTank.Models;
using ScadaHmiWaterTank.Tests.Services;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Tests.ViewModels;

public sealed class TankLevelViewModelTests
{
    [Fact]
    public void Snapshot_UpdatesLevelAndText()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new TankLevelViewModel(monitoring, new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot { TankLevel = 42.5 });

        Assert.Equal(42.5, viewModel.TankLevel);
        Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0.0} %", 42.5), viewModel.LevelText);
    }
}

public sealed class MachineControlViewModelTests
{
    [Fact]
    public void Snapshot_ReflectsMachineState()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService();
        var viewModel = new MachineControlViewModel(control, monitoring, new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot { MachineState = MachineState.Running });
        Assert.True(viewModel.IsRunning);
        Assert.False(viewModel.IsFault);
        Assert.False(viewModel.CanStart);

        monitoring.RaiseSnapshot(new TankSnapshot { MachineState = MachineState.Fault });
        Assert.True(viewModel.IsFault);
        Assert.False(viewModel.CanStart);
        Assert.Equal("Fault", viewModel.StateText);
    }

    [Fact]
    public async Task StartAndStop_SendMachineCommands()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService();
        var viewModel = new MachineControlViewModel(control, monitoring, new ImmediateUiDispatcher());

        await viewModel.StartCommand.ExecuteAsync(null);
        await viewModel.StopCommand.ExecuteAsync(null);

        Assert.Equal([true, false], control.MachineCommands);
    }

    [Fact]
    public async Task CommandFailure_ShowsError()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService { Failure = new InvalidOperationException("offline") };
        var viewModel = new MachineControlViewModel(control, monitoring, new ImmediateUiDispatcher());

        await viewModel.StartCommand.ExecuteAsync(null);

        Assert.Equal("offline", viewModel.ErrorMessage);
    }
}

public sealed class FillDrainViewModelTests
{
    [Fact]
    public async Task RapidChanges_DebounceToLastValue()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService();
        var viewModel = new FillDrainViewModel(
            control,
            monitoring,
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(20));

        viewModel.FillCommand = 10;
        viewModel.FillCommand = 20;
        viewModel.FillCommand = 30;
        await Task.Delay(150);

        Assert.Equal([30.0], control.FillCommands);
    }

    [Fact]
    public async Task Flush_WritesFinalValueImmediately()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService();
        var viewModel = new FillDrainViewModel(
            control,
            monitoring,
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(500));

        viewModel.FillCommand = 55;
        await viewModel.FlushFillAsync();

        Assert.Equal([55.0], control.FillCommands);
    }

    [Fact]
    public async Task FillOff_WritesZeroImmediately()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService();
        var viewModel = new FillDrainViewModel(
            control,
            monitoring,
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(500));
        viewModel.FillCommand = 40;

        await viewModel.FillOffCommand.ExecuteAsync(null);

        Assert.Equal(0.0, viewModel.FillCommand);
        Assert.Equal([0.0], control.FillCommands);
    }

    [Fact]
    public void Snapshot_SyncsSetpointsWhenNothingPending()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService();
        var viewModel = new FillDrainViewModel(control, monitoring, new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot { FillCommand = 25, DrainCommand = 40 });

        Assert.Equal(25, viewModel.FillCommand);
        Assert.Equal(40, viewModel.DrainCommand);
    }

    [Theory]
    [InlineData(150.0, 100.0)]
    [InlineData(-5.0, 0.0)]
    public void FillCommand_ClampsRange(double input, double expected)
    {
        var viewModel = new FillDrainViewModel(
            new FakeMachineControlService(),
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher());

        viewModel.FillCommand = input;

        Assert.Equal(expected, viewModel.FillCommand);
    }

    [Fact]
    public async Task WriteFailure_ShowsError()
    {
        var control = new FakeMachineControlService { Failure = new InvalidOperationException("write failed") };
        var viewModel = new FillDrainViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(20));

        viewModel.FillCommand = 50;
        await Task.Delay(100);

        Assert.Equal("write failed", viewModel.ErrorMessage);
    }
}

public sealed class AlarmStatusViewModelTests
{
    [Fact]
    public void Snapshot_MirrorsPlcFlags()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new AlarmStatusViewModel(monitoring, new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            TankLevel = 100,
            AlarmThreshold = 10,
            Alarm = new AlarmState
            {
                TankFault = true,
                HighLevelAlarm = true,
                AlarmActive = true,
                Code = AlarmCode.HighLevelAlarm | AlarmCode.TankFault
            }
        });

        Assert.True(viewModel.AlarmActive);
        Assert.True(viewModel.TankFault);
        Assert.True(viewModel.HighLevelAlarm);
        Assert.Equal("Alarm active", viewModel.StatusText);
        Assert.Equal("Active", viewModel.FaultText);
        Assert.Equal("Active", viewModel.HighLevelText);
    }

    [Fact]
    public void Snapshot_DoesNotEvaluateThresholdLocally()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new AlarmStatusViewModel(monitoring, new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            TankLevel = 99,
            AlarmThreshold = 10,
            Alarm = AlarmState.Normal
        });

        Assert.False(viewModel.AlarmActive);
        Assert.Equal("Normal", viewModel.StatusText);
    }
}

public sealed class AlarmThresholdViewModelTests
{
    [Fact]
    public void Snapshot_SyncsThresholdWhenNothingPending()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new AlarmThresholdViewModel(
            new FakeMachineControlService(),
            monitoring,
            new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot { AlarmThreshold = 65 });

        Assert.Equal(65, viewModel.AlarmThreshold);
    }

    [Fact]
    public async Task Flush_WritesThresholdImmediately()
    {
        var control = new FakeMachineControlService();
        var viewModel = new AlarmThresholdViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(500));

        viewModel.AlarmThreshold = 90;
        await viewModel.FlushAsync();

        Assert.Equal([90.0], control.ThresholdCommands);
    }
}
