using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class DiscoveryTests
{
    sealed class Handler:HttpMessageHandler
    {
        public Action<HttpRequestMessage> Inspect;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct)
        {Inspect(r);return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{'data':{'items':[],'hasNext':false}}")});}
    }
    [Theory]
    [InlineData(VideoSearchOrder.Popular,"hot","none")]
    [InlineData(VideoSearchOrder.Newest,"registeredAt","desc")]
    [InlineData(VideoSearchOrder.MostViewed,"viewCount","desc")]
    [InlineData(VideoSearchOrder.MostCommented,"commentCount","desc")]
    public async Task SearchOrdersFollowReference(VideoSearchOrder order,string key,string direction)
    {
        using var api=new NiconicoApiClient(new Handler{Inspect=r=>{Assert.Contains("sortKey="+key,r.RequestUri.Query);Assert.Contains("sortOrder="+direction,r.RequestUri.Query);Assert.Contains("page=3",r.RequestUri.Query);}});
        await new SearchService(api).SearchAsync("test",VideoSearchMode.Keyword,order,3);
    }
    [Fact] public async Task TagSearchUsesEncodedTagAndNotKeyword()
    {
        using var api=new NiconicoApiClient(new Handler{Inspect=r=>{Assert.Contains("tag=%E9%9F%B3%E6%A5%BD%20%26%20test",r.RequestUri.AbsoluteUri);Assert.DoesNotContain("keyword=",r.RequestUri.Query);}});
        await new SearchService(api).SearchAsync("音楽 & test",VideoSearchMode.Tag,VideoSearchOrder.Newest);
    }
    [Fact] public async Task InvalidOptionsNeverReachNetwork()
    {
        using var api=new NiconicoApiClient(new Handler{Inspect=r=>throw new Exception("No request expected")});
        await Assert.ThrowsAsync<ArgumentException>(()=>new SearchService(api).SearchAsync("test",(VideoSearchMode)99,VideoSearchOrder.Popular));
        await Assert.ThrowsAsync<ArgumentException>(()=>new SearchService(api).SearchAsync("test",VideoSearchMode.Keyword,(VideoSearchOrder)99));
    }
    static SavedVideo[] Saved()=>new[]{
        new SavedVideo{Id="sm9",Title="Zebra 音楽",AddedAt=DateTimeOffset.Parse("2026-11-01T00:00:00Z")},
        new SavedVideo{Id="sm10",Title="Apple",AddedAt=DateTimeOffset.Parse("2026-11-03T00:00:00Z")},
        new SavedVideo{Id="sm11",Title="Music",AddedAt=DateTimeOffset.Parse("2026-11-02T00:00:00Z")}};
    [Fact] public void SavedFilterMatchesTitleAndIdWithoutCaseSensitivity()
    {
        Assert.Equal("sm9",SavedVideoQuery.Apply(Saved()," 音楽 ",SavedVideoSort.Newest).Single().Id);
        Assert.Equal("sm9",SavedVideoQuery.Apply(Saved(),"SM9",SavedVideoSort.Newest).Single().Id);
        Assert.Equal("sm10",SavedVideoQuery.Apply(Saved(),"apple",SavedVideoSort.Newest).Single().Id);
    }
    [Theory]
    [InlineData(SavedVideoSort.Newest,"sm10,sm11,sm9")]
    [InlineData(SavedVideoSort.Oldest,"sm9,sm11,sm10")]
    [InlineData(SavedVideoSort.Title,"sm10,sm11,sm9")]
    public void SavedSortPreservesRequestedOrder(SavedVideoSort order,string expected)
    {Assert.Equal(expected,string.Join(",",SavedVideoQuery.Apply(Saved(),"",order).Select(x=>x.Id)));}
    [Fact] public void FilteringDoesNotMutateStoredCollection()
    {
        var data=SavedVideoCollection.Parse(null);foreach(var v in Saved())data.Add(v.Id,v.Title,v.AddedAt);
        string before=data.ToJson();Assert.Empty(SavedVideoQuery.Apply(data.Items,"not found",SavedVideoSort.Title));
        Assert.True(data.Contains("sm9"));Assert.Equal(before,data.ToJson());Assert.Equal(3,SavedVideoQuery.Apply(data.Items,"",SavedVideoSort.Newest).Count);
    }
}
