using NiconicoDiagnostics.Core;
using Xunit;
public class ActivationAndInsetsTests
{
    [Theory]
    [InlineData("https://www.nicovideo.jp/watch/sm9", "sm9")]
    [InlineData("https://nico.ms/sm9?ref=share", "sm9")]
    [InlineData("https://sp.nicovideo.jp/watch/so30413239#video", "so30413239")]
    [InlineData("hohoema://watch/sm9", "sm9")]
    [InlineData("hohoema://watch/SO30413239", "so30413239")]
    [InlineData("hohoema:sm9", "sm9")]
    [InlineData("hohoema:https://nico.ms/sm9", "sm9")]
    public void ActivationsNormalizeOfficialAndAppLinks(string input, string expected)
    {
        Assert.True(VideoNavigation.TryGetActivationId(input, out var id)); Assert.Equal(expected, id);
    }
    [Theory]
    [InlineData("https://www.nicovideo.jp/user/4")]
    [InlineData("https://www.nicovideo.jp.evil.test/watch/sm9")]
    [InlineData("https://user:secret@www.nicovideo.jp/watch/sm9")]
    [InlineData("https://nico.ms:8443/sm9")]
    [InlineData("hohoema://other/sm9")]
    [InlineData("hohoema://user@watch/sm9")]
    [InlineData("hohoema://watch/sm9/other")]
    [InlineData("hohoema://watch/https://nico.ms/sm9")]
    [InlineData("hohoema:javascript:sm9")]
    [InlineData("sm9")]
    [InlineData(null)]
    public void UnrecognizedActivationDoesNotStartPlayback(string input) => Assert.False(VideoNavigation.TryGetActivationId(input, out _));
    [Fact]
    public void PortraitReservesStatusAndNavigationBars()
    {
        var inset = ViewInsets.Calculate(0, 0, 360, 640, 0, 24, 360, 568);
        Assert.Equal(0, inset.Left); Assert.Equal(24, inset.Top); Assert.Equal(0, inset.Right); Assert.Equal(48, inset.Bottom);
    }
    [Theory]
    [InlineData(0, 0, 592, 360, 0, 48)]
    [InlineData(48, 0, 592, 360, 48, 0)]
    public void LandscapeReservesEitherSideNavigationBar(double x, double y, double width, double height, double left, double right)
    {
        var inset = ViewInsets.Calculate(0, 0, 640, 360, x, y, width, height);
        Assert.Equal(left, inset.Left); Assert.Equal(right, inset.Right); Assert.Equal(0, inset.Bottom);
    }
    [Fact]
    public void HiddenBarsReleaseAllSpaceAndInvalidBoundsDoNotCollapseTheView()
    {
        var full = ViewInsets.Calculate(0, 0, 360, 640, 0, 0, 360, 640);
        Assert.Equal(0, full.Top); Assert.Equal(0, full.Bottom);
        var empty = ViewInsets.Calculate(0, 0, 360, 640, 0, 0, 0, 0);
        Assert.Equal(0, empty.Left + empty.Top + empty.Right + empty.Bottom);
    }
}
