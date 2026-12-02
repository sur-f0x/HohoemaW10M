using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Xunit;
public class RankingTests
{
    sealed class Handler:HttpMessageHandler
    {
        public Func<HttpRequestMessage,HttpResponseMessage> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token)=>Task.FromResult(Run(r));
    }
    static HttpResponseMessage Json(string body)=>new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)};
    [Fact] public async Task CurrentCategoriesMatchUpstreamAndDoNotUseRetiredGenresApi()
    {
        using var api=new NiconicoApiClient(new Handler {Run=r=>throw new Exception("No network expected")});
        var genres=await new RankingService(api).GetGenresAsync();
        Assert.Equal(23,genres.Count);Assert.Equal("e9uj2uks",genres[0].Key);Assert.Equal("総合",genres[0].Label);
        Assert.Contains(genres,g=>g.Key=="dshv5do5"&&g.Label=="ボカロ");
        Assert.Contains(genres,g=>g.Key=="wnm2mhv0"&&g.Label=="音声合成実況・解説・劇場");
        Assert.Contains(genres,g=>g.Key=="p1acxuoz"&&g.Label=="MMD");Assert.Contains(genres,g=>g.Key=="6mkdo4xd"&&g.Label=="VTuber");
        Assert.Equal(genres.Count,genres.Select(g=>g.Key).Distinct().Count());
    }
    [Theory]
    [InlineData("all","e9uj2uks")]
    [InlineData("music_sound","wq76qdin")]
    [InlineData("mmd","p1acxuoz")]
    [InlineData("vtuber","6mkdo4xd")]
    [InlineData("4eet3ca4","4eet3ca4")]
    public async Task CurrentRankingPreservesPeriodPageAndMigratesLegacyKeys(string key,string id)
    {
        using var api=new NiconicoApiClient(new Handler {Run=r=>{
            Assert.Equal("www.nicovideo.jp",r.RequestUri.Host);Assert.Equal("/ranking/genre/"+id,r.RequestUri.AbsolutePath);
            Assert.Contains("term=month",r.RequestUri.Query);Assert.Contains("page=3",r.RequestUri.Query);Assert.Contains("tag=all",r.RequestUri.Query);Assert.Contains("responseType=json",r.RequestUri.Query);
            return Json("{'data':{'response':{'$getTeibanRanking':{'data':{'items':[{'id':'sm9','title':'test','owner':{'name':'投稿者'}}],'hasNext':true}},'page':{'pagination':{'totalCount':1000}}}}}");
        }});
        var page=await new RankingService(api).GetAsync(key,"month",3);
        Assert.True(page.HasNext);Assert.Equal("sm9",page.Items[0].Id);Assert.Equal("投稿者",page.Items[0].Owner);Assert.Equal(1000,page.TotalCount);
    }
    [Fact] public async Task RejectsUnknownGenreAndInvalidTermBeforeNetwork()
    {
        using var api=new NiconicoApiClient(new Handler {Run=r=>throw new Exception("No network expected")});
        await Assert.ThrowsAsync<ArgumentException>(()=>new RankingService(api).GetAsync("all","invalid"));
        await Assert.ThrowsAsync<ArgumentException>(()=>new RankingService(api).GetAsync("../watch/sm9"));
    }
    [Fact] public async Task LastPageCannotOfferAnEleventhPage()
    {
        using var api=new NiconicoApiClient(new Handler{Run=r=>Json("{'data':{'response':{'$getTeibanRanking':{'data':{'items':[],'hasNext':true}}}}}")});
        Assert.False((await new RankingService(api).GetAsync("all","hour",10)).HasNext);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>new RankingService(api).GetAsync("all","hour",11));
    }
}
