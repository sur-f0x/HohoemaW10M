using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class ApiTests
{
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<HttpResponseMessage>> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) => Run(r);
    }
    static HttpResponseMessage Json(string text, HttpStatusCode status = HttpStatusCode.OK) => new HttpResponseMessage(status) { Content = new StringContent(text) };
    const string Watch = @"{'data':{'response':{'video':{'id':'sm9','title':'test','count':{'view':9},'thumbnail':{'url':'https://example.invalid/t.jpg'}},'owner':{'nickname':'owner'},'client':{'watchId':'sm9','watchTrackId':'secret-track'},'media':{'domand':{'accessRightKey':'secret-key','audios':[{'id':'a','isAvailable':true,'qualityLevel':1}],'videos':[{'id':'blocked','isAvailable':false,'qualityLevel':0},{'id':'low','isAvailable':true,'qualityLevel':1},{'id':'high','isAvailable':true,'qualityLevel':2}]}}}}}";
    [Fact] public async Task WatchAndHlsFollowReferenceContract()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = async r => {
            Assert.Equal("6", string.Join("", r.Headers.GetValues("X-Frontend-Id")));
            if (++calls == 1) { Assert.Equal("?responseType=json", r.RequestUri.Query); return Json(Watch); }
            Assert.Equal(HttpMethod.Post, r.Method);
            Assert.Equal("secret-key", string.Join("", r.Headers.GetValues("X-Access-Right-Key")));
            var body = JObject.Parse(await r.Content.ReadAsStringAsync());
            Assert.Equal("low", (string)body["outputs"][0][0]);
            Assert.Equal("a", (string)body["outputs"][0][1]);
            return Json("{'meta':{'status':201},'data':{'contentUrl':'https://example.invalid/secret.m3u8?token=secret'}}", HttpStatusCode.Created);
        }});
        var video = await new VideoService(api).GetAsync("sm9");
        Assert.Equal(9, video.Views);
        var stream = await new StreamingService(api).CreateAsync(video);
        Assert.DoesNotContain("secret", stream.ToString());
        Assert.DoesNotContain("secret", Newtonsoft.Json.JsonConvert.SerializeObject(stream));
        Assert.DoesNotContain("secret", Newtonsoft.Json.JsonConvert.SerializeObject(video));
    }
    [Fact] public async Task HttpErrorsDoNotLeakResponseOrUrl()
    {
        using var api = new NiconicoApiClient(new Handler { Run = r => Task.FromResult(Json("secret-cookie", HttpStatusCode.Forbidden)) });
        var e = await Assert.ThrowsAsync<ApiException>(() => new VideoService(api).GetAsync("sm9"));
        Assert.Equal(403, e.Status);
        Assert.DoesNotContain("secret", e.ToString());
    }
    [Fact] public async Task RejectsInvalidIdBeforeNetwork()
    {
        using var api = new NiconicoApiClient(new Handler { Run = r => throw new Exception("Network must not run") });
        await Assert.ThrowsAsync<ArgumentException>(() => new VideoService(api).GetAsync("sm9?token=secret"));
    }
}
