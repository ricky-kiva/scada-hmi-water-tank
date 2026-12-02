using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using ScadaHmiWaterTank.ViewModels;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Encapsulates drag-and-drop payload encoding and safe visual/logical tree hit traversal.
    /// </summary>
    internal static class BentoDragDropHelper
    {
        public const string TileDragFormat = "ScadaHmiWaterTank.BentoTile";

        public static DataObject CreateDragData(BentoTileViewModel tile)
        {
            ArgumentNullException.ThrowIfNull(tile);
            return new DataObject(TileDragFormat, tile);
        }

        public static BentoTileViewModel? TryGetDraggedTile(IDataObject? data)
        {
            if (data is null)
            {
                return null;
            }

            return data.GetDataPresent(TileDragFormat)
                ? data.GetData(TileDragFormat) as BentoTileViewModel
                : null;
        }

        public static BentoTileViewModel? FindTile(DependencyObject? source)
        {
            while (source is not null)
            {
                if (source is FrameworkElement { DataContext: BentoTileViewModel tile })
                {
                    return tile;
                }

                source = GetParent(source);
            }

            return null;
        }

        public static bool IsWithinDragHandle(DependencyObject? source)
        {
            while (source is not null)
            {
                if (source is FrameworkElement { Tag: "DragHandle" })
                {
                    return true;
                }

                source = GetParent(source);
            }

            return false;
        }

        private static DependencyObject? GetParent(DependencyObject element)
        {
            if (element is Visual or Visual3D)
            {
                return VisualTreeHelper.GetParent(element);
            }

            if (element is ContentElement contentElement)
            {
                return ContentOperations.GetParent(contentElement) ?? LogicalTreeHelper.GetParent(contentElement);
            }

            return LogicalTreeHelper.GetParent(element);
        }
    }
}
