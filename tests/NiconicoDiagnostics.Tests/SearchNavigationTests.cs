using System.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class SearchNavigationTests
{
    [Theory]
    [InlineData("sm9", "sm9")]
    [InlineData(" SO30413239 ", "so30413239")]
    [InlineData("https://www.nicovideo.jp/watch/sm9?from=search#video", "sm9")]
    [InlineData("https://sp.nicovideo.jp/watch/nm123", "nm123")]
    [InlineData("http://nico.ms/sm9", "sm9")]
    public void RecognizesOfficialVideoInput(string input, string expected)
    {
        Assert.True(VideoNavigation.TryGetId(input, out var id));
        Assert.Equal(expected, id);
    }
    [Theory]
    [InlineData("sm9 を検索")]
    [InlineData("https://www.nicovideo.jp.evil.test/watch/sm9")]
    [InlineData("https://example.com/watch/sm9")]
    [InlineData("https://www.nicovideo.jp/watch/sm9/other")]
    [InlineData("javascript:sm9")]
    [InlineData(null)]
    public void LeavesOtherInputsAsSearchQueries(string input)
    {
        Assert.False(VideoNavigation.TryGetId(input, out _));
    }
    [Fact]
    public void HistoryPersistsNewestFirstAndDeduplicates()
    {
        var history = SearchHistoryCollection.Parse(null);
        history.Add("a"); history.Add("b"); history.Add(" a ");
        var restored = SearchHistoryCollection.Parse(history.ToJson());
        Assert.Equal(new[] { "a", "b" }, restored.Items.ToArray());
        restored.Remove("a");
        Assert.Equal(new[] { "b" }, restored.Items.ToArray());
    }
    [Fact]
    public void ClearPersistsAndInvalidDataIsRecoverable()
    {
        var history = SearchHistoryCollection.Parse("[\"a\",\"b\"]");
        history.Clear();
        Assert.Empty(SearchHistoryCollection.Parse(history.ToJson()).Items);
        Assert.Empty(SearchHistoryCollection.Parse("invalid").Items);
        Assert.Empty(SearchHistoryCollection.Parse("null").Items);
    }
    [Fact]
    public void HistoryIsBoundedForLocalSettings()
    {
        var history = SearchHistoryCollection.Parse(null);
        for (int i = 0; i < 30; i++) history.Add("query " + i);
        Assert.Equal(20, history.Items.Count);
        Assert.Equal("query 29", history.Items[0]);
        history.Add(new string('あ', 4000));
        Assert.True(history.ToJson().Length <= 3000);
    }
}
