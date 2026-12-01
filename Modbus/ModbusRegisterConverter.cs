using System.Buffers.Binary;

namespace ScadaHmiWaterTank.Modbus
{
    /// <summary>
    /// Pure register conversions defined by the PLC-SCADA contract:
    /// FLOAT32 is big-endian, most-significant word first (<c>ABCD</c>), scaling 1.0.
    /// </summary>
    public static class ModbusRegisterConverter
    {
        public static ushort[] EncodeFloat32(double value)
        {
            var single = ToFiniteSingle(value);

            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteSingleBigEndian(bytes, single);

            return
            [
                BinaryPrimitives.ReadUInt16BigEndian(bytes),
                BinaryPrimitives.ReadUInt16BigEndian(bytes[2..])
            ];
        }

        public static double DecodeFloat32(ReadOnlySpan<ushort> registers)
        {
            if (registers.Length != 2)
            {
                throw new ArgumentException("FLOAT32 requires exactly two registers.", nameof(registers));
            }

            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt16BigEndian(bytes, registers[0]);
            BinaryPrimitives.WriteUInt16BigEndian(bytes[2..], registers[1]);

            return BinaryPrimitives.ReadSingleBigEndian(bytes);
        }

        public static double ClampPercent(double value)
        {
            if (!double.IsFinite(value))
            {
                throw new ArgumentException("Percent values must be finite.", nameof(value));
            }

            return Math.Clamp(value, 0.0, 100.0);
        }

        public static ushort[] EncodePercent(double percent)
        {
            return EncodeFloat32(ClampPercent(percent));
        }

        public static ushort EncodeUInt16(int value)
        {
            if (value is < ushort.MinValue or > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    "UINT16 values must be between 0 and 65535.");
            }

            return (ushort)value;
        }

        public static ushort DecodeUInt16(ushort register)
        {
            return register;
        }

        public static ushort EncodeBool(bool value)
        {
            return value ? (ushort)1 : (ushort)0;
        }

        public static bool DecodeBool(ushort register)
        {
            return register != 0;
        }

        private static float ToFiniteSingle(double value)
        {
            var single = (float)value;

            if (!float.IsFinite(single))
            {
                throw new ArgumentException(
                    "FLOAT32 values must be finite and within single-precision range.",
                    nameof(value));
            }

            return single;
        }
    }
}
