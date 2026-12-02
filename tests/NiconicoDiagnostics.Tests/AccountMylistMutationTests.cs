using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class AccountMylistMutationTests
{
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<HttpResponseMessage>> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => Run(request);
    }
    static HttpResponseMessage Json(string value, HttpStatusCode code = HttpStatusCode.OK) => new HttpResponseMessage(code) { Content = new StringContent(value) };
    [Fact]
    public async Task CreateAndEditUseEscapedFormAndRetainVisibilityAndSort()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = async request => {
            Assert.Equal(calls++ == 0 ? HttpMethod.Post : HttpMethod.Put, request.Method);
            Assert.Equal("application/x-www-form-urlencoded", request.Content.Headers.ContentType.MediaType);
            string form = WebUtility.UrlDecode(await request.Content.ReadAsStringAsync());
            Assert.Contains("name=音楽 & 動画", form); Assert.Contains("isPublic=false", form); Assert.Contains("defaultSortKey=viewCount", form);
            Assert.Equal("https://www.nicovideo.jp", request.Headers.GetValues("Origin").Single());
            Assert.Equal("https://www.nicovideo.jp", request.Headers.GetValues("X-Request-With").Single());
            return Json("{'meta':{'status':200}}");
        }});
        var service = new AccountMylistService(api);
        var list = new AccountMylist { Id = 42, Label = "音楽 & 動画", IsPublic = false, SortKey = "viewCount" };
        await service.CreateAsync(list, CancellationToken.None); await service.EditAsync(list, CancellationToken.None);
        Assert.Equal(2, calls);
    }
    [Fact]
    public async Task WatchLaterReadsCorrectEnvelopeAndDeletesByItemId()
    {
        using var api = new NiconicoApiClient(new Handler { Run = request => {
            Assert.Equal("/v1/users/me/watch-later", request.RequestUri.AbsolutePath);
            if (request.Method == HttpMethod.Get) return Task.FromResult(Json("{'data':{'watchLater':{'totalCount':40,'hasNext':true,'items':[{'itemId':55555,'watchId':'sm9','status':'public','video':{'id':'sm9','title':'動画','thumbnail':{'url':'https://example.org/t.jpg','listingUrl':'https://example.org/t.webp'}}},{'itemId':66666,'status':'deleted','video':{'id':'sm1'}}]}}}"));
            Assert.Equal(HttpMethod.Delete, request.Method); Assert.Equal("?itemIds=55555", request.RequestUri.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        }});
        var service = new AccountMylistService(api); var list = new AccountMylist { IsWatchLater = true };
        var result = await service.ItemsAsync(list, 1, CancellationToken.None);
        Assert.Equal(40, result.Videos.TotalCount); Assert.True(result.Videos.HasNext);
        Assert.EndsWith("t.jpg", Assert.Single(result.Videos.Items).Thumbnail);
        await service.RemoveItemAsync(list, result.ItemIds["sm9"], CancellationToken.None);
    }
    [Fact]
    public async Task AddWatchLaterUsesWatchIdAndDuplicateDoesNotRetry()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = async request => {
            calls++; Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Contains("watchId=sm9", await request.Content.ReadAsStringAsync());
            return Json("{'meta':{'status':409}}", HttpStatusCode.Conflict);
        }});
        Assert.False(await new AccountMylistService(api).AddAsync(new AccountMylist { IsWatchLater = true }, "sm9", CancellationToken.None));
        Assert.Equal(1, calls);
    }
    [Fact]
    public async Task MylistItemRegistrationAndRemovalUseDifferentIdentifiers()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = request => {
            Assert.Equal("/v1/users/me/mylists/42/items", request.RequestUri.AbsolutePath);
            Assert.Equal(calls++ == 0 ? "?itemId=sm9&description=" : "?itemIds=123456", request.RequestUri.Query);
            return Task.FromResult(Json("{'meta':{'status':200}}"));
        }});
        var service = new AccountMylistService(api); var list = new AccountMylist { Id = 42 };
        await service.AddAsync(list, "sm9", CancellationToken.None); await service.RemoveItemAsync(list, 123456, CancellationToken.None);
    }
    [Fact]
    public async Task FailedWriteIsNotAutomaticallyRepeatedAndKeepsHttpStatus()
    {
        int calls = 0;
        using var api = new NiconicoApiClient(new Handler { Run = request => { calls++; return Task.FromResult(Json("{'meta':{'status':200}}", HttpStatusCode.Forbidden)); } });
        var error = await Assert.ThrowsAsync<ApiException>(() => new AccountMylistService(api).CreateAsync(new AccountMylist { Label = "テスト" }, CancellationToken.None));
        Assert.Equal(403, error.Status); Assert.Equal(1, calls);
    }
    [Fact]
    public void InvalidMylistOrItemCannotIssueDelete()
    {
        using var api = new NiconicoApiClient(new Handler { Run = request => throw new Exception("Network must not be called") });
        var service = new AccountMylistService(api);
        Assert.Throws<ArgumentException>(() => { _ = service.DeleteAsync(new AccountMylist { IsWatchLater = true }, CancellationToken.None); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = service.RemoveItemAsync(new AccountMylist { Id = 42 }, 0, CancellationToken.None); });
    }
    [Fact]
    public void EssentialVideoAndMissingStatusAreReadableButHiddenVideosAreExcluded()
    {
        var page = AccountMylistService.ParseItems(JObject.Parse("{'data':{'mylist':{'items':[{'itemId':1,'video':{'essential':{'id':'sm9','title':'動画'}}},{'status':'private','video':{'id':'sm2'}}]}}}"), false);
        Assert.Equal("sm9", Assert.Single(page.Videos.Items).Id); Assert.Equal(1, page.ItemIds["sm9"]);
    }
}
