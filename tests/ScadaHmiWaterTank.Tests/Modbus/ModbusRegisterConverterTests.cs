using ScadaHmiWaterTank.Modbus;

namespace ScadaHmiWaterTank.Tests.Modbus;

public sealed class ModbusRegisterConverterTests
{
    [Fact]
    public void EncodeFloat32_80_UsesAbcdWordOrder()
    {
        var registers = ModbusRegisterConverter.EncodeFloat32(80.0);

        Assert.Equal([0x42A0, 0x0000], registers);
    }

    [Fact]
    public void DecodeFloat32_AbcdWords_Returns80()
    {
        var value = ModbusRegisterConverter.DecodeFloat32([0x42A0, 0x0000]);

        Assert.Equal(80.0, value);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(100.0)]
    [InlineData(42.5)]
    [InlineData(-12.5)]
    [InlineData(0.001)]
    public void Float32_RoundTrips(double value)
    {
        var registers = ModbusRegisterConverter.EncodeFloat32(value);

        Assert.Equal(value, ModbusRegisterConverter.DecodeFloat32(registers), precision: 6);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(1e300)]
    public void EncodeFloat32_RejectsNonFiniteOrOutOfFloatRange(double value)
    {
        Assert.Throws<ArgumentException>(() => ModbusRegisterConverter.EncodeFloat32(value));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void DecodeFloat32_RequiresExactlyTwoRegisters(int length)
    {
        var registers = new ushort[length];

        Assert.Throws<ArgumentException>(() => ModbusRegisterConverter.DecodeFloat32(registers));
    }

    [Theory]
    [InlineData(-5.0, 0.0)]
    [InlineData(0.0, 0.0)]
    [InlineData(50.0, 50.0)]
    [InlineData(100.0, 100.0)]
    [InlineData(105.0, 100.0)]
    public void ClampPercent_ClampsToContractRange(double input, double expected)
    {
        Assert.Equal(expected, ModbusRegisterConverter.ClampPercent(input));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ClampPercent_RejectsNonFinite(double value)
    {
        Assert.Throws<ArgumentException>(() => ModbusRegisterConverter.ClampPercent(value));
    }

    [Fact]
    public void EncodePercent_ClampsBeforeEncoding()
    {
        Assert.Equal([0x0000, 0x0000], ModbusRegisterConverter.EncodePercent(-10.0));
        Assert.Equal([0x42C8, 0x0000], ModbusRegisterConverter.EncodePercent(150.0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(65535)]
    public void EncodeUInt16_ValidValues(int value)
    {
        var register = ModbusRegisterConverter.EncodeUInt16(value);

        Assert.Equal(value, register);
        Assert.Equal((ushort)value, ModbusRegisterConverter.DecodeUInt16(register));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public void EncodeUInt16_RejectsOutOfRange(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusRegisterConverter.EncodeUInt16(value));
    }

    [Fact]
    public void Bool_RoundTripsAndTreatsNonZeroAsTrue()
    {
        Assert.Equal((ushort)1, ModbusRegisterConverter.EncodeBool(true));
        Assert.Equal((ushort)0, ModbusRegisterConverter.EncodeBool(false));
        Assert.True(ModbusRegisterConverter.DecodeBool(1));
        Assert.True(ModbusRegisterConverter.DecodeBool(2));
        Assert.False(ModbusRegisterConverter.DecodeBool(0));
    }
}
