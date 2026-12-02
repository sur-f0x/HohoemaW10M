using System;
namespace NiconicoDiagnostics.Core
{
    public static class ClassicCommentSizing
    {
        // Matches Hohoema 0.17.1 CommentRendererCompositionUI.
        public static double FontSize(double canvasHeight, double scale, bool big, bool small)
        {
            double baseSize = Math.Max(canvasHeight / 15.0, 24) * 0.75;
            double commandScale = big ? 1.25 : small ? 0.75 : 1;
            return baseSize * Math.Max(0.1, Math.Min(2, scale)) * commandScale;
        }
    }
}
