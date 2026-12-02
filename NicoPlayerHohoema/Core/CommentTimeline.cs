using System.Collections.Generic;
namespace NiconicoDiagnostics.Core
{
    public static class CommentTimeline
    {
        // Input is sorted once on load. Seek directly to the active interval rather
        // than enumerating all downloaded comments on every display refresh.
        public static void Fill(IReadOnlyList<VideoComment> sorted, double time, double duration, int limit, List<VideoComment> result)
        {
            result.Clear();
            if (limit <= 0 || duration <= 0) return;
            int low = 0, high = sorted.Count;
            double expired = time - duration;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (sorted[middle].PositionMilliseconds <= expired) low = middle + 1; else high = middle;
            }
            for (int i = low; i < sorted.Count && result.Count < limit; i++)
            {
                var comment = sorted[i];
                if (comment.PositionMilliseconds > time) break;
                result.Add(comment);
            }
        }
    }
}
