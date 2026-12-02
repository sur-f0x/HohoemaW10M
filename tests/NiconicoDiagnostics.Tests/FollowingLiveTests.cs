using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json.Linq;
using Xunit;
public class FollowingLiveTests
{
    sealed class Handler:HttpMessageHandler
    {
        public Func<HttpRequestMessage,HttpResponseMessage> Run;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token)=>Task.FromResult(Run(r));
    }
    static HttpResponseMessage Json(string body)=>new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(body)};
    [Fact] public async Task FollowingCursorAndActorFiltersMatchToolkit()
    {
        using var api=new NiconicoApiClient(new Handler{Run=r=>{
            Assert.Equal("api.feed.nicovideo.jp",r.RequestUri.Host);Assert.Equal("/v1/activities/followings/users/42/publish",r.RequestUri.AbsolutePath);
            Assert.Contains("context=my_timeline",r.RequestUri.Query);Assert.Contains("cursor=a%2Bb%26c",r.RequestUri.Query);
            return Json("{'code':'ok','activities':[],'nextCursor':'next'}");
        }});
        var result=await new FollowingActivityService(api).GetAsync("publish","a+b&c","users","42");Assert.Equal("next",result.NextCursor);
    }
    [Fact] public void FollowingParsesVideosShortsAndLiveAndIgnoresUnknownItems()
    {
        var result=FollowingActivityService.Parse(JObject.Parse(@"{'code':'ok','activities':[
            {'id':'one','content':{'id':'sm9','type':'video','title':'video'},'actor':{'id':'42','type':'user','name':'投稿者'},'message':{'text':'投稿しました'},'thumbnailUrl':'https://example.test/a.jpg'},
            {'id':'two','content':{'id':'lv123','type':'program','title':'live'}},
            {'id':'three','content':{'id':'sm10','type':'shortVideo'}},
            {'content':{'id':'sm11','type':'unknown'}}, {'content':{'id':'bad','type':'video'}}]}") );
        Assert.Equal(3,result.Items.Count);Assert.False(result.Items[0].IsLive);Assert.Equal("投稿者",result.Items[0].Video.Owner);Assert.True(result.Items[1].IsLive);Assert.Equal("sm10",result.Items[2].Video.Id);Assert.Null(result.NextCursor);
    }
    [Fact] public void FeedErrorsAreNotDisplayedAsEmptySuccess()=>Assert.Throws<ApiException>(()=>FollowingActivityService.Parse(JObject.Parse("{'code':'unauthorized'}")));
    [Fact] public async Task LiveSearchUsesCurrentHostFiltersAndFiftyItemPages()
    {
        using var api=new NiconicoApiClient(new Handler{Run=r=>{
            Assert.Equal("api.live2.nicovideo.jp",r.RequestUri.Host);Assert.Equal("/api/v1/search/program/list",r.RequestUri.AbsolutePath);
            Assert.Contains("keyword=a%26b",r.RequestUri.Query);Assert.Contains("status=released",r.RequestUri.Query);Assert.Contains("sort=viewersDesc",r.RequestUri.Query);Assert.Contains("providerType=channel",r.RequestUri.Query);
            return Json("{'meta':{'status':200,'totalCount':51},'data':[{'programId':'lv9','program':{'title':'live','schedule':{'status':'RELEASED'}},'programProvider':{'name':'owner'},'thumbnail':{'large':'https://example.test/a.jpg'},'statistics':{'viewers':123}}]}");
        }});
        var result=await new LiveService(api).SearchAsync("a&b",1,"released","viewersDesc","channel");Assert.True(result.HasNext);Assert.Equal("owner",result.Items[0].Owner);Assert.Equal(123,result.Items[0].Views);
        Assert.False(LiveService.ParseSearch(JObject.Parse("{'meta':{'totalCount':51},'data':[{'programId':'lv9'}]}"),2).HasNext);
    }
    [Theory]
    [InlineData("lv9","lv9")]
    [InlineData("https://live.nicovideo.jp/watch/lv9?ref=test","lv9")]
    [InlineData("https://nico.ms/lv12","lv12")]
    public void AcceptsLiveIdsAndOfficialLinks(string input,string id){Assert.True(LiveService.TryGetId(input,out var actual));Assert.Equal(id,actual);}
    [Theory]
    [InlineData("https://live.nicovideo.jp.evil.test/watch/lv9")]
    [InlineData("https://user@live.nicovideo.jp/watch/lv9")]
    [InlineData("https://live.nicovideo.jp:8080/watch/lv9")]
    [InlineData("lv9/more")]
    [InlineData("sm9")]
    public void RejectsUnrecognizedLiveLinks(string input)=>Assert.False(LiveService.TryGetId(input,out _));
    static string Html(string socket,string reasons="[]")=>"<script data-props='"+WebUtility.HtmlEncode("{\"program\":{\"title\":\"A & B\",\"status\":\"ON_AIR\",\"supplier\":{\"name\":\"owner\"}},\"site\":{\"relive\":{\"webSocketUrl\":\""+socket+"\"}},\"userProgramWatch\":{\"rejectedReasons\":"+reasons+"}}")+"' id=\"embedded-data\"></script>";
    [Fact] public void EmbeddedPageDecodesAttributesAndRecognizesAccessRestrictions()
    {
        var info=LiveService.ParseWatch(Html("wss://a.live2.nicovideo.jp/watch?token=hidden","[\"NOT_LOGIN\"]"),"lv9");
        Assert.Equal("A & B",info.Title);Assert.Equal("owner",info.Owner);Assert.True(info.Rejected);Assert.NotNull(info.Socket);
        Assert.Null(LiveService.ParseWatch(Html("wss://nicovideo.jp.evil.test/socket"),"lv9").Socket);
    }
    [Fact] public void WatchStartRequestsHlsAndDisablesUnimplementedLivePosting()
    {
        var message=LiveService.StartMessage();Assert.Equal("startWatching",(string)message["type"]);Assert.Equal("hls",(string)message.SelectToken("data.stream.protocol"));Assert.Equal("abr",(string)message.SelectToken("data.stream.quality"));Assert.False((bool)message.SelectToken("data.room.commentable"));
    }
    [Fact] public async Task InvalidFiltersAndActorCannotMakeRequests()
    {
        using var api=new NiconicoApiClient(new Handler {Run=r=>throw new Exception("No network expected")});
        await Assert.ThrowsAsync<ArgumentException>(()=>new LiveService(api).SearchAsync("test",status:"bad"));
        await Assert.ThrowsAsync<ArgumentException>(()=>new FollowingActivityService(api).GetAsync(actorType:"users",actorId:"../42"));
    }
}
