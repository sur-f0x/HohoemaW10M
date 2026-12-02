using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class VideoThumbnailTests
{
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => Task.FromResult(Run(request));
    }
    static HttpResponseMessage Json(string body) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
    [Fact]
    public async Task UsesOneValidatedIdPerRequestAndDeduplicates()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = request =>
        {
            Interlocked.Increment(ref calls);
            Assert.Equal("?watchIds=sm9", request.RequestUri.Query);
            return Json("{'data':{'items':[{'video':{'id':'sm9','thumbnail':{'url':'https://nicovideo.cdn.nimg.jp/thumbnails/9/9'}}}]}}");
        }});
        var result = await new VideoThumbnailService(api).GetAsync(new[] { "sm9", "sm9", null, "../bad" });
        Assert.Equal(1, calls);
        Assert.Equal("https://nicovideo.cdn.nimg.jp/thumbnails/9/9", result["sm9"]);
    }
    [Fact]
    public async Task IgnoresUnrequestedVideoAndUnsafeOrMissingThumbnail()
    {
        using var api = new NiconicoApiClient(new Handler { Run = request =>
            Json("{'data':{'items':[{'video':{'id':'sm10','thumbnail':{'url':'https://example.com/wrong.jpg'}}},{'video':{'id':'sm9','thumbnail':{'url':'file:///secret'}}}]}}")
        });
        Assert.Empty(await new VideoThumbnailService(api).GetAsync(new[] { "sm9" }));
    }
    [Fact]
    public async Task UnavailableEntryDoesNotPreventOtherThumbnails()
    {
        using var api = new NiconicoApiClient(new Handler { Run = request =>
        {
            if (request.RequestUri.Query == "?watchIds=sm9") return new HttpResponseMessage(HttpStatusCode.NotFound);
            return Json("{'data':{'items':[{'video':{'id':'sm11','thumbnail':{'listingUrl':'https://example.com/image.jpg'}}}]}}");
        }});
        var result = await new VideoThumbnailService(api).GetAsync(new[] { "sm9", "sm11" });
        Assert.Single(result);
        Assert.Equal("https://example.com/image.jpg", result["sm11"]);
    }
}
