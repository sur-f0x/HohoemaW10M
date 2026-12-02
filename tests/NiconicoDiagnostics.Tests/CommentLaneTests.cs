using System;
using NiconicoDiagnostics.Core;
using Xunit;
public class CommentLaneTests
{
    [Fact] public void RemainingCommentDoesNotMoveWhenEarlierOneEnds()
    {
        var lanes=new StableCommentLanes<string>();lanes.SetLaneCount(4);
        Assert.Equal(0,lanes.GetOrAssign("first"));Assert.Equal(1,lanes.GetOrAssign("second"));
        lanes.Release("first");Assert.Equal(1,lanes.GetOrAssign("second"));Assert.Equal(0,lanes.GetOrAssign("new"));Assert.Equal(1,lanes.GetOrAssign("second"));
    }
    [Fact] public void LowerFixedCommentsKeepTheirAssignedLane()
    {
        var lanes=new StableCommentLanes<string>();lanes.SetLaneCount(4);
        Assert.Equal(3,lanes.GetOrAssign("bottom",true));Assert.Equal(2,lanes.GetOrAssign("other",true));
        lanes.Release("bottom");Assert.Equal(2,lanes.GetOrAssign("other",true));
        Assert.Equal(3,lanes.GetOrAssign("new-bottom",true));
    }
    [Fact] public void DenseCommentsNeverRepackExistingLanes()
    {
        var lanes=new StableCommentLanes<int>();lanes.SetLaneCount(2);
        Assert.Equal(0,lanes.GetOrAssign(1));Assert.Equal(1,lanes.GetOrAssign(2));
        Assert.Equal(0,lanes.GetOrAssign(3));lanes.Release(1);
        Assert.Equal(0,lanes.GetOrAssign(3));Assert.Equal(1,lanes.GetOrAssign(2));
    }
    [Fact] public void RepeatedSameSizeDoesNotResetButResizeAndClearDo()
    {
        var lanes=new StableCommentLanes<int>();lanes.SetLaneCount(3);
        lanes.GetOrAssign(1);Assert.Equal(1,lanes.GetOrAssign(2));
        lanes.Release(1);lanes.SetLaneCount(3);Assert.Equal(1,lanes.GetOrAssign(2));
        lanes.SetLaneCount(1);Assert.Equal(0,lanes.GetOrAssign(2));
        lanes.SetLaneCount(3);lanes.GetOrAssign(1);Assert.Equal(1,lanes.GetOrAssign(2));
        lanes.Clear();Assert.Equal(0,lanes.GetOrAssign(2));
    }
}
