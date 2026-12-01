using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Tests.Models;

public sealed class TankSnapshotTests
{
    [Fact]
    public void Defaults_RepresentStoppedMachineWithNoAlarms()
    {
        var snapshot = new TankSnapshot();

        Assert.Equal(0d, snapshot.TankLevel);
        Assert.Equal(MachineState.Stopped, snapshot.MachineState);
        Assert.False(snapshot.Alarm.TankFault);
        Assert.False(snapshot.Alarm.HighLevelAlarm);
        Assert.False(snapshot.Alarm.AlarmActive);
        Assert.Equal(AlarmCode.None, snapshot.Alarm.Code);
        Assert.Equal((ushort)0, snapshot.PlcHeartbeat);
        Assert.False(snapshot.SimCommsOk);
        Assert.Equal(80.0, snapshot.AlarmThreshold);
    }

    [Fact]
    public void NormalAlarm_IsInactive()
    {
        Assert.False(AlarmState.Normal.TankFault);
        Assert.False(AlarmState.Normal.HighLevelAlarm);
        Assert.False(AlarmState.Normal.AlarmActive);
        Assert.Equal(AlarmCode.None, AlarmState.Normal.Code);
    }
}
