using System.Windows;

namespace ScadaHmiWaterTank.Services
{
    public sealed class WpfUiDispatcher : IUiDispatcher
    {
        public void Invoke(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.CheckAccess())
            {
                action();
                return;
            }

            if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            {
                return;
            }

            dispatcher.Invoke(action);
        }
    }
}
