namespace ScadaHmiWaterTank.ViewModels
{
    /// <summary>
    /// Coalesces rapid percent changes into one write after a short debounce, with an
    /// immediate path for release/OFF actions.
    /// </summary>
    internal sealed class PercentCommandChannel : IDisposable
    {
        private readonly Func<double, Task> _write;
        private readonly TimeSpan _debounce;
        private readonly object _gate = new();

        private CancellationTokenSource? _pending;
        private double _latest;
        private bool _hasPending;
        private bool _disposed;

        public PercentCommandChannel(Func<double, Task> write, TimeSpan debounce)
        {
            ArgumentNullException.ThrowIfNull(write);
            _write = write;
            _debounce = debounce;
        }

        public event EventHandler<string>? WriteFailed;

        public bool HasPending
        {
            get
            {
                lock (_gate)
                {
                    return _hasPending;
                }
            }
        }

        public void Schedule(double value)
        {
            CancellationTokenSource pending;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _latest = value;
                _hasPending = true;
                _pending?.Cancel();
                _pending?.Dispose();
                _pending = new CancellationTokenSource();
                pending = _pending;
            }

            _ = WriteAfterDelayAsync(value, pending);
        }

        public async Task FlushAsync()
        {
            double value;
            CancellationTokenSource? pending;

            lock (_gate)
            {
                value = _latest;
                pending = _pending;
                _pending = null;
                _hasPending = false;
            }

            pending?.Cancel();
            pending?.Dispose();

            await WriteCoreAsync(value).ConfigureAwait(false);
        }

        public async Task WriteImmediateAsync(double value)
        {
            CancellationTokenSource? pending;

            lock (_gate)
            {
                _latest = value;
                pending = _pending;
                _pending = null;
                _hasPending = false;
            }

            pending?.Cancel();
            pending?.Dispose();

            await WriteCoreAsync(value).ConfigureAwait(false);
        }

        public void Dispose()
        {
            CancellationTokenSource? pending;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                pending = _pending;
                _pending = null;
                _hasPending = false;
            }

            pending?.Cancel();
            pending?.Dispose();
        }

        private async Task WriteAfterDelayAsync(double value, CancellationTokenSource pending)
        {
            try
            {
                await Task.Delay(_debounce, pending.Token).ConfigureAwait(false);
                pending.Token.ThrowIfCancellationRequested();
                await WriteCoreAsync(value).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                lock (_gate)
                {
                    if (ReferenceEquals(_pending, pending))
                    {
                        _pending = null;
                        _hasPending = false;
                    }
                }
            }
        }

        private async Task WriteCoreAsync(double value)
        {
            try
            {
                await _write(value).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                WriteFailed?.Invoke(this, exception.Message);
            }
        }
    }
}
