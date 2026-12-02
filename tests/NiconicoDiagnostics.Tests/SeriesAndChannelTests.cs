using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class SeriesAndChannelTests
{
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => Task.FromResult(Run(request));
    }
    static HttpResponseMessage Json(string value) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(value) };
    [Fact]
    public async Task OfficialSeriesNextIsAvailableWithoutDescriptionLookups()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = request => {
            calls++; return Json("{'data':{'response':{'video':{'id':'sm9','title':'Part1'},'series':{'video':{'next':{'id':'sm10','title':'Part2','thumbnail':{'url':'https://example.org/t.jpg'}}}}}}}");
        }});
        var video = await new VideoService(api).GetAsync("sm9");
        var related = await new VideoRelatedService(api).GetAsync(video, CancellationToken.None);
        Assert.Equal("sm10", related.NextPart.Id); Assert.Equal("Part2", related.NextPart.Title); Assert.Equal(1, calls);
    }
    [Fact]
    public async Task ChannelRecommendationsUseUpstreamRecipeAndEssentialCards()
    {
        using var api = new NiconicoApiClient(new Handler { Run = request => {
            if (request.RequestUri.Host == "www.nicovideo.jp")
                return Json("{'data':{'response':{'video':{'id':'so9','title':'番組'},'channel':{'id':'ch123'},'tag':{'items':[{'name':'アニメ'}]}}}}");
            Assert.Contains("recipeId=video_channel_watch_recommendation", request.RequestUri.Query);
            Assert.Contains("channelId=ch123", request.RequestUri.Query);
            Assert.Contains("tags=" + Uri.EscapeDataString("アニメ"), request.RequestUri.Query);
            return Json("{'data':{'items':[{'content':{'essential':{'id':'so10','title':'おすすめ','thumbnail':{'url':'https://example.org/t.jpg'}}}}]}}");
        }});
        var video = await new VideoService(api).GetAsync("so9");
        var cards = await new VideoDetailsService(api).GetRelatedAsync(video, CancellationToken.None);
        Assert.Equal("so10", Assert.Single(cards).Id);
    }
}
