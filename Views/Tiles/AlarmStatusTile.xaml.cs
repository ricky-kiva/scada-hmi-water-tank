using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Views.Tiles
{
    public partial class AlarmStatusTile : UserControl
    {
        public AlarmStatusTile()
        {
            InitializeComponent();
            ThresholdSlider.AddHandler(
                Thumb.DragCompletedEvent,
                new DragCompletedEventHandler(OnThresholdDragCompleted));
        }

        private async void OnThresholdDragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (DataContext is AlarmStatusViewModel viewModel)
            {
                await viewModel.FlushThresholdAsync();
            }
        }

        private void OnThresholdInputGotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (DataContext is AlarmStatusViewModel viewModel)
            {
                viewModel.IsEditingThreshold = true;
            }
        }

        private async void OnThresholdInputLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (DataContext is AlarmStatusViewModel viewModel)
            {
                await viewModel.CommitThresholdInputAsync();
            }
        }

        private async void OnThresholdInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is AlarmStatusViewModel viewModel)
            {
                await viewModel.CommitThresholdInputAsync();
                Keyboard.ClearFocus();
                e.Handled = true;
            }
        }
    }
}
