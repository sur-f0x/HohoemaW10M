using NiconicoDiagnostics.Core;
using Xunit;
public class CommentAppearanceTests
{
    [Fact]
    public void UnspecifiedColorIsWhite()
    {
        Assert.Equal(0xFFFFFFFFu, CommentAppearance.ResolveColor(null));
        Assert.Equal(0xFFFFFFFFu, CommentAppearance.ResolveColor(new[] { "184", "medium", "naka" }));
        Assert.Equal(0xFFFFFFFFu, CommentAppearance.ResolveColor(new string[0]));
    }
    [Theory]
    [InlineData("black", 0xFF000000u)]
    [InlineData("red", 0xFFFF0000u)]
    [InlineData("#12AB34", 0xFF12AB34u)]
    public void ExplicitColorIsPreserved(string command, uint expected)
    {
        Assert.Equal(expected, CommentAppearance.ResolveColor(new[] { command }));
    }
    [Fact]
    public void InvalidColorDoesNotTurnCommentsBlack()
    {
        Assert.Equal(0xFFFFFFFFu, CommentAppearance.ResolveColor(new[] { "#broken", "", null }));
    }
    [Theory]
    [InlineData(360, 640, 16.0 / 9)]
    [InlineData(360, 640, 4.0 / 3)]
    [InlineData(720, 1280, 16.0 / 9)]
    public void RotationPreservesFontSize(double width, double height, double aspect)
    {
        double portrait = CommentAppearance.ReferenceHeight(width, height, aspect);
        double landscape = CommentAppearance.ReferenceHeight(height, width, aspect);
        Assert.Equal(portrait, landscape);
        Assert.Equal(ClassicCommentSizing.FontSize(portrait, 1, false, false),
            ClassicCommentSizing.FontSize(landscape, 1, false, false));
    }
}
