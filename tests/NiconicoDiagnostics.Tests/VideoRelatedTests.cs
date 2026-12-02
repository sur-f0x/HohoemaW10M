using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class VideoRelatedTests
{
    [Theory]
    [InlineData("＠ジャンプ sm123 続きへ")]
    [InlineData("@ジャンプ　sm123")]
    [InlineData("/ジャンプ sm123")]
    public void OnlyOwnerJumpScriptsSupplyDestinations(string body)
    {
        var viewer = new VideoComment { Body = body, IsOwner = false };
        var owner = new VideoComment { Body = body, IsOwner = true };
        Assert.Null(VideoRelatedService.JumpId(new[] { viewer }, "sm9"));
        Assert.Equal("sm123", VideoRelatedService.JumpId(new[] { viewer, owner }, "sm9"));
    }
    [Theory]
    [InlineData("＠ジャンプ javascript:sm123")]
    [InlineData("＠ジャンプ sm9")]
    [InlineData("＠ジャンプ #00:30")]
    [InlineData("普通のコメント sm123")]
    public void InvalidSelfAndTimeOnlyJumpDoNotBecomeVideoCards(string body) => Assert.Null(VideoRelatedService.JumpId(new[] { new VideoComment { IsOwner = true, Body = body } }, "sm9"));
    [Fact]
    public void OwnerForkIsPreservedForScriptsButMainCommentsCannotSpoofIt()
    {
        var comments = CommentService.Parse(JObject.Parse("{'data':{'threads':[{'fork':'main','comments':[{'body':'＠ジャンプ sm123'}]},{'fork':'owner','comments':[{'body':'＠ジャンプ sm456','userId':'0'}]}]}}"));
        Assert.False(comments[0].IsOwner); Assert.True(comments[1].IsOwner);
        Assert.Equal("sm456", VideoRelatedService.JumpId(comments, "sm9"));
    }
    [Fact]
    public void OfficialSeriesNextCardKeepsTitleAndMobileThumbnail()
    {
        var card = VideoRelatedService.Summary(JObject.Parse("{'id':'sm123','title':'次のパート','thumbnail':{'url':'https://example.org/t.jpg','listingUrl':'https://example.org/t.webp'}}"));
        Assert.Equal("sm123", card.Id); Assert.Equal("次のパート", card.Title); Assert.EndsWith("t.jpg", card.Thumbnail);
        Assert.Null(VideoRelatedService.Summary(JObject.Parse("{'id':'not-a-video'}")));
    }
    [Fact]
    public void DescriptionFallbackUsesUpstreamSimilarityAndNewestLaterUpload()
    {
        var earlier = Tuple.Create(new VideoSummary { Id = "sm1", Title = "テスト実況プレイ Part1" }, "2020-01-01T00:00:00Z");
        var later = Tuple.Create(new VideoSummary { Id = "sm3", Title = "テスト実況プレイ Part3" }, "2020-03-01T00:00:00Z");
        var unrelated = Tuple.Create(new VideoSummary { Id = "sm4", Title = "別のおすすめ作品" }, "2021-01-01T00:00:00Z");
        Assert.Equal("sm3", VideoRelatedService.DescriptionNext("テスト実況プレイ Part2", "2020-02-01T00:00:00Z", new[] { earlier, later, unrelated }).Id);
        Assert.Null(VideoRelatedService.DescriptionNext("テスト実況プレイ Part2", "2022-01-01T00:00:00Z", new[] { earlier, later }));
        Assert.Equal(1, VideoRelatedService.Similarity("同じタイトル", "同じタイトル"));
    }
    [Fact]
    public void DescriptionTargetsAreDeduplicatedAndBounded()
    {
        var ids = VideoRelatedService.DescriptionIds(string.Join(" ", Enumerable.Range(1, 30).Select(i => "https://www.nicovideo.jp/watch/sm" + i)), "sm9");
        Assert.Equal(12, ids.Length); Assert.DoesNotContain("sm9", ids);
    }
}
