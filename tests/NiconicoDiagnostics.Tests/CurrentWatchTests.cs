using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class CurrentWatchTests
{
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<HttpResponseMessage>> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) => Run(r);
    }
    static HttpResponseMessage Reply(string body, HttpStatusCode code = HttpStatusCode.OK) => new HttpResponseMessage(code) { Content = new StringContent(body) };
    [Fact] public async Task FallsBackToInertHtmlMetadataAndUsesCurrentMediaShape()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = async r => {
            calls++;
            if (calls == 1) return Reply("{}", HttpStatusCode.BadRequest);
            if (calls == 2)
            {
                Assert.Equal("", r.RequestUri.Query);
                var data = JObject.Parse(@"{'video':{'id':'sm9','title':'current','thumbnail':{'player':'https://example.invalid/image'}},'client':{'watchId':'sm9','watchTrackId':'track'},'media':{'accessRightKey':'key','contents':{'videos':[{'id':'v','isAvailable':true,'qualityLevel':1}],'audios':[{'id':'a','isAvailable':true,'qualityLevel':1}]}}}");
                var envelope = new JObject { ["meta"] = new JObject { ["status"] = 200 }, ["data"] = new JObject { ["response"] = new JObject { ["$watchV4"] = new JObject { ["data"] = data } } } };
                return Reply("<html><meta content='" + WebUtility.HtmlEncode(envelope.ToString()) + "' NAME='server-response'/></html>");
            }
            var body = JObject.Parse(await r.Content.ReadAsStringAsync());
            Assert.Equal("v", (string)body["outputs"][0][0]);
            return Reply("{'data':{'contentUrl':'https://example.invalid/master.m3u8'}}", HttpStatusCode.Created);
        }});
        var video = await new VideoService(api).GetAsync("sm9");
        Assert.Equal("current", video.Title);
        Assert.Equal("https://example.invalid/image", video.Thumbnail);
        await new StreamingService(api).CreateAsync(video);
        Assert.Equal(3, calls);
    }
    [Fact] public void MissingMetadataFailsWithoutEchoingPage()
    {
        var e = Assert.Throws<FormatException>(() => WatchPageParser.Parse("<script>secret-cookie</script>"));
        Assert.DoesNotContain("secret", e.Message);
    }
    [Fact] public async Task InspectsAudioAndVideoWithoutFetchingKeysOrSegments()
    {
        int manifests = 0;
        using var api = new NiconicoApiClient(new Handler { Run = r => {
            string path = r.RequestUri.AbsolutePath;
            if (path == "/watch/sm9") return Task.FromResult(Reply(@"{'data':{'response':{'video':{'id':'sm9'},'client':{'watchId':'sm9','watchTrackId':'t'},'media':{'domand':{'accessRightKey':'k','videos':[{'id':'v','isAvailable':true,'qualityLevel':1}],'audios':[{'id':'a','isAvailable':true,'qualityLevel':1}]}}}}}"));
            if (path.EndsWith("/access-rights/hls")) return Task.FromResult(Reply("{'data':{'contentUrl':'https://example.invalid/master.m3u8'}}"));
            manifests++;
            if (path == "/master.m3u8") return Task.FromResult(Reply("#EXTM3U\n#EXT-X-MEDIA:TYPE=AUDIO,URI=\"audio.m3u8\"\n#EXT-X-STREAM-INF:CODECS=\"avc1.42c01e,mp4a.40.2\"\nvideo.m3u8\n"));
            Assert.Contains(path, new[] { "/audio.m3u8", "/video.m3u8" });
            return Task.FromResult(Reply("#EXTM3U\n#EXT-X-MAP:URI=\"init.mp4\"\n#EXT-X-KEY:METHOD=AES-128,URI=\"secret.key\"\n#EXTINF:6,\nsegment.m4s"));
        }});
        var service = new StreamingService(api);
        var summary = await service.InspectAsync(await service.CreateAsync(await new VideoService(api).GetAsync("sm9")));
        Assert.True(summary.HasFragmentedMp4);
        Assert.True(summary.HasAes128);
        Assert.False(summary.HasOtherEncryption);
        Assert.Equal(2, summary.ChildPlaylistsChecked);
        Assert.Equal(3, manifests);
        Assert.DoesNotContain("secret", Newtonsoft.Json.JsonConvert.SerializeObject(summary));
    }
}

