namespace ScadaHmiWaterTank.Services
{
    /// <summary>
    /// Marshals service events onto the WPF dispatcher without coupling ViewModels to WPF.
    /// </summary>
    public interface IUiDispatcher
    {
        void Invoke(Action action);
    }
}
