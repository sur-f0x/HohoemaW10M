using System;
using System.Collections.Generic;

namespace NiconicoDiagnostics.Core
{
    // Backport of ApplyTranslateAnimation in Hohoema CommentRenderer.xaml.cs,
    // revision 3139128172224ca889ac7d03e4aaed754dd127ce (GPL-3.0).
    // UI/timer dependencies are kept outside the original placement calculations.
    public sealed class HohoemaCommentLayout
    {
        public enum Mode { Scrolling, Top, Bottom }
        public sealed class Item
        {
            public double Width, Height, Start, End, Top;
            public Mode DisplayMode;
            public double Position(double canvasWidth, double time)
                => (canvasWidth + Width) * ((End - time) / (End - Start)) - Width;
            public double DisplayPosition(double canvasWidth, double time, double displayScale)
                => Position(canvasWidth, time) * displayScale;
            public double ShowRightEdge(double canvasWidth) => Start + Width / ((canvasWidth + Width) / (End - Start));
            public double ReachLeftEdge(double canvasWidth) => End - Width / ((canvasWidth + Width) / (End - Start));
        }
        readonly List<Item>[] lines = { new List<Item>(), new List<Item>(), new List<Item>() };
        public bool Place(Item item, double width, double height)
        {
            if (item.Width <= 0 || item.Height <= 0 || item.End <= item.Start) return false;
            var group = lines[(int)item.DisplayMode];
            int insertPosition = -1;
            double verticalPos = item.DisplayMode == Mode.Bottom ? height - item.Height - 16 : 8;
            var reachLeft = item.ReachLeftEdge(width);
            for (int i = 0; i < group.Count; i++)
            {
                var prev = group[i];
                if (prev == null || (item.DisplayMode == Mode.Scrolling &&
                    prev.End <= reachLeft && prev.ShowRightEdge(width) <= item.Start))
                { insertPosition = i; break; }
                verticalPos += (item.DisplayMode == Mode.Bottom ? -1 : 1) * (prev.Height + prev.Height * 0.55);
            }
            if (item.DisplayMode == Mode.Bottom ? verticalPos < 0 : verticalPos + item.Height > height) return false;
            item.Top = verticalPos;
            if (insertPosition < 0) group.Add(item); else group[insertPosition] = item;
            return true;
        }
        public void Release(Item item)
        {
            var group = lines[(int)item.DisplayMode];
            for (int i = 0; i < group.Count; i++) if (ReferenceEquals(group[i], item)) group[i] = null;
        }
        public void Clear() { foreach (var group in lines) group.Clear(); }
        public static uint Shadow(uint rgb)
        {
            int inverse = 255 - (byte)(0.299f * ((rgb >> 16) & 255) + 0.587f * ((rgb >> 8) & 255) + 0.114f * (rgb & 255));
            return inverse > 196 ? 0xFFFFFFFF : 0xFF000000;
        }
    }
}
