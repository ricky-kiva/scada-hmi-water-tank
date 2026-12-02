using System.Windows;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Pure responsive Bento layout calculation:
    /// 4 columns at desktop widths (1/4 square, 1/2 rectangle), 3 at medium, 2 at minimum width.
    /// </summary>
    internal static class BentoLayout
    {
        public const double Gap = 16;
        public const double WideLayoutWidth = 1000;
        public const double MediumLayoutWidth = 700;

        public static (IReadOnlyList<Rect> Bounds, double TotalHeight) Calculate(
            double width,
            IReadOnlyList<int> spans)
        {
            ArgumentNullException.ThrowIfNull(spans);

            var columns = width >= WideLayoutWidth
                ? 4
                : width >= MediumLayoutWidth
                    ? 3
                    : 2;
            var columnWidth = Math.Max(0.0, (width - (columns - 1) * Gap) / columns);

            var bounds = new List<Rect>(spans.Count);
            var y = 0.0;
            var column = 0;
            var maxBottom = 0.0;

            foreach (var rawSpan in spans)
            {
                var span = Math.Clamp(rawSpan, 1, 2);

                if (column + span > columns)
                {
                    y += columnWidth + Gap;
                    column = 0;
                }

                var x = column * (columnWidth + Gap);
                var childWidth = span * columnWidth + (span - 1) * Gap;
                var rect = new Rect(x, y, childWidth, columnWidth);
                bounds.Add(rect);
                if (rect.Bottom > maxBottom)
                {
                    maxBottom = rect.Bottom;
                }

                column += span;
                if (column >= columns)
                {
                    y += columnWidth + Gap;
                    column = 0;
                }
            }

            return (bounds, maxBottom);
        }
    }
}
