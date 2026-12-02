using System.Windows;
using System.Windows.Controls;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Responsive Bento panel: 4 columns on desktop widths, 3 on narrower windows.
    /// Span-1 tiles are square cells; span-2 tiles are 2:1 horizontal cells.
    /// </summary>
    public sealed class BentoPanel : Panel
    {
        public static readonly DependencyProperty SpanProperty = DependencyProperty.RegisterAttached(
            "Span",
            typeof(int),
            typeof(BentoPanel),
            new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsMeasure));

        private readonly List<(UIElement Child, Rect Bounds)> _arrangedChildren = [];
        private readonly List<int> _spanBuffer = [];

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

            _spanBuffer.Clear();
            foreach (UIElement child in InternalChildren)
            {
                _spanBuffer.Add(GetSpan(child));
            }

            var (bounds, totalHeight) = BentoLayout.Calculate(width, _spanBuffer);

            _arrangedChildren.Clear();
            for (var index = 0; index < InternalChildren.Count; index++)
            {
                var child = InternalChildren[index];
                var childBounds = bounds[index];
                child.Measure(childBounds.Size);
                _arrangedChildren.Add((child, childBounds));
            }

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
