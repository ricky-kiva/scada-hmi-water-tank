using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ScadaHmiWaterTank.Models;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Custom WPF trend chart supporting both 0-100 % tank level and signed rate-of-change series,
    /// optional PLC threshold guide, zero reference line, translucent area fill, and hover readout.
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

        public static readonly DependencyProperty MinValueProperty = DependencyProperty.Register(
            nameof(MinValue),
            typeof(double),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty MaxValueProperty = DependencyProperty.Register(
            nameof(MaxValue),
            typeof(double),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(100.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty AutoRangeSymmetricProperty = DependencyProperty.Register(
            nameof(AutoRangeSymmetric),
            typeof(bool),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ShowThresholdLineProperty = DependencyProperty.Register(
            nameof(ShowThresholdLine),
            typeof(bool),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ShowZeroReferenceLineProperty = DependencyProperty.Register(
            nameof(ShowZeroReferenceLine),
            typeof(bool),
            typeof(TrendChart),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty UnitSuffixProperty = DependencyProperty.Register(
            nameof(UnitSuffix),
            typeof(string),
            typeof(TrendChart),
            new FrameworkPropertyMetadata("%", FrameworkPropertyMetadataOptions.AffectsRender));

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
            Color.FromArgb(0x05, 0x00, 0x67, 0xC0));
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

        public double MinValue
        {
            get => (double)GetValue(MinValueProperty);
            set => SetValue(MinValueProperty, value);
        }

        public double MaxValue
        {
            get => (double)GetValue(MaxValueProperty);
            set => SetValue(MaxValueProperty, value);
        }

        public bool AutoRangeSymmetric
        {
            get => (bool)GetValue(AutoRangeSymmetricProperty);
            set => SetValue(AutoRangeSymmetricProperty, value);
        }

        public bool ShowThresholdLine
        {
            get => (bool)GetValue(ShowThresholdLineProperty);
            set => SetValue(ShowThresholdLineProperty, value);
        }

        public bool ShowZeroReferenceLine
        {
            get => (bool)GetValue(ShowZeroReferenceLineProperty);
            set => SetValue(ShowZeroReferenceLineProperty, value);
        }

        public string UnitSuffix
        {
            get => (string)GetValue(UnitSuffixProperty);
            set => SetValue(UnitSuffixProperty, value);
        }

        public Brush? ThemeReferenceBrush
        {
            get => (Brush?)GetValue(ThemeReferenceBrushProperty);
            set => SetValue(ThemeReferenceBrushProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            const double left = 44;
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
            var gridPen = CreateFrozenPen(gridBrush, 1.0);
            var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            var points = Points?.Where(point => double.IsFinite(point.TankLevel)).ToList() ?? [];
            var (minValue, maxValue) = ResolveValueRange(points);

            DrawGridAndYAxis(drawingContext, plotRect, minValue, maxValue, labelBrush, gridPen, pixelsPerDip);

            if (ShowZeroReferenceLine && minValue <= 0 && maxValue >= 0)
            {
                var zeroY = ProjectY(0.0, minValue, maxValue, plotRect);
                var zeroPen = CreateFrozenDashedPen(labelBrush, 1.1);
                drawingContext.DrawLine(zeroPen, new Point(plotRect.Left, zeroY), new Point(plotRect.Right, zeroY));
            }

            if (ShowThresholdLine)
            {
                DrawThresholdLine(drawingContext, plotRect, minValue, maxValue, pixelsPerDip);
            }

            if (points.Count == 0)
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
                var y = ProjectY(point.TankLevel, minValue, maxValue, plotRect);
                mapped.Add((new Point(x, y), point));
            }

            var baselineY = minValue < 0 && maxValue > 0
                ? ProjectY(0.0, minValue, maxValue, plotRect)
                : plotRect.Bottom;

            DrawSeriesAndArea(drawingContext, mapped, baselineY);
            DrawXAxisLabels(drawingContext, first, last, durationMs, plotRect, labelBrush, pixelsPerDip);
            DrawHoverCallout(drawingContext, mapped, plotRect, pixelsPerDip);
        }

        private (double Min, double Max) ResolveValueRange(IReadOnlyList<TrendPoint> points)
        {
            if (AutoRangeSymmetric)
            {
                var maxAbs = 5.0;
                foreach (var point in points)
                {
                    var abs = Math.Abs(point.TankLevel);
                    if (abs > maxAbs)
                    {
                        maxAbs = abs;
                    }
                }

                var bound = Math.Ceiling(maxAbs);
                return (-bound, bound);
            }

            var min = double.IsFinite(MinValue) ? MinValue : 0.0;
            var max = double.IsFinite(MaxValue) && MaxValue > MinValue ? MaxValue : min + 100.0;
            return (min, max);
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

        private static double ProjectY(double value, double minValue, double maxValue, Rect plotRect)
        {
            var span = maxValue - minValue;
            var ratio = span <= 0 ? 0.5 : Math.Clamp((value - minValue) / span, 0.0, 1.0);
            return plotRect.Bottom - (ratio * plotRect.Height);
        }

        private void DrawGridAndYAxis(
            DrawingContext drawingContext,
            Rect plotRect,
            double minValue,
            double maxValue,
            Brush labelBrush,
            Pen gridPen,
            double pixelsPerDip)
        {
            var unit = string.IsNullOrWhiteSpace(UnitSuffix) ? string.Empty : UnitSuffix.Trim();
            const int steps = 4;
            for (var step = 0; step <= steps; step++)
            {
                var value = minValue + (maxValue - minValue) * step / steps;
                var y = ProjectY(value, minValue, maxValue, plotRect);
                drawingContext.DrawLine(gridPen, new Point(plotRect.Left, y), new Point(plotRect.Right, y));

                if (step is 0 or 2 or 4)
                {
                    var formatted = minValue < 0 && value > 0
                        ? $"+{value:0}{unit}"
                        : $"{value:0}{unit}";
                    var text = CreateFormattedText(formatted, 10, labelBrush, pixelsPerDip);
                    drawingContext.DrawText(text, new Point(plotRect.Left - text.Width - 6, y - text.Height / 2.0));
                }
            }
        }

        private void DrawThresholdLine(
            DrawingContext drawingContext,
            Rect plotRect,
            double minValue,
            double maxValue,
            double pixelsPerDip)
        {
            if (!double.IsFinite(AlarmThreshold))
            {
                return;
            }

            var clamped = Math.Clamp(AlarmThreshold, minValue, maxValue);
            var y = ProjectY(clamped, minValue, maxValue, plotRect);
            drawingContext.DrawLine(ThresholdPen, new Point(plotRect.Left, y), new Point(plotRect.Right, y));

            var label = CreateFormattedText($"Limit {clamped:0}%", 9.5, DefaultThresholdBrush, pixelsPerDip);
            var labelY = Math.Max(plotRect.Top, y - label.Height - 2);
            drawingContext.DrawText(label, new Point(plotRect.Right - label.Width - 2, labelY));
        }

        private static void DrawSeriesAndArea(
            DrawingContext drawingContext,
            IReadOnlyList<(Point ScreenPoint, TrendPoint Data)> mapped,
            double baselineY)
        {
            if (mapped.Count >= 2)
            {
                var areaGeometry = new StreamGeometry();
                using (var areaContext = areaGeometry.Open())
                {
                    areaContext.BeginFigure(new Point(mapped[0].ScreenPoint.X, baselineY), isFilled: true, isClosed: true);
                    foreach (var (screenPoint, _) in mapped)
                    {
                        areaContext.LineTo(screenPoint, isStroked: false, isSmoothJoin: false);
                    }

                    areaContext.LineTo(new Point(mapped[^1].ScreenPoint.X, baselineY), isStroked: false, isSmoothJoin: false);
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
            var suffix = string.IsNullOrEmpty(UnitSuffix) ? string.Empty : $" {UnitSuffix.Trim()}";
            var formattedValue = MinValue < 0 && nearest.Data.TankLevel > 0
                ? $"+{nearest.Data.TankLevel:0.0}{suffix}"
                : $"{nearest.Data.TankLevel:0.0}{suffix}";
            var readout = $"{nearest.Data.Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture)}  {formattedValue}";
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
