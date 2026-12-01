namespace ScadaHmiWaterTank.Modbus
{
    /// <summary>
    /// Narrow transport boundary that keeps NModbus out of the service and lets tests
    /// exercise protocol behavior without a PLC.
    /// </summary>
    internal interface IModbusClientTransport : IAsyncDisposable
    {
        bool IsConnected { get; }

        Task ConnectAsync(CancellationToken cancellationToken);

        Task DisconnectAsync();

        Task<bool[]> ReadDiscreteInputsAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken);

        Task<ushort[]> ReadInputRegistersAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken);

        Task<bool[]> ReadCoilsAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken);

        Task<ushort[]> ReadHoldingRegistersAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken);

        Task WriteSingleCoilAsync(
            ushort address,
            bool value,
            CancellationToken cancellationToken);

        Task WriteMultipleRegistersAsync(
            ushort startAddress,
            ushort[] values,
            CancellationToken cancellationToken);
    }
}
