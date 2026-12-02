using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class AccountMylistTests
{
    sealed class Handler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string json;
            if (request.RequestUri.AbsolutePath.EndsWith("/mylists"))
            {
                Assert.Equal("?sampleItemCount=1", request.RequestUri.Query);
                json = "{'data':{'mylists':[{'id':42,'name':'music','itemsCount':2,'sampleItems':[]}]}}";
            }
            else
            {
                Assert.Equal("/v1/users/me/mylists/42", request.RequestUri.AbsolutePath);
                Assert.Contains("page=2", request.RequestUri.Query);
                json = "{'data':{'mylist':{'hasNext':true,'items':[{'status':'deleted','video':{'id':'sm1'}},{'status':'public','video':{'id':'sm9','title':'song'}}]}}}";
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
    [Fact] public async Task OwnListOpensPagedPlayableItems()
    {
        using var api = new NiconicoApiClient(new Handler());
        var service = new AccountMylistService(api);
        var list = Assert.Single(await service.ListAsync(CancellationToken.None));
        Assert.Equal("music", list.Label);
        var page = await service.VideosAsync(list.Id, 2, CancellationToken.None);
        Assert.True(page.HasNext);
        Assert.Equal("sm9", Assert.Single(page.Items).Id);
    }
}
