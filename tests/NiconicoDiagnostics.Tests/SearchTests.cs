using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json.Linq;
using Xunit;
public class SearchTests
{
    sealed class Handler:HttpMessageHandler
    {
        public Func<HttpRequestMessage,HttpResponseMessage> Respond;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token)=>Task.FromResult(Respond(r));
    }
    [Fact] public async Task EncodesKeywordAndRequestsCorrectPage()
    {
        using var api=new NiconicoApiClient(new Handler {Respond=r=>
        {
            Assert.Contains("keyword=%E9%99%B0%E9%99%BD%E5%B8%AB%20%26%20test",r.RequestUri.AbsoluteUri);
            Assert.Contains("page=2",r.RequestUri.Query);
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{'data':{'items':[],'hasNext':false,'totalCount':0}}")};
        }});
        Assert.Empty((await new SearchService(api).SearchAsync("陰陽師 & test",2)).Items);
    }
    [Fact] public void ParsesMetadataAndPagination()
    {
        var page=SearchService.Parse(JObject.Parse(@"{'data':{'items':[{'id':'sm9','title':'test','count':{'view':12,'comment':4},'thumbnail':{'url':'fallback','listingUrl':'listing'}}],'hasNext':true,'totalCount':100}}"));
        Assert.True(page.HasNext);Assert.Equal(100,page.TotalCount);Assert.Equal("listing",page.Items[0].Thumbnail);Assert.Equal(4,page.Items[0].Comments);
    }
    [Fact] public async Task RejectsEmptyQueryBeforeSending()
    {
        using var api=new NiconicoApiClient(new Handler {Respond=r=>throw new Exception("Must not run")});
        await Assert.ThrowsAsync<ArgumentException>(()=>new SearchService(api).SearchAsync(" "));
    }
}
