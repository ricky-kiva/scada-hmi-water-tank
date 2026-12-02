using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Views.Tiles
{
    public partial class FillDrainTile : UserControl
    {
        public FillDrainTile()
        {
            InitializeComponent();
            FillSlider.AddHandler(
                Thumb.DragCompletedEvent,
                new DragCompletedEventHandler(OnFillDragCompleted));
            DrainSlider.AddHandler(
                Thumb.DragCompletedEvent,
                new DragCompletedEventHandler(OnDrainDragCompleted));
        }

        private async void OnFillDragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (DataContext is FillDrainViewModel viewModel)
            {
                await viewModel.FlushFillAsync();
            }
        }

        private async void OnDrainDragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (DataContext is FillDrainViewModel viewModel)
            {
                await viewModel.FlushDrainAsync();
            }
        }

        private void OnFillInputGotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (DataContext is FillDrainViewModel viewModel)
            {
                viewModel.IsEditingFill = true;
            }
        }

        private async void OnFillInputLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (DataContext is FillDrainViewModel viewModel)
            {
                await viewModel.CommitFillInputAsync();
            }
        }

        private async void OnFillInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is FillDrainViewModel viewModel)
            {
                await viewModel.CommitFillInputAsync();
                Keyboard.ClearFocus();
                e.Handled = true;
            }
        }

        private void OnDrainInputGotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (DataContext is FillDrainViewModel viewModel)
            {
                viewModel.IsEditingDrain = true;
            }
        }

        private async void OnDrainInputLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (DataContext is FillDrainViewModel viewModel)
            {
                await viewModel.CommitDrainInputAsync();
            }
        }

        private async void OnDrainInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is FillDrainViewModel viewModel)
            {
                await viewModel.CommitDrainInputAsync();
                Keyboard.ClearFocus();
                e.Handled = true;
            }
        }
    }
}
