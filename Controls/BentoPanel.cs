using System.Windows;
using System.Windows.Controls;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Two-column Bento panel. Span-1 tiles are square; span-2 tiles use the full width at a
    /// shorter fixed ratio. Ordering comes from the bound collection.
    /// </summary>
    public sealed class BentoPanel : Panel
    {
        private const double Gap = 16;
        private const double WideHeightRatio = 0.55;
        private const double MinimumWideHeight = 200;

        public static readonly DependencyProperty SpanProperty = DependencyProperty.RegisterAttached(
            "Span",
            typeof(int),
            typeof(BentoPanel),
            new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsMeasure));

        private readonly List<(UIElement Child, Rect Bounds)> _arrangedChildren = [];

        public static int GetSpan(DependencyObject element)
        {
            return (int)element.GetValue(SpanProperty);
        }

        public static void SetSpan(DependencyObject element, int value)
        {
            element.SetValue(SpanProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var width = double.IsInfinity(availableSize.Width) ? 800.0 : availableSize.Width;
            var columnWidth = Math.Max(0.0, (width - Gap) / 2.0);

            _arrangedChildren.Clear();

            var y = 0.0;
            var rowHeight = 0.0;
            var column = 0;

            foreach (UIElement child in InternalChildren)
            {
                var span = Math.Clamp(GetSpan(child), 1, 2);

                if (span == 2 && column == 1)
                {
                    y += rowHeight + Gap;
                    column = 0;
                    rowHeight = 0;
                }

                var height = span == 2
                    ? Math.Max(MinimumWideHeight, columnWidth * WideHeightRatio)
                    : columnWidth;
                var x = span == 2 ? 0.0 : column * (columnWidth + Gap);
                var childWidth = span == 2 ? width : columnWidth;
                var bounds = new Rect(x, y, childWidth, height);

                child.Measure(new Size(childWidth, height));
                _arrangedChildren.Add((child, bounds));

                rowHeight = Math.Max(rowHeight, height);

                if (span == 2)
                {
                    y += height + Gap;
                    column = 0;
                    rowHeight = 0;
                }
                else if (++column == 2)
                {
                    y += rowHeight + Gap;
                    column = 0;
                    rowHeight = 0;
                }
            }

            var totalHeight = y + (column > 0 ? rowHeight + Gap : 0);
            return new Size(width, totalHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            foreach (var (child, bounds) in _arrangedChildren)
            {
                child.Arrange(bounds);
            }

            return finalSize;
        }
    }
}
