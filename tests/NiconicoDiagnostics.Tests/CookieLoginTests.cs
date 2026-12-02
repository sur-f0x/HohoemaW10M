using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class CookieLoginTests
{
    [Fact]
    public async Task SessionOnlyLoginCollectsServerCookiesAndExportsThemForRestore()
    {
        using var client = new CookieLoginClient(new Handler { Run = r => {
            if (r.RequestUri.Host == "www.nicovideo.jp")
            {
                var response = Auth("1");
                response.Headers.TryAddWithoutValidation("Set-Cookie", new[] {
                    "nicosid=server-id; Domain=.nicovideo.jp; Path=/; Secure; HttpOnly",
                    "outside=blocked; Domain=example.com; Path=/; Secure" });
                return response;
            }
            Assert.Contains("nicosid=server-id", string.Join("", r.Headers.GetValues("Cookie")));
            var profile = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{'data':{}}") };
            profile.Headers.TryAddWithoutValidation("Set-Cookie", "domand_bid=server-media; Domain=.nicovideo.jp; Path=/; Secure");
            return profile;
        }});
        await client.ValidateAsync(Token);
        Assert.Contains("nicosid=server-id", client.ValidatedCredential);
        Assert.Contains("domand_bid=server-media", client.ValidatedCredential);
        Assert.DoesNotContain("outside", client.ValidatedCredential);
        var restored = new NiconicoCookieSession(); restored.Install(client.ValidatedCredential);
        Assert.Contains("nicosid=server-id", restored.Cookies.GetCookieHeader(new Uri("https://nvapi.nicovideo.jp/")));
        restored.Clear(); Assert.Empty(restored.Cookies.GetCookieHeader(new Uri("https://nvapi.nicovideo.jp/")));
    }
    [Fact]
    public async Task HeaderImportPreservesAdditionalCookiesAndClearsThemOnLogout()
    {
        string input = "user_session=user_session_123_testtoken; nicosid=test-id; domand_bid=test-media";
        var session = new NiconicoCookieSession();
        session.Install(input);
        var uri = new Uri("https://nvapi.nicovideo.jp/");
        Assert.Contains("nicosid=test-id", session.Cookies.GetCookieHeader(uri));
        Assert.Contains("domand_bid=test-media", session.Cookies.GetCookieHeader(uri));
        Assert.Empty(session.Cookies.GetCookieHeader(new Uri("https://example.com/")));
        using var client = new CookieLoginClient(new Handler { Run = r => {
            var header = string.Join("", r.Headers.GetValues("Cookie"));
            Assert.Contains("nicosid=test-id", header);
            Assert.Contains("domand_bid=test-media", header);
            return r.RequestUri.Host == "www.nicovideo.jp" ? Auth("1") : new HttpResponseMessage(HttpStatusCode.NotFound);
        }});
        await client.ValidateAsync(input);
        session.Clear(); Assert.Empty(session.Cookies.GetCookieHeader(uri));
    }
    [Theory]
    [InlineData("user_session=user_session_123_testtoken; nicosid=a; nicosid=b")]
    [InlineData("user_session=user_session_123_testtoken; invalid")]
    [InlineData("user_session=user_session_123_testtoken; nicosid=bad value")]
    public void RejectsMalformedBundleWithoutEcho(string input)
    {
        var ex = Assert.Throws<CookieLoginException>(() => NiconicoCookieSession.NormalizeCredential(input));
        Assert.DoesNotContain("testtoken", ex.ToString());
    }
    const string Token = "user_session_123_testtoken";
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(Run(request));
        }
    }
    static HttpResponseMessage Auth(string flag)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("") };
        if (flag != null) response.Headers.Add("x-niconico-authflag", flag);
        response.Headers.Add("x-niconico-id", "123");
        return response;
    }
    [Theory]
    [InlineData("user_session_123_testtoken")]
    [InlineData("user_session=user_session_123_testtoken; other=value")]
    [InlineData("Cookie: other=value; user_session=user_session_123_testtoken")]
    public void AcceptsRawValueAndCookieHeader(string input)
    {
        Assert.Equal(Token, NiconicoCookieSession.Normalize(input));
    }
    [Theory]
    [InlineData("")]
    [InlineData("mail@example.com")]
    [InlineData("user_session_123_testtoken\r\nX-Injected: bad")]
    [InlineData("user_session_123_testtoken; injected")]
    public void RejectsMalformedInputWithoutEchoingIt(string input)
    {
        var error = Assert.Throws<CookieLoginException>(() => NiconicoCookieSession.Normalize(input));
        Assert.DoesNotContain(Token, error.Message);
    }
    [Fact]
    public void CookieIsSharedAcrossNiconicoHttpsOnlyAndCanBeCleared()
    {
        var session = new NiconicoCookieSession();
        session.Install(Token);
        Assert.Contains(Token, session.Cookies.GetCookieHeader(new Uri("https://www.nicovideo.jp/")));
        Assert.Contains(Token, session.Cookies.GetCookieHeader(new Uri("https://nvapi.nicovideo.jp/v1/users/me")));
        Assert.Empty(session.Cookies.GetCookieHeader(new Uri("http://www.nicovideo.jp/")));
        Assert.Empty(session.Cookies.GetCookieHeader(new Uri("https://nicovideo.jp.example.com/")));
        session.Clear();
        Assert.Empty(session.Cookies.GetCookieHeader(new Uri("https://www.nicovideo.jp/")));
        Assert.Empty(session.Cookies.GetCookieHeader(new Uri("https://nvapi.nicovideo.jp/")));
    }
    [Theory]
    [InlineData("1", false)]
    [InlineData("3", true)]
    public async Task VerifiesLoginAndLoadsWhitelistedProfileFields(string flag, bool premium)
    {
        using var client = new CookieLoginClient(new Handler { Run = request =>
        {
            Assert.Equal("user_session=" + Token, string.Join("", request.Headers.GetValues("Cookie")));
            Assert.Equal("https", request.RequestUri.Scheme);
            if (request.RequestUri.Host == "www.nicovideo.jp") return Auth(flag);
            Assert.Equal("/v1/users/me", request.RequestUri.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
                "{'data':{'user':{'id':123,'nickname':'test user','icons':{'small':'https://example.com/icon.jpg'},'unrelatedPrivateField':'ignored'}}}") };
        }});
        var identity = await client.ValidateAsync(Token);
        Assert.Equal("123", identity.UserId);
        Assert.Equal("test user", identity.Nickname);
        Assert.Equal(premium, identity.IsPremium);
        Assert.Equal("https://example.com/icon.jpg", identity.IconUrl);
    }
    [Theory]
    [InlineData("0")]
    [InlineData(null)]
    public async Task ExpiredAndUnrecognizedCookiesDoNotBecomeLoggedIn(string flag)
    {
        int calls = 0;
        using var client = new CookieLoginClient(new Handler { Run = request => { calls++; return Auth(flag); } });
        var error = await Assert.ThrowsAsync<CookieLoginException>(() => client.ValidateAsync(Token));
        Assert.Equal(1, calls);
        Assert.DoesNotContain(Token, error.Message);
    }
    [Fact]
    public async Task RedirectIsNotFollowedWithCredential()
    {
        int calls = 0;
        using var client = new CookieLoginClient(new Handler { Run = request =>
        {
            calls++;
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://example.com/");
            return response;
        }});
        await Assert.ThrowsAsync<CookieLoginException>(() => client.ValidateAsync(Token));
        Assert.Equal(1, calls);
    }
    [Fact]
    public async Task OptionalProfileFailureKeepsVerifiedSession()
    {
        using var client = new CookieLoginClient(new Handler { Run = request =>
            request.RequestUri.Host == "www.nicovideo.jp" ? Auth("1") : new HttpResponseMessage(HttpStatusCode.NotFound)
        });
        var identity = await client.ValidateAsync(Token);
        Assert.Equal("123", identity.UserId);
        Assert.Equal("ユーザー 123", identity.Nickname);
    }
    [Fact]
    public async Task ServiceFailureIsNotReportedAsInvalidCookie()
    {
        using var client = new CookieLoginClient(new Handler { Run = request => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) });
        var error = await Assert.ThrowsAsync<ApiException>(() => client.ValidateAsync(Token));
        Assert.Equal(503, error.Status);
    }
    [Fact]
    public void ReplacingAccountRemovesPreviousAuthenticationCookies()
    {
        var session = new NiconicoCookieSession();
        session.Install(Token);
        session.Cookies.Add(new Uri("https://www.nicovideo.jp/"),
            new Cookie("user_session_secure", "old_secure_token", "/", ".nicovideo.jp") { Secure = true });
        session.Install("user_session_456_newtoken");
        string header = session.Cookies.GetCookieHeader(new Uri("https://www.nicovideo.jp/"));
        Assert.DoesNotContain(Token, header);
        Assert.DoesNotContain("old_secure_token", header);
        Assert.Contains("user_session_456_newtoken", header);
    }}
