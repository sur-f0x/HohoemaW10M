using NiconicoDiagnostics.Core;
using Xunit;
public class HohoemaCommentLayoutTests
{
    static HohoemaCommentLayout.Item Item(double start, double width = 100, double height = 20,
        HohoemaCommentLayout.Mode mode = HohoemaCommentLayout.Mode.Scrolling)
        => new HohoemaCommentLayout.Item { Start = start, End = start + 4000, Width = width, Height = height, DisplayMode = mode };
    [Fact] public void OverlappingCommentsKeepTheirHeightsWhenEarlierCommentEnds()
    {
        var layout = new HohoemaCommentLayout(); var first = Item(0); var second = Item(100);
        Assert.True(layout.Place(first, 640, 360)); Assert.True(layout.Place(second, 640, 360));
        Assert.Equal(8, first.Top); Assert.Equal(39, second.Top);
        layout.Release(first); Assert.Equal(39, second.Top);
        var third = Item(200); Assert.True(layout.Place(third, 640, 360)); Assert.Equal(8, third.Top);
    }
    [Fact] public void NonCollidingScrollingCommentsReuseLineBeforePreviousEnds()
    {
        var layout = new HohoemaCommentLayout(); var first = Item(0); var second = Item(1000);
        Assert.True(layout.Place(first, 640, 360)); Assert.True(layout.Place(second, 640, 360));
        Assert.Equal(first.Top, second.Top);
    }
    [Fact] public void FasterLongCommentCannotCatchPreviousInSameLine()
    {
        var layout = new HohoemaCommentLayout(); var first = Item(0); var second = Item(800, 800);
        layout.Place(first, 640, 360); layout.Place(second, 640, 360);
        Assert.NotEqual(first.Top, second.Top);
    }
    [Fact] public void ModesAreIndependentAndOverflowIsRejected()
    {
        var layout = new HohoemaCommentLayout(); var scrolling = Item(0); var top = Item(0, mode: HohoemaCommentLayout.Mode.Top);
        var bottom = Item(0, mode: HohoemaCommentLayout.Mode.Bottom);
        layout.Place(scrolling, 640, 360); layout.Place(top, 640, 360); layout.Place(bottom, 640, 360);
        Assert.Equal(8, top.Top); Assert.Equal(324, bottom.Top);
        Assert.False(layout.Place(Item(0, height: 400), 640, 360));
    }
    [Fact] public void MotionAndShadowMatchUpstreamFormula()
    {
        var item = Item(0); Assert.Equal(640, item.Position(640, 0)); Assert.Equal(-100, item.Position(640, 4000));
        Assert.Equal(0xFFFFFFFFu, HohoemaCommentLayout.Shadow(0xFF000000));
        Assert.Equal(0xFF000000u, HohoemaCommentLayout.Shadow(0xFFFFFFFF));
    }
    [Fact] public void PortraitAndLandscapeHaveIdenticalVideoRelativeSpeed()
    {
        var item = Item(0); const double logicalWidth=640;
        double portraitScale=360.0/logicalWidth, landscapeScale=640.0/logicalWidth;
        double portraitDistance=item.DisplayPosition(logicalWidth,1000,portraitScale)-item.DisplayPosition(logicalWidth,2000,portraitScale);
        double landscapeDistance=item.DisplayPosition(logicalWidth,1000,landscapeScale)-item.DisplayPosition(logicalWidth,2000,landscapeScale);
        Assert.Equal(portraitDistance/360,landscapeDistance/640,10);
        Assert.Equal(item.DisplayPosition(logicalWidth,2000,portraitScale)/360,item.DisplayPosition(logicalWidth,2000,landscapeScale)/640,10);
    }
}
