using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json.Linq;
using Xunit;
public class VideoDetailsTests
{
    [Fact] public void ReadsOnlyRequestedVideoAndOwner()
    {
        var json=JObject.Parse(@"{'data':{'items':[{'video':{'id':'sm1','title':'wrong'}},{'video':{'id':'sm9','title':'correct','owner':{'name':'author'},'count':{'view':12,'comment':3},'duration':90,'shortDescription':'a<br>b'}}]}}");
        var d=VideoDetailsService.ParseDetails(json,"sm9");
        Assert.Equal("correct",d.Title);Assert.Equal("author",d.Owner);Assert.Equal(90,d.DurationSeconds);Assert.Equal(3,d.Comments);Assert.Equal("a\nb",d.Description);
        Assert.Throws<FormatException>(()=>VideoDetailsService.ParseDetails(json,"sm2"));
    }
    [Fact] public void RelatedItemsExcludeCurrentDuplicatesAndNonVideoContent()
    {
        var json=JObject.Parse(@"{'data':{'items':[{'content':{'id':'sm9'}},{'content':{'id':'sm10','title':'next'}},{'content':{'id':'sm10'}},{'content':{'id':'lv123'}},{'content':null}]}}");
        var items=VideoDetailsService.ParseRelated(json,"sm9");Assert.Single(items);Assert.Equal("sm10",items[0].Id);
    }
    [Fact] public void DescriptionIsPlainTextWithoutScriptsAndDecodesEntities()
    {
        Assert.Equal("hello & world\nnext",VideoDetailsService.PlainText("<p>hello &amp; world</p><script>secret-script()</script><b>next</b>"));
        Assert.Equal(20000,VideoDetailsService.PlainText(new string('a',21000)).Length);
    }
    [Fact] public void RecommendationThumbnailUsesMobileCompatibleImage()
    {
        var json=JObject.Parse("{'data':{'items':[{'content':{'id':'sm10','thumbnail':{'url':'https://example.com/image.jpg','listingUrl':'https://example.com/image.webp'}}}]}}");
        Assert.Equal("https://example.com/image.jpg", VideoDetailsService.ParseRelated(json,"sm9")[0].Thumbnail);
    }
    sealed class Handler:HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token)
        {
            Assert.Equal("/v1/recommend",r.RequestUri.AbsolutePath);Assert.Contains("recipeId=video_watch_recommendation",r.RequestUri.Query);Assert.Contains("videoId=sm9",r.RequestUri.Query);Assert.Contains("limit=10",r.RequestUri.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{'data':{'items':[]}}")});
        }
    }
    [Fact] public async Task RequestsReferenceRecipeAndValidatesId()
    {
        using var api=new NiconicoApiClient(new Handler());var service=new VideoDetailsService(api);
        Assert.Empty(await service.GetRelatedAsync("sm9"));await Assert.ThrowsAsync<ArgumentException>(()=>service.GetRelatedAsync("sm9&token=x"));
    }
}
