using System.Windows;
using Microsoft.Win32;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Views
{
    public partial class SettingsDialog : Window
    {
        private readonly SettingsViewModel _viewModel;

        public SettingsDialog(SettingsViewModel viewModel)
        {
            ArgumentNullException.ThrowIfNull(viewModel);

            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            viewModel.Saved += OnSaved;
            Closed += OnClosed;
        }

        private void OnBrowseBackupFolderClick(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog
            {
                Title = "Select database backup export folder",
                InitialDirectory = _viewModel.BackupExportPath
            };

            if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
            {
                _viewModel.BackupExportPath = dialog.FolderName;
            }
        }

        private void OnSaved(object? sender, EventArgs e)
        {
            DialogResult = true;
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            _viewModel.Saved -= OnSaved;
            Closed -= OnClosed;
        }
    }
}
