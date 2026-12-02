using NiconicoDiagnostics.Core;
using Xunit;
public class ClassicCommentSizingTests
{
    [Fact]
    public void RotationKeepsSizeRelativeToVideoAboveOriginalMinimum()
    {
        Assert.Equal(ClassicCommentSizing.FontSize(360, 1, false, false) / 360,
            ClassicCommentSizing.FontSize(720, 1, false, false) / 720, 8);
    }
    [Theory]
    [InlineData(180, 18)]
    [InlineData(360, 18)]
    [InlineData(720, 36)]
    public void UsesOriginalHeightFormulaAndPixelToPointConversion(double height, double expected)
    {
        Assert.Equal(expected, ClassicCommentSizing.FontSize(height, 1, false, false));
    }
    [Fact]
    public void PreservesOriginalCommandAndUserScale()
    {
        Assert.Equal(45, ClassicCommentSizing.FontSize(720, 1, true, false));
        Assert.Equal(27, ClassicCommentSizing.FontSize(720, 1, false, true));
        Assert.Equal(54, ClassicCommentSizing.FontSize(720, 1.5, false, false));
    }
}
