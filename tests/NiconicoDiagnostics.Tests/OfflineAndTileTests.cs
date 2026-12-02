using System;
using System.Linq;
using System.Xml.Linq;
using Newtonsoft.Json;
using NiconicoDiagnostics.Core;
using Xunit;
public class OfflineAndTileTests
{
    [Theory]
    [InlineData("hour", "hour")]
    [InlineData("week", "week")]
    [InlineData("month", "month")]
    [InlineData("total", "total")]
    [InlineData(null, "24h")]
    [InlineData("invalid", "24h")]
    public void LastRankingTermHasSafeDefault(string input, string expected) => Assert.Equal(expected, RankingTileContent.NormalizeTerm(input));
    [Fact]
    public void ThreeRanksHavePeekImageAndEscapedOwnerTitle()
    {
        for (int rank = 1; rank <= 3; rank++)
        {
            var tile = XElement.Parse(RankingTileContent.Create(rank, "<動画> & タイトル", "A&B 投稿者", "https://example.org/image.jpg?a=1&b=2"));
            var bindings = tile.Descendants("binding").ToArray();
            Assert.Equal(2, bindings.Length);
            Assert.Equal(new[] { "TileMedium", "TileWide" }, bindings.Select(binding => (string)binding.Attribute("template")));
            Assert.All(bindings, binding => {
                Assert.Equal("peek", (string)binding.Element("image").Attribute("placement"));
                Assert.Contains(rank + "位", binding.Elements("text").First().Value);
                Assert.Contains("A&B 投稿者", binding.Elements("text").First().Value);
                Assert.Equal("<動画> & タイトル", binding.Elements("text").Last().Value);
                Assert.Equal("https://example.org/image.jpg?a=1&b=2", (string)binding.Element("image").Attribute("src"));
                Assert.Equal("true", (string)binding.Elements("text").First().Attribute("hint-wrap"));
                Assert.Equal("2", (string)binding.Elements("text").First().Attribute("hint-maxLines"));
            });
        }
    }
    [Fact]
    public void LongOwnerIsPreservedForWrappingOnBothTileSizes()
    {
        string owner = string.Concat(Enumerable.Repeat("長い投稿者名", 10));
        var tile = XElement.Parse(RankingTileContent.Create(1, "タイトル", owner, "https://example.org/image.jpg"));
        Assert.All(tile.Descendants("binding"), binding => Assert.Equal("👑 1位  " + owner, binding.Elements("text").First().Value));
    }
    [Theory]
    [InlineData("http://example.org/image.jpg")]
    [InlineData("file:///C:/Windows/example.jpg")]
    public void TileRejectsUnsupportedImageSchemes(string image) => Assert.Throws<ArgumentException>(() => RankingTileContent.Create(1, "title", "owner", image));
    [Fact]
    public void OfflineMetadataRoundTripCreatesUsableVideoWithoutWatchSecrets()
    {
        var entry = new OfflineVideo { Video = new VideoSummary { Id = "sm9", Title = "動画", Thumbnail = "https://example.org/t.jpg", Views = 12 },
            Details = new VideoDetails { Id = "sm9", Title = "動画", Owner = "投稿者", OwnerId = "4" } };
        entry.Comments.Add(new VideoComment { Body = "コメント", PositionMilliseconds = 1200, Commands = new[] { "white" } });
        string json = JsonConvert.SerializeObject(entry);
        Assert.DoesNotContain("postKey", json); Assert.DoesNotContain("user_session", json); Assert.DoesNotContain("ContentUri", json);
        var restored = JsonConvert.DeserializeObject<OfflineVideo>(json);
        var video = restored.ToVideoInfo();
        Assert.Equal("sm9", video.Id); Assert.Equal("投稿者", video.Owner);
        Assert.Equal("動画", video.Title); Assert.Equal(12, video.Views);
        Assert.Equal(1200, restored.Comments.Single().PositionMilliseconds);
        restored.PublicThumbnail = "https://example.org/original.jpg";
        restored.Video.Thumbnail = "ms-appdata:///local/VideoCache/sm9/thumbnail.jpg";
        Assert.Equal(restored.PublicThumbnail, restored.ToVideoInfo().Thumbnail); // History survives cache deletion.
    }
    [Theory]
    [InlineData("../sm9")]
    [InlineData("sm9.pending")]
    [InlineData("sm9/other")]
    public void CacheIdsCannotEscapeTheirFolder(string id) => Assert.Throws<ArgumentException>(() => OfflineVideo.ValidateId(id));
}
