using System.Windows;
using System.Windows.Media;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Lightweight tank illustration. Purely visual; the numeric value carries the accessible state.
    /// </summary>
    public sealed class TankGauge : FrameworkElement
    {
        public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
            nameof(Level),
            typeof(double),
            typeof(TankGauge),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Level
        {
            get => (double)GetValue(LevelProperty);
            set => SetValue(LevelProperty, value);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (ActualWidth <= 0 || ActualHeight <= 0)
            {
                return;
            }

            var outlineBrush = TryFindResource("TextFillColorSecondaryBrush") as Brush ?? Brushes.Gray;
            var waterBrush = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.SteelBlue;
            var tankBounds = new Rect(1, 1, ActualWidth - 2, ActualHeight - 2);
            var outlinePen = new Pen(outlineBrush, 2);

            drawingContext.DrawRoundedRectangle(null, outlinePen, tankBounds, 12, 12);

            var inner = new Rect(
                tankBounds.X + 5,
                tankBounds.Y + 5,
                tankBounds.Width - 10,
                tankBounds.Height - 10);
            var fillRatio = Math.Clamp(Level, 0.0, 100.0) / 100.0;
            var waterHeight = inner.Height * fillRatio;

            if (waterHeight <= 0)
            {
                return;
            }

            drawingContext.PushClip(new RectangleGeometry(inner, 8, 8));
            drawingContext.DrawRectangle(
                waterBrush,
                null,
                new Rect(inner.X, inner.Bottom - waterHeight, inner.Width, waterHeight));
            drawingContext.Pop();
        }
    }
}
