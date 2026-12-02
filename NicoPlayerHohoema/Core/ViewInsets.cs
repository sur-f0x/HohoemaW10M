using System;
namespace NiconicoDiagnostics.Core
{
    public sealed class ViewInsets
    {
        public double Left { get; private set; }
        public double Top { get; private set; }
        public double Right { get; private set; }
        public double Bottom { get; private set; }
        public static ViewInsets Calculate(double x, double y, double width, double height,
            double visibleX, double visibleY, double visibleWidth, double visibleHeight)
        {
            var result = new ViewInsets();
            if (width <= 0 || height <= 0 || visibleWidth <= 0 || visibleHeight <= 0) return result;
            result.Left = Math.Max(0, Math.Min(width, visibleX - x));
            result.Top = Math.Max(0, Math.Min(height, visibleY - y));
            result.Right = Math.Max(0, Math.Min(width - result.Left, x + width - visibleX - visibleWidth));
            result.Bottom = Math.Max(0, Math.Min(height - result.Top, y + height - visibleY - visibleHeight));
            return result;
        }
    }
}
