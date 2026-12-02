using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class CreatorServiceTests
{
    sealed class Handler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, string> Reply;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        { ct.ThrowIfCancellationRequested(); return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Reply(r)) }); }
    }
    [Fact] public async Task LoadsRequestedProfileAndPublicDescription()
    {
        using var api = new NiconicoApiClient(new Handler { Reply = r => {
            Assert.Equal("/v1/users/4", r.RequestUri.AbsolutePath);
            return "{'data':{'user':{'id':4,'nickname':'author','icons':{'large':'https://example.com/icon.jpg'},'description':'hello<br>world<script>bad</script>','followerCount':42}}}";
        }});
        var result = await new CreatorService(api).GetAsync("4", CancellationToken.None);
        Assert.Equal("author", result.Name); Assert.Equal("hello\nworld", result.Description); Assert.Equal(42, result.Followers);
        Assert.Equal("https://example.com/icon.jpg", result.Icon);
        await Assert.ThrowsAsync<ArgumentException>(() => new CreatorService(api).GetAsync("4/../../other", CancellationToken.None));
    }
    [Fact] public async Task RejectsWrongProfileRatherThanShowingAnotherCreator()
    {
        using var api = new NiconicoApiClient(new Handler { Reply = r => "{'data':{'user':{'id':5}}}" });
        await Assert.ThrowsAsync<FormatException>(() => new CreatorService(api).GetAsync("4", CancellationToken.None));
    }
    [Fact] public async Task PaginatesEssentialVideoShapeAndUsesLegacyCompatibleThumbnail()
    {
        using var api = new NiconicoApiClient(new Handler { Reply = r => {
            Assert.Contains("page=2", r.RequestUri.Query); Assert.Contains("pageSize=25", r.RequestUri.Query);
            return "{'data':{'totalCount':51,'items':[{'essential':{'id':'sm9','title':'video','thumbnail':{'url':'https://example.com/image.jpg','listingUrl':'https://example.com/image.webp'},'count':{'view':3}}}]}}";
        }});
        var result = await new CreatorService(api).GetVideosAsync("4", 2, CancellationToken.None);
        Assert.True(result.HasNext); Assert.Single(result.Items); Assert.Equal("https://example.com/image.jpg", result.Items[0].Thumbnail);
        Assert.Equal(3, result.Items[0].Views);
        Assert.False(CreatorService.ParseVideos(JObject.Parse("{'data':{'totalCount':50,'items':[]}}"), 2).HasNext);
    }
    [Fact] public void MetadataContainsOwnerIdIconAndChannelType()
    {
        var d = VideoDetailsService.ParseDetails(JObject.Parse("{'data':{'items':[{'video':{'id':'so1','owner':{'type':'channel','id':'ch123','name':'channel','iconUrl':'https://example.com/icon.jpg'}}}]}}"), "so1");
        Assert.True(d.IsChannel); Assert.Equal("ch123", d.OwnerId); Assert.Equal("https://example.com/icon.jpg", d.OwnerIcon);
    }
}
