using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class VideoDetails
    {
        public string Id {get;set;} public string Title {get;set;}public string Owner {get;set;}
        public string OwnerId { get; set; }
        public string OwnerIcon { get; set; }
        public bool IsChannel { get; set; }
        public long Views {get;set;}public long Comments {get;set;}public int DurationSeconds {get;set;}
        public string RegisteredAt {get;set;} public string Description {get;set;}
        public string Tags {get;set;}
        public IReadOnlyList<string> TagNames {get;set;}=new List<string>();
    }
    public sealed class VideoDetailsService
    {
        readonly NiconicoApiClient api;
        public VideoDetailsService(NiconicoApiClient api){this.api=api;}
        static void ValidateId(string id){if(id==null||!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A(?:sm|so|nm)[0-9]+\z"))throw new ArgumentException("Invalid video ID.");}
        public async Task<VideoDetails> GetAsync(VideoInfo video,CancellationToken token=default(CancellationToken))
        {
            ValidateId(video.Id);
            var json=await api.SendAsync(HttpMethod.Get,"https://nvapi.nicovideo.jp/v1/videos?watchIds="+Uri.EscapeDataString(video.Id),null,null,token).ConfigureAwait(false);
            var details=ParseDetails(json,video.Id);
            details.OwnerId = (string)video.Data.SelectToken("owner.id") ?? (string)video.Data.SelectToken("channel.id") ?? details.OwnerId;
            details.OwnerIcon = CreatorService.Https((string)video.Data.SelectToken("owner.iconUrl") ?? (string)video.Data.SelectToken("channel.thumbnail.url")) ?? details.OwnerIcon;
            details.IsChannel = video.Data["channel"] != null && video.Data["channel"].Type != JTokenType.Null;
            string description=(string)video.Data.SelectToken("video.description");
            if(!string.IsNullOrEmpty(description))details.Description=PlainText(description);
            var tags=video.Data.SelectToken("tags.items") as JArray ?? video.Data.SelectToken("tag.items") as JArray;
            details.TagNames=tags==null?new List<string>():tags.Select(t=>(string)t["name"]).Where(t=>!string.IsNullOrEmpty(t)).Distinct().ToList();
            details.Tags=string.Join(" ・ ",details.TagNames);
            return details;
        }
        public async Task<IReadOnlyList<VideoSummary>> GetRelatedAsync(string id,CancellationToken token=default(CancellationToken))
        {
            ValidateId(id);
            var json=await api.SendAsync(HttpMethod.Get,"https://nvapi.nicovideo.jp/v1/recommend?recipeId=video_watch_recommendation&site=nicovideo&videoId="+Uri.EscapeDataString(id)+"&limit=10",null,null,token).ConfigureAwait(false);
            return ParseRelated(json,id);
        }
        public async Task<IReadOnlyList<VideoSummary>> GetRelatedAsync(VideoInfo video, CancellationToken token)
        {
            string channel = (string)video.Data.SelectToken("channel.id");
            if (channel != null && System.Text.RegularExpressions.Regex.IsMatch(channel, @"\A(?:ch)?[0-9]+\z"))
            {
                if (!channel.StartsWith("ch")) channel = "ch" + channel;
                var tags = video.Data.SelectToken("tag.items") as JArray ?? video.Data.SelectToken("tags.items") as JArray ?? new JArray();
                string names = string.Join(" ", tags.Select(t => (string)t["name"]).Where(t => !string.IsNullOrEmpty(t)).Take(30));
                try
                {
                    var json = await api.SendAsync(HttpMethod.Get, "https://nvapi.nicovideo.jp/v1/recommend?recipeId=video_channel_watch_recommendation&site=nicovideo&videoId=" + video.Id + "&channelId=" + channel + "&tags=" + Uri.EscapeDataString(names) + "&limit=10", null, null, token).ConfigureAwait(false);
                    return ParseRelated(json, video.Id);
                }
                catch (ApiException ex) when (ex.Status == 400 || ex.Status == 404) { System.Diagnostics.Debug.WriteLine("Channel recommendations unavailable: HTTP=" + ex.Status); }
            }
            return await GetRelatedAsync(video.Id, token).ConfigureAwait(false);
        }
        public static VideoDetails ParseDetails(JObject json,string id)
        {
            var items=json.SelectToken("data.items") as JArray;
            var video=items?.Select(i=>i["video"]).FirstOrDefault(v=>(string)v?["id"]==id);
            if(video==null)throw new FormatException("Requested video missing.");
            return new VideoDetails {Id=id,Title=(string)video["title"]??id,Owner=(string)video.SelectToken("owner.name")??"投稿者情報なし",
                OwnerId=(string)video.SelectToken("owner.id"),OwnerIcon=CreatorService.Https((string)video.SelectToken("owner.iconUrl")),IsChannel=(string)video.SelectToken("owner.type")=="channel",
                Views=(long?)video.SelectToken("count.view")??0,Comments=(long?)video.SelectToken("count.comment")??0,
                DurationSeconds=(int?)video["duration"]??0,RegisteredAt=(string)video["registeredAt"],Description=PlainText((string)video["shortDescription"]??""),Tags=""};
        }
        public static IReadOnlyList<VideoSummary> ParseRelated(JObject json,string currentId)
        {
            var source=json.SelectToken("data.items") as JArray;if(source==null)throw new FormatException("Missing recommendation items.");
            var items=new JArray();var ids=new HashSet<string>();
            foreach(var item in source)
            {
                var video=item["content"] as JObject;video=video?["essential"] as JObject??video;string id=(string)video?["id"];
                if(id==null||id==currentId||!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A(?:sm|so|nm)[0-9]+\z")||!ids.Add(id))continue;
                var card = (JObject)video.DeepClone();
                var thumbnail = card["thumbnail"] as JObject;
                string compatible = CreatorService.Https((string)thumbnail?["url"]);
                if (thumbnail != null && compatible != null) thumbnail["listingUrl"] = compatible;
                items.Add(card);if(items.Count==10)break;
            }
            return SearchService.Parse(new JObject{["data"]=new JObject{["items"]=items}}).Items;
        }
        public static string PlainText(string html)
        {
            if(string.IsNullOrEmpty(html))return "";
            string text=System.Text.RegularExpressions.Regex.Replace(html,@"<(script|style)\b[^>]*>[\s\S]*?</\1>","",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            text=System.Text.RegularExpressions.Regex.Replace(text,@"<br\s*/?>|</p\s*>","\n",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            text=WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(text,"<[^>]*>",""));
            return text.Length>20000?text.Substring(0,20000):text;
        }
    }
}

