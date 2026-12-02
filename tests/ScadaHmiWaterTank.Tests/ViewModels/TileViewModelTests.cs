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

    [Fact]
    public void Snapshot_UpdatesRateThresholdAndAlarmFlag()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new TankLevelViewModel(monitoring, new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            TankLevel = 82.0,
            TankLevelRateOfChange = 1.4,
            AlarmThreshold = 80.0,
            Alarm = new AlarmState { HighLevelAlarm = true, AlarmActive = true }
        });

        Assert.Equal(80.0, viewModel.AlarmThreshold);
        Assert.True(viewModel.IsAlarmActive);
        Assert.Contains(
            string.Format(System.Globalization.CultureInfo.CurrentCulture, "+{0:0.0} %/s", 1.4),
            viewModel.RateOfChangeText);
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

    [Fact]
    public async Task ToggleCommand_StartsWhenStoppedAndStopsWhenRunning()
    {
        var monitoring = new FakeTankMonitoringService();
        var control = new FakeMachineControlService();
        var viewModel = new MachineControlViewModel(control, monitoring, new ImmediateUiDispatcher());

        Assert.Equal("Stopped", viewModel.CircleLabel);
        await viewModel.ToggleCommand.ExecuteAsync(null);
        Assert.Equal([true], control.MachineCommands);

        monitoring.RaiseSnapshot(new TankSnapshot { MachineState = MachineState.Running });
        Assert.Equal("Running", viewModel.CircleLabel);
        await viewModel.ToggleCommand.ExecuteAsync(null);
        Assert.Equal([true, false], control.MachineCommands);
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
        await WaitUntilAsync(() => control.FillCommands.Count > 0);
        await Task.Delay(30);

        Assert.Equal([30.0], control.FillCommands);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(3);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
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
        await WaitUntilAsync(() => !string.IsNullOrEmpty(viewModel.ErrorMessage));

        Assert.Equal("write failed", viewModel.ErrorMessage);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public async Task FillCommand_NonFiniteInput_IsIgnoredWithoutTransmitting(double invalidValue)
    {
        var control = new FakeMachineControlService();
        var viewModel = new FillDrainViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(20));

        viewModel.FillCommand = invalidValue;
        await Task.Delay(60);

        Assert.Equal(0.0, viewModel.FillCommand);
        Assert.Empty(control.FillCommands);
    }

    [Fact]
    public async Task SubsequentWriteSuccess_ClearsErrorMessage()
    {
        var control = new FakeMachineControlService { Failure = new InvalidOperationException("offline") };
        var viewModel = new FillDrainViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(20));

        await viewModel.FillOffCommand.ExecuteAsync(null);
        Assert.Equal("offline", viewModel.ErrorMessage);

        control.Failure = null;
        await viewModel.FillOffCommand.ExecuteAsync(null);
        Assert.Equal(string.Empty, viewModel.ErrorMessage);
    }

    [Fact]
    public void Span_IsSquare()
    {
        var viewModel = new FillDrainViewModel(
            new FakeMachineControlService(),
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher());

        Assert.Equal(1, viewModel.Span);
        Assert.Equal("Fill & Drain Valves", viewModel.Title);
    }

    [Fact]
    public async Task CommitFillInputAsync_ValidText_ClampsAndWritesImmediately()
    {
        var control = new FakeMachineControlService();
        var viewModel = new FillDrainViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(500))
        {
            FillInputText = "125"
        };

        await viewModel.CommitFillInputAsync();

        Assert.Equal(100.0, viewModel.FillCommand);
        Assert.Equal([100.0], control.FillCommands);
    }

    [Fact]
    public async Task CommitDrainInputAsync_InvalidText_RevertsWithoutWriting()
    {
        var control = new FakeMachineControlService();
        var viewModel = new FillDrainViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(500));
        viewModel.DrainCommand = 35;
        viewModel.DrainInputText = "abc";

        await viewModel.CommitDrainInputAsync();

        Assert.Equal(35.0, viewModel.DrainCommand);
        Assert.Equal("35.0", viewModel.DrainInputText.Replace(',', '.'));
        Assert.Empty(control.DrainCommands);
    }
}

