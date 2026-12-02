using System;
using System.Collections.Generic;
using System.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class CommentTimelineTests
{
    [Fact] public void IndexedWindowMatchesPreviousSelectionAcrossSeekAndRates()
    {
        var random = new Random(950);
        var comments = Enumerable.Range(0, 10000).Select(_ => new VideoComment { PositionMilliseconds = random.Next(0, 600000) })
            .OrderBy(c => c.PositionMilliseconds).ToList();
        var result = new List<VideoComment>(80);
        foreach (double time in new[] { 0.0, 1000, 250000, 10000, 500000, 600000, 650000 })
            foreach (double duration in new[] { 2000.0, 4000, 8000, 16000 })
                foreach (int limit in new[] { 20, 40, 80, 120 })
                {
                    CommentTimeline.Fill(comments, time, duration, limit, result);
                    Assert.Equal(comments.Where(c => c.PositionMilliseconds <= time && c.PositionMilliseconds + duration > time).Take(limit), result);
                }
    }
    [Fact] public void IncludesStartButExcludesExpiredBoundaryAndClearsReusedBuffer()
    {
        var comments = new[] { new VideoComment { PositionMilliseconds = 0 }, new VideoComment { PositionMilliseconds = 4000 }, new VideoComment { PositionMilliseconds = 4000 } };
        var result = new List<VideoComment>();
        CommentTimeline.Fill(comments, 4000, 4000, 80, result);
        Assert.Equal(2, result.Count); Assert.Same(comments[1], result[0]);
        CommentTimeline.Fill(comments, -1, 4000, 80, result); Assert.Empty(result);
        CommentTimeline.Fill(comments, 4000, 4000, 0, result); Assert.Empty(result);
    }
    [Fact] public void SearchCostDoesNotGrowLinearlyWithHistory()
    {
        var history = new VirtualHistory(); var result = new List<VideoComment>(80);
        CommentTimeline.Fill(history, 999999, 1000, 40, result);
        Assert.Equal(40, result.Count); Assert.True(history.Reads < 100);
    }
    sealed class VirtualHistory : IReadOnlyList<VideoComment>
    {
        public int Reads;
        public int Count => 1000000;
        public VideoComment this[int index] { get { Reads++; return new VideoComment { PositionMilliseconds = index }; } }
        public IEnumerator<VideoComment> GetEnumerator() => throw new InvalidOperationException("A frame must not enumerate the whole history.");
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

