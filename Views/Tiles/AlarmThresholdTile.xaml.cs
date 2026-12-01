using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Views.Tiles
{
    public partial class AlarmThresholdTile : UserControl
    {
        public AlarmThresholdTile()
        {
            InitializeComponent();
            ThresholdSlider.AddHandler(
                Thumb.DragCompletedEvent,
                new DragCompletedEventHandler(OnThresholdDragCompleted));
        }

        private async void OnThresholdDragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (DataContext is AlarmThresholdViewModel viewModel)
            {
                await viewModel.FlushAsync();
            }
        }
    }
}
