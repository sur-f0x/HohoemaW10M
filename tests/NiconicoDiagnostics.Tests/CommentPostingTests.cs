using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class CommentPostingTests
{
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<HttpResponseMessage>> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) => Run(r);
    }
    static HttpResponseMessage Reply(string s, HttpStatusCode code = HttpStatusCode.OK) => new HttpResponseMessage(code) { Content = new StringContent(s) };
    static string Watch(bool channel, string server) => new JObject { ["data"] = new JObject { ["response"] = new JObject {
        ["video"] = new JObject { ["id"] = "sm9" }, ["channel"] = channel ? new JObject() : null,
        ["comment"] = new JObject { ["nvComment"] = new JObject { ["server"] = server }, ["threads"] = new JArray {
            new JObject { ["id"] = "1", ["forkLabel"] = "main", ["isPostTarget"] = false }, new JObject { ["id"] = "2", ["forkLabel"] = "main", ["isPostTarget"] = true } } }
    } } }.ToString();
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PostsMainThreadWithCapturedPositionAndChannelAnonymity(bool channel)
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = async r => {
            calls++;
            if (calls == 1) return Reply(Watch(channel, "https://public.nvcomment.nicovideo.jp"));
            if (calls == 2) { Assert.Equal("?threadId=2", r.RequestUri.Query); Assert.Equal(HttpMethod.Get, r.Method); return Reply("{'data':{'postKey':'secret'}}"); }
            Assert.Equal("/v1/threads/2/comments", r.RequestUri.AbsolutePath); Assert.Equal("", r.RequestUri.Query); Assert.Equal("text/plain", r.Content.Headers.ContentType.MediaType); Assert.Equal("https://www.nicovideo.jp", string.Join("", r.Headers.GetValues("X-Request-With")));
            var body = JObject.Parse(await r.Content.ReadAsStringAsync());
            Assert.Equal("sm9", (string)body["videoId"]); Assert.Equal("テスト", (string)body["body"]);
            Assert.Equal(1234, (int)body["vposMs"]); Assert.Equal("secret", (string)body["postKey"]);
            Assert.Equal(!channel, body["commands"].ToString().Contains("184"));
            return Reply("{'meta':{'status':201},'data':{'no':42}}");
        }});
        var video = await new VideoService(api).GetAsync("sm9");
        var posted = await new CommentPostingService(api).PostAsync(video, "テスト", new[] { "184", "white" }, 1234, CancellationToken.None);
        Assert.Equal(42, posted.Number); Assert.Equal(3, calls);
    }
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://attacker.invalid")]
    public async Task InvalidInputOrServerDoesNotRequestPostKey(string input)
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = r => { calls++; return Task.FromResult(Reply(Watch(false, input.StartsWith("https") ? input : "https://public.nvcomment.nicovideo.jp"))); } });
        var video = await new VideoService(api).GetAsync("sm9");
        await Assert.ThrowsAnyAsync<Exception>(() => new CommentPostingService(api).PostAsync(video, input, null, 0, CancellationToken.None));
        Assert.Equal(1, calls);
    }
    [Fact]
    public async Task ChallengeStopsBeforePublishing()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = r => Task.FromResult(++calls == 1 ? Reply(Watch(false, "https://public.nvcomment.nicovideo.jp")) : Reply("{'data':{'postKey':'secret','challenge':{'isRequired':true,'siteKey':'private'}}}")) });
        var video = await new VideoService(api).GetAsync("sm9");
        var ex = await Assert.ThrowsAsync<CommentChallengeException>(() => new CommentPostingService(api).PostAsync(video, "test", null, 0, CancellationToken.None));
        Assert.Equal(2, calls); Assert.DoesNotContain("secret", ex.ToString());
    }
    [Theory]
    [InlineData(true, "FORBIDDEN", "FORBIDDEN")]
    [InlineData(true, "BOT_USER", "BOT_USER")]
    [InlineData(true, "BANNED", "BANNED")]
    [InlineData(true, "NOT_ALLOWED", "NOT_ALLOWED")]
    [InlineData(false, "EXPIRED_TOKEN", "EXPIRED_TOKEN")]
    [InlineData(false, "PRIVATE_RESPONSE_TEXT", "UNKNOWN")]
    public async Task FailuresIdentifyStageAndOnlyKnownErrorCodes(bool keyFailure, string code, string expected)
    {
        int calls = 0, writes = 0;
        using var api = new NiconicoApiClient(new Handler { Run = r => Task.FromResult(++calls == 1 ? Reply(Watch(false, "https://public.nvcomment.nicovideo.jp")) : keyFailure ? Reply("{'meta':{'errorCode':'" + code + "'}}", HttpStatusCode.Forbidden) : Reply("{'data':{'postKey':'secret'}}")) },
            new Handler { Run = r => { if (r.Method == HttpMethod.Get) return Task.FromResult(keyFailure ? Reply("{'meta':{'errorCode':'" + code + "'}}", HttpStatusCode.Forbidden) : Reply("{'data':{'postKey':'secret'}}")); writes++; Assert.False(r.Headers.Contains("Cookie")); return Task.FromResult(Reply("{'meta':{'errorCode':'" + code + "'}}", HttpStatusCode.Forbidden)); } });
        var video = await new VideoService(api).GetAsync("sm9");
        var ex = await Assert.ThrowsAsync<ApiException>(() => new CommentPostingService(api).PostAsync(video, "test", null, 0, CancellationToken.None));
        Assert.Equal(keyFailure ? code == "NOT_ALLOWED" ? "post-key-pc" : "post-key" : "comment-submit", ex.Operation);
        Assert.Equal(expected, ex.ErrorCode); Assert.Equal(403, ex.Status);
        Assert.Equal(keyFailure ? 0 : 1, writes); Assert.DoesNotContain("PRIVATE_RESPONSE_TEXT", ex.ToString());
    }
    [Fact]
    public async Task PostKeyUsesExplicitSessionOnIsolatedTransport()
    {
        var session = NiconicoCookieSession.Shared;
        session.Install("user_session_123_test");
        var target = new Uri("https://nvapi.nicovideo.jp/");
        session.Cookies.Add(target, new Cookie("nicosid", "test-browser-id", "/", ".nicovideo.jp") { Secure = true });
        session.Cookies.Add(new Uri("https://www.nicovideo.jp/"), new Cookie("private_host_only", "not-for-nvapi"));
        try
        {
            using var api = new NiconicoApiClient(new Handler { Run = r => { Assert.Equal("/watch/sm9", r.RequestUri.AbsolutePath); return Task.FromResult(Reply(Watch(false, "https://public.nvcomment.nicovideo.jp"))); } },
                new Handler { Run = r => {
                    var cookies = string.Join("", r.Headers.GetValues("Cookie"));
                    Assert.Contains("user_session=user_session_123_test", cookies);
                    Assert.Contains("nicosid=test-browser-id", cookies);
                    Assert.DoesNotContain("private_host_only", cookies);
                    Assert.False(r.Headers.Contains("X-Client-Os-Type")); Assert.Equal("https://www.nicovideo.jp", string.Join("", r.Headers.GetValues("X-Request-With")));
                    Assert.Equal("https://www.nicovideo.jp", string.Join("", r.Headers.GetValues("Origin")));
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("<html>private-response</html>", System.Text.Encoding.UTF8, "text/html") });
                } });
            var video = await new VideoService(api).GetAsync("sm9"); var ex = await Assert.ThrowsAsync<ApiException>(() => new CommentPostingService(api).PostAsync(video, "test", null, 0, CancellationToken.None));
            Assert.True(ex.SessionAttached); Assert.Equal("html", ex.ResponseKind);
            Assert.DoesNotContain("private-response", ex.ToString());
        }
        finally { session.Clear(); session.Cookies.GetCookies(target)["nicosid"].Expired = true; }
    }
    [Fact]
    public async Task NoPostTargetDoesNotRequestKey()
    {
        int calls = 0;
        var watch = JObject.Parse(Watch(false, "https://public.nvcomment.nicovideo.jp"));
        watch.SelectToken("data.response.comment.threads[1].isPostTarget").Replace(false);
        using var api = new NiconicoApiClient(new Handler { Run = r => { calls++; return Task.FromResult(Reply(watch.ToString())); } });
        var video = await new VideoService(api).GetAsync("sm9");
        await Assert.ThrowsAsync<InvalidOperationException>(() => new CommentPostingService(api).PostAsync(video, "test", null, 0, CancellationToken.None));
        Assert.Equal(1, calls);
    }
    [Fact]
    public async Task PcModeChallengeNeverPublishes()
    {
        int keys = 0;
        using var api = new NiconicoApiClient(new Handler { Run = r => {
            if (r.RequestUri.AbsolutePath == "/watch/sm9") return Task.FromResult(Reply(Watch(false, "https://public.nvcomment.nicovideo.jp")));
            Assert.Equal(HttpMethod.Get, r.Method);
            if (++keys == 1) return Task.FromResult(Reply("{'meta':{'errorCode':'NOT_ALLOWED'}}", HttpStatusCode.Forbidden));
            Assert.Equal("?threadId=2&pc=1", r.RequestUri.Query);
            return Task.FromResult(Reply("{'data':{'postKey':'secret','challenge':{'isRequired':true}}}"));
        }});
        var video = await new VideoService(api).GetAsync("sm9");
        await Assert.ThrowsAsync<CommentChallengeException>(() => new CommentPostingService(api).PostAsync(video, "test", null, 0, CancellationToken.None));
        Assert.Equal(2, keys);
    }
    [Fact]
    public async Task PcModeWithoutChallengePublishesExactlyOnce()
    {
        int keys = 0, writes = 0;
        using var api = new NiconicoApiClient(new Handler { Run = r => {
            if (r.RequestUri.AbsolutePath == "/watch/sm9") return Task.FromResult(Reply(Watch(false, "https://public.nvcomment.nicovideo.jp")));
            if (r.Method == HttpMethod.Get)
                return Task.FromResult(++keys == 1 ? Reply("{'meta':{'errorCode':'NOT_ALLOWED'}}", HttpStatusCode.Forbidden) : Reply("{'data':{'postKey':'secret','challenge':{'isRequired':false}}}"));
            writes++; Assert.Equal("?pc=1", r.RequestUri.Query);
            return Task.FromResult(Reply("{'data':{'no':42}}"));
        }});
        var video = await new VideoService(api).GetAsync("sm9");
        await new CommentPostingService(api).PostAsync(video, "test", null, 0, CancellationToken.None);
        Assert.Equal(2, keys); Assert.Equal(1, writes);
    }
    [Fact]
    public async Task ServerFailureDoesNotRetryWrite()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = r => Task.FromResult(++calls == 1 ? Reply(Watch(false, "https://public.nvcomment.nicovideo.jp")) : calls == 2 ? Reply("{'data':{'postKey':'secret'}}") : Reply("{}", HttpStatusCode.ServiceUnavailable)) });
        var video = await new VideoService(api).GetAsync("sm9");
        await Assert.ThrowsAsync<ApiException>(() => new CommentPostingService(api).PostAsync(video, "test", null, 0, CancellationToken.None));
        Assert.Equal(3, calls);
    }
}







