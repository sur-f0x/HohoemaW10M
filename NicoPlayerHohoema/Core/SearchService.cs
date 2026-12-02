using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class VideoSummary
    {
        public string Id {get;set;} public string Title {get;set;} public string Thumbnail {get;set;}
        public string Owner { get; set; }
        public long Views {get;set;} public long Comments {get;set;}
        public string Counts => "再生 "+Views.ToString("N0")+" ・ コメント "+Comments.ToString("N0");
    }
    public sealed class VideoSearchPage
    {
        public IReadOnlyList<VideoSummary> Items {get;set;} public bool HasNext {get;set;} public long TotalCount {get;set;}
    }
    public enum VideoSearchMode { Keyword, Tag }
    public enum VideoSearchOrder { Popular, Newest, MostViewed, MostCommented }
    public sealed class SearchService
    {
        readonly NiconicoApiClient api;
        public SearchService(NiconicoApiClient api){this.api=api;}
        public Task<VideoSearchPage> SearchAsync(string keyword,int page=1,CancellationToken token=default(CancellationToken)) => SearchAsync(keyword,VideoSearchMode.Keyword,VideoSearchOrder.Popular,page,token);
        public async Task<VideoSearchPage> SearchAsync(string keyword,VideoSearchMode mode,VideoSearchOrder order,int page=1,CancellationToken token=default(CancellationToken))
        {
            if(string.IsNullOrWhiteSpace(keyword))throw new ArgumentException("Keyword is required.");
            if(page<1)throw new ArgumentOutOfRangeException(nameof(page));
            if(!Enum.IsDefined(typeof(VideoSearchMode),mode)||!Enum.IsDefined(typeof(VideoSearchOrder),order))throw new ArgumentException("Invalid search option.");
            string key=order==VideoSearchOrder.Newest?"registeredAt":order==VideoSearchOrder.MostViewed?"viewCount":order==VideoSearchOrder.MostCommented?"commentCount":"hot";
            string direction=order==VideoSearchOrder.Popular?"none":"desc";
            var json=await api.SendAsync(HttpMethod.Get,"https://nvapi.nicovideo.jp/v2/search/video?"+(mode==VideoSearchMode.Tag?"tag":"keyword")+"="+Uri.EscapeDataString(keyword.Trim())+"&sortKey="+key+"&sortOrder="+direction+"&pageSize=25&page="+page,null,null,token).ConfigureAwait(false);
            return Parse(json);
        }
        public static VideoSearchPage Parse(JObject json)
        {
            var items=new List<VideoSummary>();var data=json["data"] as JObject;
            var source=data?["items"] as JArray;
            if(source==null)throw new FormatException("Missing search results.");
            foreach(var v in source)
            {
                string id=(string)v["id"];if(string.IsNullOrEmpty(id))continue;
                items.Add(new VideoSummary {Id=id,Title=(string)v["title"]??id,Thumbnail=(string)v.SelectToken("thumbnail.listingUrl")??(string)v.SelectToken("thumbnail.url"),
                    Owner=(string)v.SelectToken("owner.name")??(string)v.SelectToken("owner.nickname")??(string)v.SelectToken("channel.name"),
                    Views=(long?)v.SelectToken("count.view")??0,Comments=(long?)v.SelectToken("count.comment")??0});
            }
            return new VideoSearchPage {Items=items,HasNext=(bool?)data["hasNext"]??false,TotalCount=(long?)data["totalCount"]??0};
        }
    }
}

