using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Minimal custom WPF trend renderer: 0-100 % grid, time labels, and a polyline.
    /// </summary>
    public sealed class TrendChart : FrameworkElement
    {
        public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
            nameof(Points),
            typeof(IEnumerable<TrendPoint>),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnPointsChanged));

        private INotifyCollectionChanged? _observedCollection;

        public IEnumerable<TrendPoint>? Points
        {
            get => (IEnumerable<TrendPoint>?)GetValue(PointsProperty);
            set => SetValue(PointsProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            const double left = 34;
            const double top = 8;
            const double right = 8;
            const double bottom = 24;

            var plotWidth = ActualWidth - left - right;
            var plotHeight = ActualHeight - top - bottom;
            if (plotWidth <= 0 || plotHeight <= 0)
            {
                return;
            }

            var labelBrush = TryFindResource("TextFillColorSecondaryBrush") as Brush ?? Brushes.Gray;
            var lineBrush = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.SteelBlue;
            var typeface = new Typeface("Segoe UI Variable Text, Segoe UI");
            var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            drawingContext.PushOpacity(0.25);
            var gridPen = new Pen(labelBrush, 1);
            for (var value = 0; value <= 100; value += 50)
            {
                var y = top + plotHeight - (value / 100.0 * plotHeight);
                drawingContext.DrawLine(gridPen, new Point(left, y), new Point(left + plotWidth, y));
            }

            drawingContext.Pop();

            DrawLabel(drawingContext, "100", 0, top - 5, typeface, labelBrush, pixelsPerDip);
            DrawLabel(drawingContext, "50", 0, top + plotHeight / 2 - 5, typeface, labelBrush, pixelsPerDip);
            DrawLabel(drawingContext, "0", 0, top + plotHeight - 5, typeface, labelBrush, pixelsPerDip);

            var points = Points?.ToList();
            if (points is null || points.Count == 0)
            {
                DrawLabel(
                    drawingContext,
                    "No history yet",
                    left,
                    top + plotHeight / 2 - 6,
                    typeface,
                    labelBrush,
                    pixelsPerDip);
                return;
            }

            var first = points[0].Timestamp;
            var last = points[^1].Timestamp;
            var duration = last - first;
            if (duration <= TimeSpan.Zero)
            {
                duration = TimeSpan.FromSeconds(1);
            }

            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                for (var index = 0; index < points.Count; index++)
                {
                    var point = points[index];
                    var x = left + (point.Timestamp - first).TotalMilliseconds / duration.TotalMilliseconds * plotWidth;
                    var y = top + plotHeight - Math.Clamp(point.TankLevel, 0, 100) / 100.0 * plotHeight;
                    if (index == 0)
                    {
                        context.BeginFigure(new Point(x, y), isFilled: false, isClosed: false);
                    }
                    else
                    {
                        context.LineTo(new Point(x, y), isStroked: true, isSmoothJoin: false);
                    }
                }
            }

            geometry.Freeze();
            drawingContext.DrawGeometry(null, new Pen(lineBrush, 2), geometry);

            var lastX = left + plotWidth;
            var lastY = top + plotHeight - Math.Clamp(points[^1].TankLevel, 0, 100) / 100.0 * plotHeight;
            drawingContext.DrawEllipse(lineBrush, null, new Point(lastX, lastY), 3, 3);

            DrawLabel(
                drawingContext,
                first.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture),
                left,
                top + plotHeight + 5,
                typeface,
                labelBrush,
                pixelsPerDip);
            DrawLabel(
                drawingContext,
                last.ToLocalTime().ToString("HH:mm", CultureInfo.CurrentCulture),
                left + plotWidth - 30,
                top + plotHeight + 5,
                typeface,
                labelBrush,
                pixelsPerDip);
        }

        private static void OnPointsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var chart = (TrendChart)d;

            if (chart._observedCollection is not null)
            {
                chart._observedCollection.CollectionChanged -= chart.OnCollectionChanged;
            }

            chart._observedCollection = e.NewValue as INotifyCollectionChanged;
            if (chart._observedCollection is not null)
            {
                chart._observedCollection.CollectionChanged += chart.OnCollectionChanged;
            }

            chart.InvalidateVisual();
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            InvalidateVisual();
        }

        private static void DrawLabel(
            DrawingContext drawingContext,
            string text,
            double x,
            double y,
            Typeface typeface,
            Brush brush,
            double pixelsPerDip)
        {
            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                10,
                brush,
                pixelsPerDip);
            drawingContext.DrawText(formatted, new Point(x, y));
        }
    }
}
