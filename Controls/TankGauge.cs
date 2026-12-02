using System.Windows;
using System.Windows.Media;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Realistic industrial cylindrical tank illustration with metallic casing, top nozzle,
    /// support legs, cutaway sight-glass, meniscus highlight, and threshold line.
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

        public static readonly DependencyProperty ThemeReferenceBrushProperty = DependencyProperty.Register(
            nameof(ThemeReferenceBrush),
            typeof(Brush),
            typeof(TankGauge),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Color FallbackShellStart = Color.FromRgb(0xD6, 0xDE, 0xE8);
        private static readonly Color FallbackShellMid = Color.FromRgb(0xF3, 0xF6, 0xFA);
        private static readonly Color FallbackShellEnd = Color.FromRgb(0xC4, 0xCF, 0xDE);
        private static readonly Color FallbackWaterTop = Color.FromRgb(0x29, 0x8C, 0xE8);
        private static readonly Color FallbackWaterBottom = Color.FromRgb(0x00, 0x52, 0x9B);
        private static readonly Color FallbackAlarmTop = Color.FromRgb(0xE5, 0x48, 0x3A);
        private static readonly Color FallbackAlarmBottom = Color.FromRgb(0xA6, 0x1B, 0x12);

        private static readonly Brush DefaultOutlineBrush = CreateFrozenBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
        private static readonly Brush DefaultGlassBrush = CreateFrozenBrush(Color.FromRgb(0xFA, 0xFB, 0xFD));
        private static readonly Brush DefaultMeniscusBrush = CreateFrozenBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF));
        private static readonly Brush DefaultTickBrush = CreateFrozenBrush(Color.FromArgb(0x66, 0x52, 0x60, 0x75));
        private static readonly Brush DefaultThresholdBrush = CreateFrozenBrush(Color.FromRgb(0xB4, 0x53, 0x09));
        private static readonly Brush DefaultAlarmBrush = CreateFrozenBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));

        private static readonly Pen TickPen = CreateFrozenPen(DefaultTickBrush, 1.0);
        private static readonly Pen MeniscusPen = CreateFrozenPen(DefaultMeniscusBrush, 2.0);
        private static readonly Pen NormalThresholdPen = CreateFrozenDashedPen(DefaultThresholdBrush, 1.5);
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

        public Brush? ThemeReferenceBrush
        {
            get => (Brush?)GetValue(ThemeReferenceBrushProperty);
            set => SetValue(ThemeReferenceBrushProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (ActualWidth <= 24 || ActualHeight <= 36)
            {
                return;
            }

            var shellStart = ResolveColor("TankShellStartBrush", FallbackShellStart);
            var shellMid = ResolveColor("TankShellMidBrush", FallbackShellMid);
            var shellEnd = ResolveColor("TankShellEndBrush", FallbackShellEnd);
            var glassBrush = TryFindResource("TankGlassBrush") as Brush ?? DefaultGlassBrush;
            var outlineBrush = IsAlarmActive
                ? (TryFindResource("StatusCriticalBrush") as Brush ?? DefaultAlarmBrush)
                : (TryFindResource("TileBorderBrush") as Brush ?? DefaultOutlineBrush);

            var shellBrush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5),
                GradientStops =
                [
                    new GradientStop(shellStart, 0.0),
                    new GradientStop(shellMid, 0.32),
                    new GradientStop(shellEnd, 1.0)
                ]
            };
            shellBrush.Freeze();

            var outlinePen = new Pen(outlineBrush, IsAlarmActive ? 2.0 : 1.5);
            outlinePen.Freeze();

            // Geometry proportions: nozzle at top, cylindrical vessel, feet at bottom
            const double nozzleHeight = 8;
            const double legHeight = 10;
            var vesselLeft = 4.0;
            var vesselWidth = ActualWidth - 8.0;
            var vesselTop = nozzleHeight;
            var vesselHeight = ActualHeight - nozzleHeight - legHeight;
            if (vesselWidth <= 16 || vesselHeight <= 24)
            {
                return;
            }

            var vesselRect = new Rect(vesselLeft, vesselTop, vesselWidth, vesselHeight);

            // Top inlet nozzle & flange
            var nozzleWidth = Math.Min(26.0, vesselWidth * 0.28);
            var nozzleRect = new Rect(
                vesselLeft + (vesselWidth - nozzleWidth) / 2.0,
                1,
                nozzleWidth,
                nozzleHeight + 2);
            drawingContext.DrawRoundedRectangle(shellBrush, outlinePen, nozzleRect, 2, 2);

            // Bottom support legs
            var legWidth = Math.Max(8.0, vesselWidth * 0.11);
            var leftLeg = new Rect(vesselLeft + vesselWidth * 0.16, vesselRect.Bottom - 4, legWidth, legHeight + 2);
            var rightLeg = new Rect(vesselRect.Right - vesselWidth * 0.16 - legWidth, vesselRect.Bottom - 4, legWidth, legHeight + 2);
            drawingContext.DrawRoundedRectangle(shellBrush, outlinePen, leftLeg, 2, 2);
            drawingContext.DrawRoundedRectangle(shellBrush, outlinePen, rightLeg, 2, 2);

            // Main cylindrical tank shell
            drawingContext.DrawRoundedRectangle(shellBrush, outlinePen, vesselRect, 20, 20);

            // Recessed cutaway sight glass
            var glassMarginX = Math.Max(8.0, vesselWidth * 0.12);
            var glassMarginY = 12.0;
            var inner = new Rect(
                vesselRect.X + glassMarginX,
                vesselRect.Y + glassMarginY,
                vesselRect.Width - glassMarginX * 2,
                vesselRect.Height - glassMarginY * 2);
            if (inner.Width <= 8 || inner.Height <= 8)
            {
                return;
            }

            var glassBorderPen = new Pen(outlineBrush, 1.0);
            glassBorderPen.Freeze();
            drawingContext.DrawRoundedRectangle(glassBrush, glassBorderPen, inner, 8, 8);

            // Water fill inside cutaway glass
            var fillRatio = double.IsFinite(Level) ? Math.Clamp(Level, 0.0, 100.0) / 100.0 : 0.0;
            var waterHeight = inner.Height * fillRatio;

            drawingContext.PushClip(new RectangleGeometry(inner, 8, 8));

            if (waterHeight > 0)
            {
                var topColor = IsAlarmActive
                    ? ResolveColor("TankAlarmTopBrush", FallbackAlarmTop)
                    : ResolveColor("TankWaterTopBrush", FallbackWaterTop);
                var bottomColor = IsAlarmActive
                    ? ResolveColor("TankAlarmBottomBrush", FallbackAlarmBottom)
                    : ResolveColor("TankWaterBottomBrush", FallbackWaterBottom);

                var waterBrush = new LinearGradientBrush(topColor, bottomColor, new Point(0.5, 0), new Point(0.5, 1));
                waterBrush.Freeze();

                var waterTop = inner.Bottom - waterHeight;
                var waterRect = new Rect(inner.X, waterTop, inner.Width, waterHeight);
                drawingContext.DrawRectangle(waterBrush, null, waterRect);
                drawingContext.DrawLine(
                    MeniscusPen,
                    new Point(inner.X, waterTop + 1),
                    new Point(inner.Right, waterTop + 1));
            }

            // Sight-glass graduation ticks (25%, 50%, 75%)
            for (var percent = 25; percent <= 75; percent += 25)
            {
                var tickY = inner.Bottom - (inner.Height * percent / 100.0);
                drawingContext.DrawLine(TickPen, new Point(inner.X + 3, tickY), new Point(inner.X + 11, tickY));
                drawingContext.DrawLine(TickPen, new Point(inner.Right - 11, tickY), new Point(inner.Right - 3, tickY));
            }

            // Dashed PLC alarm-threshold line
            var thresholdRatio = double.IsFinite(AlarmThreshold)
                ? Math.Clamp(AlarmThreshold, 0.0, 100.0) / 100.0
                : 0.8;
            var thresholdY = inner.Bottom - (inner.Height * thresholdRatio);
            drawingContext.DrawLine(
                IsAlarmActive ? AlarmThresholdPen : NormalThresholdPen,
                new Point(inner.X, thresholdY),
                new Point(inner.Right, thresholdY));

            drawingContext.Pop();
        }

        private Color ResolveColor(string key, Color fallback)
        {
            return TryFindResource(key) is SolidColorBrush brush ? brush.Color : fallback;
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
            var pen = new Pen(brush, thickness) { DashStyle = DashStyles.Dash };
            pen.Freeze();
            return pen;
        }
    }
}