public sealed class AlarmStatusViewModelTests
{
    [Fact]
    public void Snapshot_SetsLampTextForNormalHighLevelAndTankFault()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new AlarmStatusViewModel(
            new FakeMachineControlService(),
            monitoring,
            new ImmediateUiDispatcher());

        Assert.Equal("Alarm Status", viewModel.Title);
        Assert.Equal("Normal", viewModel.LampText);

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Alarm = new AlarmState
            {
                TankFault = false,
                HighLevelAlarm = true,
                AlarmActive = true,
                Code = AlarmCode.HighLevelAlarm
            }
        });
        Assert.Equal("High Level", viewModel.LampText);

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            Alarm = new AlarmState
            {
                TankFault = true,
                HighLevelAlarm = true,
                AlarmActive = true,
                Code = AlarmCode.HighLevelAlarm | AlarmCode.TankFault
            }
        });
        Assert.Equal("Tank Fault", viewModel.LampText);
    }

    [Fact]
    public void Snapshot_DoesNotEvaluateThresholdLocally()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new AlarmStatusViewModel(
            new FakeMachineControlService(),
            monitoring,
            new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot
        {
            TankLevel = 99,
            AlarmThreshold = 10,
            Alarm = AlarmState.Normal
        });

        Assert.False(viewModel.AlarmActive);
        Assert.Equal("Normal", viewModel.LampText);
    }

    [Fact]
    public void Snapshot_SyncsThresholdWhenNothingPending()
    {
        var monitoring = new FakeTankMonitoringService();
        var viewModel = new AlarmStatusViewModel(
            new FakeMachineControlService(),
            monitoring,
            new ImmediateUiDispatcher());

        monitoring.RaiseSnapshot(new TankSnapshot { AlarmThreshold = 65 });

        Assert.Equal(65, viewModel.AlarmThreshold);
    }

    [Fact]
    public async Task FlushThresholdAsync_WritesThresholdImmediately()
    {
        var control = new FakeMachineControlService();
        var viewModel = new AlarmStatusViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(500));

        viewModel.AlarmThreshold = 90;
        await viewModel.FlushThresholdAsync();

        Assert.Equal([90.0], control.ThresholdCommands);
    }

    [Fact]
    public async Task CommitThresholdInputAsync_ValidAndInvalidInput_HandledCleanly()
    {
        var control = new FakeMachineControlService();
        var viewModel = new AlarmStatusViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(500))
        {
            ThresholdInputText = "72.5"
        };

        await viewModel.CommitThresholdInputAsync();
        Assert.Equal(72.5, viewModel.AlarmThreshold);
        Assert.Equal([72.5], control.ThresholdCommands);

        viewModel.ThresholdInputText = "bad";
        await viewModel.CommitThresholdInputAsync();
        Assert.Equal(72.5, viewModel.AlarmThreshold);
        Assert.Single(control.ThresholdCommands);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public async Task AlarmThreshold_NonFiniteInput_IsIgnoredWithoutTransmitting(double invalidValue)
    {
        var control = new FakeMachineControlService();
        var viewModel = new AlarmStatusViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(20));

        viewModel.AlarmThreshold = invalidValue;
        await Task.Delay(60);

        Assert.Equal(80.0, viewModel.AlarmThreshold);
        Assert.Empty(control.ThresholdCommands);
    }

    [Fact]
    public async Task WriteSuccess_AfterFailure_ClearsErrorMessage()
    {
        var control = new FakeMachineControlService { Failure = new InvalidOperationException("timeout") };
        var viewModel = new AlarmStatusViewModel(
            control,
            new FakeTankMonitoringService(),
            new ImmediateUiDispatcher(),
            TimeSpan.FromMilliseconds(20));

        viewModel.AlarmThreshold = 75;
        await viewModel.FlushThresholdAsync();
        Assert.Equal("timeout", viewModel.ErrorMessage);

        control.Failure = null;
        viewModel.AlarmThreshold = 70;
        await viewModel.FlushThresholdAsync();
        Assert.Equal(string.Empty, viewModel.ErrorMessage);
    }
}
