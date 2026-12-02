using System.Globalization;

namespace ScadaHmiWaterTank.ViewModels
{
    /// <summary>
    /// Coalesces rapid percent changes into one write after a short debounce, serializes
    /// outbound writes, and provides an immediate path for release/OFF actions.
    /// </summary>
    internal sealed class PercentCommandChannel : IDisposable
    {
        public static bool TryParseClampedPercent(string? raw, out double percent)
        {
            percent = 0.0;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var cleaned = raw.Replace("%", string.Empty, StringComparison.Ordinal).Trim();
            if (!double.TryParse(cleaned, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed)
                && !double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                && !double.TryParse(cleaned.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return false;
            }

            if (!double.IsFinite(parsed))
            {
                return false;
            }

            percent = Math.Clamp(parsed, 0.0, 100.0);
            return true;
        }
        private readonly Func<double, Task> _write;
        private readonly TimeSpan _debounce;
        private readonly object _gate = new();
        private readonly SemaphoreSlim _writeGate = new(1, 1);

        private CancellationTokenSource? _pending;
        private double _latest;
        private long _generation;
        private bool _hasPending;
        private bool _disposed;

        public PercentCommandChannel(Func<double, Task> write, TimeSpan debounce)
        {
            ArgumentNullException.ThrowIfNull(write);
            _write = write;
            _debounce = debounce;
        }

        public event EventHandler<string>? WriteFailed;

        public event EventHandler? WriteSucceeded;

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
            if (!double.IsFinite(value))
            {
                return;
            }

            CancellationTokenSource pending;
            long generation;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _latest = value;
                _hasPending = true;
                generation = ++_generation;
                _pending?.Cancel();
                _pending = new CancellationTokenSource();
                pending = _pending;
            }

            _ = WriteAfterDelayAsync(value, generation, pending);
        }

        public async Task FlushAsync()
        {
            var (value, generation, pending) = CancelPendingAndCaptureLatest();
            pending?.Cancel();
            await WriteCoreAsync(value, generation).ConfigureAwait(false);
        }

        public async Task WriteImmediateAsync(double value)
        {
            if (!double.IsFinite(value))
            {
                return;
            }

            CancellationTokenSource? pending;
            long generation;

            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }

                _latest = value;
                generation = ++_generation;
                pending = _pending;
                _pending = null;
                _hasPending = false;
            }

            pending?.Cancel();
            await WriteCoreAsync(value, generation).ConfigureAwait(false);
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
                ++_generation;
                pending = _pending;
                _pending = null;
                _hasPending = false;
            }

            pending?.Cancel();
        }

        private (double Value, long Generation, CancellationTokenSource? Pending) CancelPendingAndCaptureLatest()
        {
            lock (_gate)
            {
                var pending = _pending;
                _pending = null;
                _hasPending = false;
                var generation = ++_generation;
                return (_latest, generation, pending);
            }
        }

        private async Task WriteAfterDelayAsync(
            double value,
            long generation,
            CancellationTokenSource pending)
        {
            try
            {
                await Task.Delay(_debounce, pending.Token).ConfigureAwait(false);
                pending.Token.ThrowIfCancellationRequested();
                await WriteCoreAsync(value, generation).ConfigureAwait(false);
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

                pending.Dispose();
            }
        }

        private async Task WriteCoreAsync(double value, long generation)
        {
            await _writeGate.WaitAsync().ConfigureAwait(false);
            try
            {
                lock (_gate)
                {
                    if (_disposed || generation != _generation)
                    {
                        return;
                    }
                }

                await _write(value).ConfigureAwait(false);
                WriteSucceeded?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception exception)
            {
                WriteFailed?.Invoke(this, exception.Message);
            }
            finally
            {
                _writeGate.Release();
            }
        }
    }
}
