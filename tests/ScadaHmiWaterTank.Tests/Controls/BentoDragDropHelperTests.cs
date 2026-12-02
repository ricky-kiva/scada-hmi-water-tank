using System.Windows.Controls;
using System.Windows.Documents;
using ScadaHmiWaterTank.Controls;
using ScadaHmiWaterTank.Tests.ViewModels;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Tests.Controls;

public sealed class BentoDragDropHelperTests
{
    [Fact]
    public void TryGetDraggedTile_ResolvesConcreteTileSubclass()
    {
        RunOnSta(() =>
        {
            var tile = new TankLevelViewModel(
                new Services.FakeTankMonitoringService(),
                new ImmediateUiDispatcher());

            var data = BentoDragDropHelper.CreateDragData(tile);
            var resolved = BentoDragDropHelper.TryGetDraggedTile(data);

            Assert.Same(tile, resolved);
        });
    }

    [Fact]
    public void FindTileAndDragHandle_FromInlineRunInsideTextBlock_ResolvesTileWithoutThrowing()
    {
        RunOnSta(() =>
        {
            var tile = new TankLevelViewModel(
                new Services.FakeTankMonitoringService(),
                new ImmediateUiDispatcher());

            var run = new Run("Grip");
            var textBlock = new TextBlock(run);
            var handle = new Border { Tag = "DragHandle", Child = textBlock };
            var card = new Border { DataContext = tile, Child = handle };

            Assert.True(BentoDragDropHelper.IsWithinDragHandle(run));
            Assert.Same(tile, BentoDragDropHelper.FindTile(run));
            Assert.Same(card.Child, handle);
        });
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
