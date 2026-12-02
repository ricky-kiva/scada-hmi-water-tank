using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Custom WPF trend chart: 0-100 % grid, PLC threshold guide, translucent area fill,
    /// time axis labels, and interactive hover crosshair readout.
    /// </summary>
    public sealed class TrendChart : FrameworkElement
    {
        public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
            nameof(Points),
            typeof(IEnumerable<TrendPoint>),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnPointsChanged));

        public static readonly DependencyProperty AlarmThresholdProperty = DependencyProperty.Register(
            nameof(AlarmThreshold),
            typeof(double),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(80.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ThemeReferenceBrushProperty = DependencyProperty.Register(
            nameof(ThemeReferenceBrush),
            typeof(Brush),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Typeface LabelTypeface = new("Segoe UI Variable Text, Segoe UI");
        private static readonly Brush DefaultLabelBrush = CreateFrozenBrush(Color.FromRgb(0x52, 0x60, 0x75));
        private static readonly Brush DefaultLineBrush = CreateFrozenBrush(Color.FromRgb(0x00, 0x67, 0xC0));
        private static readonly Brush DefaultAreaBrush = CreateFrozenGradientBrush(
            Color.FromArgb(0x38, 0x00, 0x67, 0xC0),
            Color.FromArgb(0x03, 0x00, 0x67, 0xC0));
        private static readonly Brush DefaultThresholdBrush = CreateFrozenBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        private static readonly Brush TooltipBackgroundBrush = CreateFrozenBrush(Color.FromRgb(0x15, 0x1B, 0x26));
        private static readonly Brush TooltipForegroundBrush = Brushes.White;

        private static readonly Pen ThresholdPen = CreateFrozenDashedPen(DefaultThresholdBrush, 1.25);
        private static readonly Pen CrosshairPen = CreateFrozenDashedPen(DefaultLabelBrush, 1.0);
        private static readonly Pen CurvePen = CreateFrozenPen(DefaultLineBrush, 2.0);
        private static readonly Pen DotOutlinePen = CreateFrozenPen(Brushes.White, 1.5);

        private INotifyCollectionChanged? _observedCollection;
        private Point? _hoverPosition;

        public TrendChart()
        {
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            MouseMove += OnMouseMove;
            MouseLeave += OnMouseLeave;
        }

        public IEnumerable<TrendPoint>? Points
        {
            get => (IEnumerable<TrendPoint>?)GetValue(PointsProperty);
            set => SetValue(PointsProperty, value);
        }

        public double AlarmThreshold
        {
            get => (double)GetValue(AlarmThresholdProperty);
            set => SetValue(AlarmThresholdProperty, value);
        }

        public Brush? ThemeReferenceBrush
        {
            get => (Brush?)GetValue(ThemeReferenceBrushProperty);
            set => SetValue(ThemeReferenceBrushProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            const double left = 38;
            const double top = 10;
            const double right = 12;
            const double bottom = 24;

            var plotWidth = ActualWidth - left - right;
            var plotHeight = ActualHeight - top - bottom;
            if (plotWidth <= 0 || plotHeight <= 0)
            {
                return;
            }

            var plotRect = new Rect(left, top, plotWidth, plotHeight);
            var labelBrush = TryFindResource("TextSecondaryBrush") as Brush ?? DefaultLabelBrush;
            var gridBrush = TryFindResource("TileBorderBrush") as Brush ?? DefaultLabelBrush;
            var gridPen = new Pen(gridBrush, 1.0) { DashStyle = DashStyles.Solid };
            gridPen.Freeze();
            var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            DrawGridAndYAxis(drawingContext, plotRect, labelBrush, gridPen, pixelsPerDip);
            DrawThresholdLine(drawingContext, plotRect, pixelsPerDip);

            var points = Points?.Where(point => double.IsFinite(point.TankLevel)).ToList();
            if (points is null || points.Count == 0)
            {
                DrawCenteredEmptyState(drawingContext, plotRect, labelBrush, pixelsPerDip);
                return;
            }

            var first = points[0].Timestamp;
            var last = points[^1].Timestamp;
            var durationMs = (last - first).TotalMilliseconds;

            var mapped = new List<(Point ScreenPoint, TrendPoint Data)>(points.Count);
            foreach (var point in points)
            {
                var x = ProjectX(point.Timestamp, first, durationMs, plotRect);
                var y = ProjectY(point.TankLevel, plotRect);
                mapped.Add((new Point(x, y), point));
            }

            DrawSeriesAndArea(drawingContext, mapped, plotRect);
            DrawXAxisLabels(drawingContext, first, last, durationMs, plotRect, labelBrush, pixelsPerDip);
            DrawHoverCallout(drawingContext, mapped, plotRect, pixelsPerDip);
        }

        private static double ProjectX(
            DateTimeOffset timestamp,
            DateTimeOffset first,
            double durationMs,
            Rect plotRect)
        {
            if (durationMs <= 0)
            {
                return plotRect.Left + plotRect.Width / 2.0;
            }

            var ratio = Math.Clamp((timestamp - first).TotalMilliseconds / durationMs, 0.0, 1.0);
            return plotRect.Left + ratio * plotRect.Width;
        }

        private static double ProjectY(double tankLevel, Rect plotRect)
        {
            var clamped = Math.Clamp(tankLevel, 0.0, 100.0);
            return plotRect.Bottom - (clamped / 100.0 * plotRect.Height);
        }

        private static void DrawGridAndYAxis(
            DrawingContext drawingContext,
            Rect plotRect,
            Brush labelBrush,
            Pen gridPen,
            double pixelsPerDip)
        {
            for (var value = 0; value <= 100; value += 25)
            {
                var y = ProjectY(value, plotRect);
                drawingContext.DrawLine(gridPen, new Point(plotRect.Left, y), new Point(plotRect.Right, y));

                if (value % 50 == 0)
                {
                    var text = CreateFormattedText($"{value}%", 10, labelBrush, pixelsPerDip);
                    drawingContext.DrawText(text, new Point(plotRect.Left - text.Width - 6, y - text.Height / 2.0));
                }
            }
        }

        private void DrawThresholdLine(
            DrawingContext drawingContext,
            Rect plotRect,
            double pixelsPerDip)
        {
            if (!double.IsFinite(AlarmThreshold))
            {
                return;
            }

            var clamped = Math.Clamp(AlarmThreshold, 0.0, 100.0);
            var y = ProjectY(clamped, plotRect);
            drawingContext.DrawLine(ThresholdPen, new Point(plotRect.Left, y), new Point(plotRect.Right, y));

            var label = CreateFormattedText($"Limit {clamped:0}%", 9.5, DefaultThresholdBrush, pixelsPerDip);
            var labelY = Math.Max(plotRect.Top, y - label.Height - 2);
            drawingContext.DrawText(label, new Point(plotRect.Right - label.Width - 2, labelY));
        }

        private static void DrawSeriesAndArea(
            DrawingContext drawingContext,
            IReadOnlyList<(Point ScreenPoint, TrendPoint Data)> mapped,
            Rect plotRect)
        {
            if (mapped.Count >= 2)
            {
                var areaGeometry = new StreamGeometry();
                using (var areaContext = areaGeometry.Open())
                {
                    areaContext.BeginFigure(new Point(mapped[0].ScreenPoint.X, plotRect.Bottom), isFilled: true, isClosed: true);
                    foreach (var (screenPoint, _) in mapped)
                    {
                        areaContext.LineTo(screenPoint, isStroked: false, isSmoothJoin: false);
                    }

                    areaContext.LineTo(new Point(mapped[^1].ScreenPoint.X, plotRect.Bottom), isStroked: false, isSmoothJoin: false);
                }

                areaGeometry.Freeze();
                drawingContext.DrawGeometry(DefaultAreaBrush, null, areaGeometry);

                var lineGeometry = new StreamGeometry();
                using (var lineContext = lineGeometry.Open())
                {
                    lineContext.BeginFigure(mapped[0].ScreenPoint, isFilled: false, isClosed: false);
                    for (var index = 1; index < mapped.Count; index++)
                    {
                        lineContext.LineTo(mapped[index].ScreenPoint, isStroked: true, isSmoothJoin: true);
                    }
                }

                lineGeometry.Freeze();
                drawingContext.DrawGeometry(null, CurvePen, lineGeometry);
            }

            var latest = mapped[^1].ScreenPoint;
            drawingContext.DrawEllipse(DefaultLineBrush, DotOutlinePen, latest, 4.0, 4.0);
        }

        private static void DrawXAxisLabels(
            DrawingContext drawingContext,
            DateTimeOffset first,
            DateTimeOffset last,
            double durationMs,
            Rect plotRect,
            Brush labelBrush,
            double pixelsPerDip)
        {
            var y = plotRect.Bottom + 5;
            if (durationMs <= 0)
            {
                var single = CreateFormattedText(
                    last.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture),
                    10,
                    labelBrush,
                    pixelsPerDip);
                drawingContext.DrawText(single, new Point(plotRect.Left + (plotRect.Width - single.Width) / 2.0, y));
                return;
            }

            var startText = CreateFormattedText(
                first.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture),
                10,
                labelBrush,
                pixelsPerDip);
            drawingContext.DrawText(startText, new Point(plotRect.Left, y));

            var mid = first + TimeSpan.FromMilliseconds(durationMs / 2.0);
            var midText = CreateFormattedText(
                mid.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture),
                10,
                labelBrush,
                pixelsPerDip);
            drawingContext.DrawText(midText, new Point(plotRect.Left + (plotRect.Width - midText.Width) / 2.0, y));

            var endText = CreateFormattedText(
                last.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture),
                10,
                labelBrush,
                pixelsPerDip);
            drawingContext.DrawText(endText, new Point(plotRect.Right - endText.Width, y));
        }

        private void DrawHoverCallout(
            DrawingContext drawingContext,
            IReadOnlyList<(Point ScreenPoint, TrendPoint Data)> mapped,
            Rect plotRect,
            double pixelsPerDip)
        {
            if (_hoverPosition is not { } hover || !plotRect.Contains(hover))
            {
                return;
            }

            var nearest = mapped[0];
            var bestDistance = Math.Abs(nearest.ScreenPoint.X - hover.X);
            for (var index = 1; index < mapped.Count; index++)
            {
                var distance = Math.Abs(mapped[index].ScreenPoint.X - hover.X);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    nearest = mapped[index];
                }
            }

            drawingContext.DrawLine(
                CrosshairPen,
                new Point(nearest.ScreenPoint.X, plotRect.Top),
                new Point(nearest.ScreenPoint.X, plotRect.Bottom));
            drawingContext.DrawEllipse(DefaultLineBrush, DotOutlinePen, nearest.ScreenPoint, 5.0, 5.0);

            var tooltipBg = TryFindResource("TextPrimaryBrush") as Brush ?? TooltipBackgroundBrush;
            var tooltipFg = TryFindResource("TileSurfaceBrush") as Brush ?? TooltipForegroundBrush;
            var readout = $"{nearest.Data.Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture)}  {nearest.Data.TankLevel:0.0} %";
            var text = CreateFormattedText(readout, 11, tooltipFg, pixelsPerDip);
            const double padX = 8;
            const double padY = 4;
            var boxWidth = text.Width + padX * 2;
            var boxHeight = text.Height + padY * 2;
            var boxX = Math.Clamp(nearest.ScreenPoint.X - boxWidth / 2.0, plotRect.Left, Math.Max(plotRect.Left, plotRect.Right - boxWidth));
            var boxY = Math.Max(plotRect.Top + 2, nearest.ScreenPoint.Y - boxHeight - 10);

            drawingContext.DrawRoundedRectangle(
                tooltipBg,
                null,
                new Rect(boxX, boxY, boxWidth, boxHeight),
                4,
                4);
            drawingContext.DrawText(text, new Point(boxX + padX, boxY + padY));
        }

        private static void DrawCenteredEmptyState(
            DrawingContext drawingContext,
            Rect plotRect,
            Brush labelBrush,
            double pixelsPerDip)
        {
            var text = CreateFormattedText("Waiting for PLC telemetry...", 12, labelBrush, pixelsPerDip);
            drawingContext.DrawText(
                text,
                new Point(
                    plotRect.Left + (plotRect.Width - text.Width) / 2.0,
                    plotRect.Top + (plotRect.Height - text.Height) / 2.0));
        }

        private static FormattedText CreateFormattedText(
            string text,
            double size,
            Brush brush,
            double pixelsPerDip)
        {
            return new FormattedText(
                text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                LabelTypeface,
                size,
                brush,
                pixelsPerDip);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            AttachCollection(Points as INotifyCollectionChanged);
            InvalidateVisual();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            DetachCollection();
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            _hoverPosition = e.GetPosition(this);
            InvalidateVisual();
        }

        private void OnMouseLeave(object sender, MouseEventArgs e)
        {
            if (_hoverPosition is not null)
            {
                _hoverPosition = null;
                InvalidateVisual();
            }
        }

        private static void OnPointsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var chart = (TrendChart)d;
            chart.DetachCollection();
            if (chart.IsLoaded)
            {
                chart.AttachCollection(e.NewValue as INotifyCollectionChanged);
            }

            chart.InvalidateVisual();
        }

        private void AttachCollection(INotifyCollectionChanged? collection)
        {
            if (ReferenceEquals(_observedCollection, collection))
            {
                return;
            }

            DetachCollection();
            _observedCollection = collection;
            if (_observedCollection is not null)
            {
                _observedCollection.CollectionChanged += OnCollectionChanged;
            }
        }

        private void DetachCollection()
        {
            if (_observedCollection is not null)
            {
                _observedCollection.CollectionChanged -= OnCollectionChanged;
                _observedCollection = null;
            }
        }

        private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            InvalidateVisual();
        }

        private static SolidColorBrush CreateFrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush CreateFrozenGradientBrush(Color top, Color bottom)
        {
            var brush = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(0, 1));
            brush.Freeze();
            return brush;
        }

        private static Pen CreateFrozenPen(Brush brush, double thickness)
        {
            var pen = new Pen(brush, thickness);
            pen.Freeze();
            return pen;
        }

        private static Pen CreateFrozenDashedPen(Brush brush, double thickness)
        {
            var pen = new Pen(brush, thickness)
            {
                DashStyle = DashStyles.Dash
            };
            pen.Freeze();
            return pen;
        }
    }
}
