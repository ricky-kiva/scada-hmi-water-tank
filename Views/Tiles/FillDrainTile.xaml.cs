using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
    }
}
