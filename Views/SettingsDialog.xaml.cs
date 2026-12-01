using System.Windows;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Views
{
    public partial class SettingsDialog : Window
    {
        public SettingsDialog(SettingsViewModel viewModel)
        {
            ArgumentNullException.ThrowIfNull(viewModel);

            InitializeComponent();
            DataContext = viewModel;
            viewModel.Saved += OnSaved;
            Closed += (_, _) => viewModel.Saved -= OnSaved;
        }

        private void OnSaved(object? sender, EventArgs e)
        {
            DialogResult = true;
        }
    }
}
