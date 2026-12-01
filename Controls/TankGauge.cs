using System.Windows;
using System.Windows.Media;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Industrial sight-glass tank illustration with graduation ticks, water meniscus,
    /// and a live PLC alarm-threshold line. Purely visual; numeric text conveys accessibility.
    /// </summary>
    public sealed class TankGauge : FrameworkElement
    {
        public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
            nameof(Level),
            typeof(double),
            typeof(TankGauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty AlarmThresholdProperty = DependencyProperty.Register(
            nameof(AlarmThreshold),
            typeof(double),
            typeof(TankGauge),
            new FrameworkPropertyMetadata(80.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsAlarmActiveProperty = DependencyProperty.Register(
            nameof(IsAlarmActive),
            typeof(bool),
            typeof(TankGauge),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Brush DefaultOutlineBrush = CreateFrozenBrush(Color.FromRgb(0xBC, 0xC6, 0xD6));
        private static readonly Brush DefaultWellBrush = CreateFrozenBrush(Color.FromRgb(0xF6, 0xF8, 0xFB));
        private static readonly Brush DefaultWaterBrush = CreateFrozenBrush(Color.FromRgb(0x00, 0x67, 0xC0));
        private static readonly Brush DefaultWaterHighlightBrush = CreateFrozenBrush(Color.FromRgb(0x60, 0xB3, 0xF7));
        private static readonly Brush DefaultAlarmBrush = CreateFrozenBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
        private static readonly Brush DefaultThresholdBrush = CreateFrozenBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        private static readonly Brush DefaultTickBrush = CreateFrozenBrush(Color.FromArgb(0x55, 0x52, 0x60, 0x75));

        private static readonly Pen DefaultTickPen = CreateFrozenPen(DefaultTickBrush, 1.0);
        private static readonly Pen DefaultMeniscusPen = CreateFrozenPen(DefaultWaterHighlightBrush, 2.0);
        private static readonly Pen DefaultThresholdPen = CreateFrozenDashedPen(DefaultThresholdBrush, 1.5);
        private static readonly Pen AlarmThresholdPen = CreateFrozenDashedPen(DefaultAlarmBrush, 1.5);

        public double Level
        {
            get => (double)GetValue(LevelProperty);
            set => SetValue(LevelProperty, value);
        }

        public double AlarmThreshold
        {
            get => (double)GetValue(AlarmThresholdProperty);
            set => SetValue(AlarmThresholdProperty, value);
        }

        public bool IsAlarmActive
        {
            get => (bool)GetValue(IsAlarmActiveProperty);
            set => SetValue(IsAlarmActiveProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (ActualWidth <= 8 || ActualHeight <= 8)
            {
                return;
            }

            var wellBrush = TryFindResource("TileSubtleSurfaceBrush") as Brush ?? DefaultWellBrush;
            var outlineBrush = IsAlarmActive
                ? (TryFindResource("StatusCriticalBrush") as Brush ?? DefaultAlarmBrush)
                : (TryFindResource("TileBorderBrush") as Brush ?? DefaultOutlineBrush);
            var waterBrush = IsAlarmActive
                ? (TryFindResource("StatusCriticalBrush") as Brush ?? DefaultAlarmBrush)
                : (TryFindResource("TelemetryAccentBrush") as Brush ?? DefaultWaterBrush);

            var tankBounds = new Rect(1, 1, ActualWidth - 2, ActualHeight - 2);
            var outlinePen = new Pen(outlineBrush, IsAlarmActive ? 2.0 : 1.5);
            drawingContext.DrawRoundedRectangle(wellBrush, outlinePen, tankBounds, 10, 10);

            var inner = new Rect(
                tankBounds.X + 4,
                tankBounds.Y + 4,
                tankBounds.Width - 8,
                tankBounds.Height - 8);
            if (inner.Width <= 0 || inner.Height <= 0)
            {
                return;
            }

            var fillRatio = double.IsFinite(Level) ? Math.Clamp(Level, 0.0, 100.0) / 100.0 : 0.0;
            var waterHeight = inner.Height * fillRatio;

            drawingContext.PushClip(new RectangleGeometry(inner, 7, 7));

            if (waterHeight > 0)
            {
                var waterTop = inner.Bottom - waterHeight;
                var waterRect = new Rect(inner.X, waterTop, inner.Width, waterHeight);
                drawingContext.DrawRectangle(waterBrush, null, waterRect);

                if (!IsAlarmActive)
                {
                    drawingContext.DrawLine(
                        DefaultMeniscusPen,
                        new Point(inner.X, waterTop + 1),
                        new Point(inner.Right, waterTop + 1));
                }
            }

            // Subtle sight-glass tick marks at 25%, 50%, 75%
            for (var percent = 25; percent <= 75; percent += 25)
            {
                var tickY = inner.Bottom - (inner.Height * percent / 100.0);
                drawingContext.DrawLine(
                    DefaultTickPen,
                    new Point(inner.X + 4, tickY),
                    new Point(inner.X + 14, tickY));
                drawingContext.DrawLine(
                    DefaultTickPen,
                    new Point(inner.Right - 14, tickY),
                    new Point(inner.Right - 4, tickY));
            }

            // Dashed threshold marker from PLC
            var thresholdRatio = double.IsFinite(AlarmThreshold)
                ? Math.Clamp(AlarmThreshold, 0.0, 100.0) / 100.0
                : 0.8;
            var thresholdY = inner.Bottom - (inner.Height * thresholdRatio);
            var thresholdPen = IsAlarmActive ? AlarmThresholdPen : DefaultThresholdPen;
            drawingContext.DrawLine(
                thresholdPen,
                new Point(inner.X, thresholdY),
                new Point(inner.Right, thresholdY));

            drawingContext.Pop();
        }

        private static SolidColorBrush CreateFrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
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
