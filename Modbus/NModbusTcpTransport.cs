using System.Net.Sockets;
using NModbus;
using NModbus.IO;

namespace ScadaHmiWaterTank.Modbus
{
    /// <summary>
    /// NModbus TCP implementation of the transport boundary. Unit ID is fixed per connection.
    /// </summary>
    internal sealed class NModbusTcpTransport : IModbusClientTransport
    {
        private readonly ModbusConnectionOptions _options;
        private TcpClient? _tcpClient;
        private IModbusMaster? _master;

        public NModbusTcpTransport(ModbusConnectionOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            _options = options;
        }

        public bool IsConnected => _master is not null;

        public async Task ConnectAsync(CancellationToken cancellationToken)
        {
            var tcpClient = new TcpClient();

            try
            {
                await tcpClient.ConnectAsync(_options.Host, _options.Port, cancellationToken)
                    .ConfigureAwait(false);

                var master = new ModbusFactory().CreateIpMaster(new TcpClientAdapter(tcpClient));
                master.Transport.ReadTimeout = _options.RequestTimeoutMs;
                master.Transport.WriteTimeout = _options.RequestTimeoutMs;

                _tcpClient = tcpClient;
                _master = master;
            }
            catch
            {
                tcpClient.Dispose();
                throw;
            }
        }

        public Task DisconnectAsync()
        {
            Dispose();
            return Task.CompletedTask;
        }

        public async Task<bool[]> ReadDiscreteInputsAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken)
        {
            return await GetMaster()
                .ReadInputsAsync(_options.UnitId, startAddress, count)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<ushort[]> ReadInputRegistersAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken)
        {
            return await GetMaster()
                .ReadInputRegistersAsync(_options.UnitId, startAddress, count)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<bool[]> ReadCoilsAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken)
        {
            return await GetMaster()
                .ReadCoilsAsync(_options.UnitId, startAddress, count)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task<ushort[]> ReadHoldingRegistersAsync(
            ushort startAddress,
            ushort count,
            CancellationToken cancellationToken)
        {
            return await GetMaster()
                .ReadHoldingRegistersAsync(_options.UnitId, startAddress, count)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task WriteSingleCoilAsync(
            ushort address,
            bool value,
            CancellationToken cancellationToken)
        {
            await GetMaster()
                .WriteSingleCoilAsync(_options.UnitId, address, value)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task WriteMultipleRegistersAsync(
            ushort startAddress,
            ushort[] values,
            CancellationToken cancellationToken)
        {
            await GetMaster()
                .WriteMultipleRegistersAsync(_options.UnitId, startAddress, values)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        private IModbusMaster GetMaster()
        {
            return _master ?? throw new InvalidOperationException("The Modbus transport is not connected.");
        }

        private void Dispose()
        {
            _master?.Transport.Dispose();
            _tcpClient?.Dispose();
            _master = null;
            _tcpClient = null;
        }
    }
}
