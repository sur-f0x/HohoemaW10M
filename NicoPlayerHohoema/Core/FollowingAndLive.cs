using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class FollowingActivity
    {
        public string Id { get; set; }
        public string Kind { get; set; }
        public string ActorId { get; set; }
        public string ActorType { get; set; }
        public string Actor { get; set; }
        public string ActorIcon { get; set; }
        public string Message { get; set; }
        public bool IsLive { get; set; }
        public VideoSummary Video { get; set; }
    }
    public sealed class FollowingActivityPage
    {
        public List<FollowingActivity> Items { get; set; }
        public string NextCursor { get; set; }
    }
    public sealed class FollowingActivityService
    {
        readonly NiconicoApiClient api;
        public FollowingActivityService(NiconicoApiClient api) { this.api = api; }
        public async Task<FollowingActivityPage> GetAsync(string type = "publish", string cursor = null, string actorType = null, string actorId = null, CancellationToken token = default(CancellationToken))
        {
            if (!new[] { "publish", "video", "short_video", "live", "all" }.Contains(type)) throw new ArgumentException("Invalid activity type.");
            string actorPath = "";
            if (actorId != null) {
                if (!new[] { "users", "channels" }.Contains(actorType) || !Regex.IsMatch(actorId, @"\A(?:ch)?[0-9]+\z")) throw new ArgumentException("Invalid activity actor.");
                actorPath = actorType + "/" + Uri.EscapeDataString(actorId) + "/";
            }
            var json = await api.SendAsync(HttpMethod.Get, "https://api.feed.nicovideo.jp/v1/activities/followings/" + actorPath + type + "?context=my_timeline" + (cursor == null ? "" : "&cursor=" + Uri.EscapeDataString(cursor)), null, null, token).ConfigureAwait(false);
            return Parse(json);
        }
        public static FollowingActivityPage Parse(JObject json)
        {
            if ((string)json["code"] != "ok") throw new ApiException(403, (string)json["code"]);
            var source = json["activities"] as JArray;
            if (source == null) throw new FormatException("Missing following activities.");
            var result = new List<FollowingActivity>();
            foreach (var item in source.OfType<JObject>()) {
                var content = item["content"]; string type = (string)content?["type"], id = (string)content?["id"];
                bool live = type == "program";
                string normalized;
                if (live ? !LiveService.TryGetId(id, out normalized) : !VideoNavigation.TryGetId(id, out normalized)) continue;
                if (!live && type != "video" && type != "shortVideo") continue;
                result.Add(new FollowingActivity { Id = (string)item["id"], Kind = (string)item["kind"], IsLive = live,
                    ActorId = (string)item.SelectToken("actor.id"), ActorType = (string)item.SelectToken("actor.type"), Actor = (string)item.SelectToken("actor.name"), ActorIcon = (string)item.SelectToken("actor.iconUrl"), Message = (string)item.SelectToken("message.text"),
                    Video = new VideoSummary { Id = normalized, Title = (string)content["title"] ?? normalized, Thumbnail = (string)item["thumbnailUrl"], Owner = (string)item.SelectToken("actor.name") } });
            }
            return new FollowingActivityPage { Items = result, NextCursor = (string)json["nextCursor"] };
        }
    }
    public sealed class LiveSummary
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Thumbnail { get; set; }
        public string Owner { get; set; }
        public string Status { get; set; }
        public long Views { get; set; }
        public long Comments { get; set; }
    }
    public sealed class LiveSearchPage
    {
        public List<LiveSummary> Items { get; set; }
        public bool HasNext { get; set; }
        public long Total { get; set; }
    }
    public sealed class LiveWatchInfo
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Owner { get; set; }
        public string Thumbnail { get; set; }
        public string Status { get; set; }
        public Uri Socket { get; set; }
        public string ProviderType { get; set; }
        public bool Rejected { get; set; }
    }
    public sealed class LiveDeliveryCookie
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public string Domain { get; set; }
        public string Path { get; set; }
        public static IReadOnlyList<LiveDeliveryCookie> Parse(JObject message)
        {
            var result=new List<LiveDeliveryCookie>();
            var cookies=message.SelectToken("data.cookies") as JArray;
            if(cookies==null)return result;
            if(cookies.Count>64)throw new FormatException("Too many live delivery cookies.");
            foreach(var item in cookies){
                string name=(string)item["name"], value=(string)item["value"], domain=(string)item["domain"],path=(string)item["path"]??"/";
                if(!new[]{"session","CloudFront-Policy","CloudFront-Signature","CloudFront-Key-Pair-Id"}.Contains(name))continue;
                domain=domain?.TrimStart('.').ToLowerInvariant();
                if(domain==null||!(domain=="nicovideo.jp"||domain.EndsWith(".nicovideo.jp",StringComparison.Ordinal))||value==null||value.Length>16384||value.IndexOfAny(new[]{'\r','\n',';'})>=0||!path.StartsWith("/",StringComparison.Ordinal)||path.Length>2048||path.IndexOfAny(new[]{'\r','\n',';'})>=0)throw new FormatException("Invalid live delivery cookie.");
                result.Add(new LiveDeliveryCookie{Name=name,Value=value,Domain=domain,Path=path});
            }
            return result;
        }
    }
    public sealed class LiveService
    {
        readonly NiconicoApiClient api;
        public LiveService(NiconicoApiClient api) { this.api = api; }
        public static bool TryGetId(string value, out string id)
        {
            id = null; if (value == null || value.Length > 4096) return false;
            value = value.Trim();
            if (Regex.IsMatch(value, @"\Alv[0-9]+\z")) { id = value; return true; }
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length > 0 || (uri.Host != "live.nicovideo.jp" && uri.Host != "live2.nicovideo.jp" && uri.Host != "nico.ms")) return false;
            var match = Regex.Match(uri.AbsolutePath, @"\A/(?:watch/)?(lv[0-9]+)/?\z");
            if (!match.Success) return false; id = match.Groups[1].Value; return true;
        }
        public async Task<LiveSearchPage> SearchAsync(string keyword, int page = 1, string status = "onAir", string sort = "recentAsc", string provider = "community", CancellationToken token = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(keyword) || page < 1) throw new ArgumentException("Invalid live search.");
            if (!new[] { "onAir", "released", "ended" }.Contains(status) || !Sorts.Contains(sort) || !new[] { "community", "channel", "official" }.Contains(provider)) throw new ArgumentException("Invalid live search option.");
            var json = await api.SendAsync(HttpMethod.Get, "https://api.live2.nicovideo.jp/api/v1/search/program/list?keyword=" + Uri.EscapeDataString(keyword.Trim()) + "&page=" + page + "&status=" + status + "&sort=" + sort + "&providerType=" + provider, null, null, token).ConfigureAwait(false);
            return ParseSearch(json, page);
        }
        public static readonly string[] Sorts = { "recentAsc", "recentDesc", "popular", "timeshiftReservationsDesc", "timeshiftReservationsAsc", "viewersDesc", "viewersAsc", "commentsDesc", "commentsAsc", "userLevelDesc", "userLevelAsc", "communityCreatedDesc", "communityCreatedAsc" };
        public static LiveSearchPage ParseSearch(JObject json, int page)
        {
            var source = json["data"] as JArray;
            if (source == null) throw new FormatException("Missing live search results.");
            var items = new List<LiveSummary>();
            foreach (var item in source) {
                string id; if (!TryGetId((string)item["programId"], out id)) continue;
                items.Add(new LiveSummary { Id = id, Title = (string)item.SelectToken("program.title") ?? id, Owner = (string)item.SelectToken("programProvider.name") ?? (string)item.SelectToken("socialGroup.name"), Thumbnail = (string)item.SelectToken("thumbnail.large") ?? (string)item.SelectToken("thumbnail.small"), Status = (string)item.SelectToken("program.schedule.status"), Views = (long?)item.SelectToken("statistics.viewers") ?? 0, Comments = (long?)item.SelectToken("statistics.comments") ?? 0 });
            }
            long total = (long?)json.SelectToken("meta.totalCount") ?? 0;
            return new LiveSearchPage { Items = items, Total = total, HasNext = source.Count > 0 && page * 50L < total };
        }
        public async Task<LiveWatchInfo> WatchAsync(string id, CancellationToken token = default(CancellationToken))
        {
            string normalized; if (!TryGetId(id, out normalized)) throw new ArgumentException("Invalid live ID.");
            var html = await api.GetTextAsync(new Uri("https://live.nicovideo.jp/watch/" + normalized), token).ConfigureAwait(false);
            return ParseWatch(html, normalized);
        }
        public static LiveWatchInfo ParseWatch(string html, string id)
        {
            var tag = Regex.Match(html, @"<[^>]+\bid\s*=\s*['" + "\"" + @"]embedded-data['" + "\"" + @"][^>]*>", RegexOptions.IgnoreCase);
            var attribute = Regex.Match(tag.Value, @"\bdata-props\s*=\s*(['" + "\"" + @"])(.*?)\1", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (!attribute.Success) throw new FormatException("Live embedded data missing.");
            var json = JObject.Parse(WebUtility.HtmlDecode(attribute.Groups[2].Value));
            Uri socket; var raw = (string)json.SelectToken("site.relive.webSocketUrl");
            if (!Uri.TryCreate(raw, UriKind.Absolute, out socket) || socket.Scheme != "wss" || !socket.IsDefaultPort || socket.UserInfo.Length > 0 || !(socket.Host.EndsWith(".nicovideo.jp", StringComparison.OrdinalIgnoreCase))) socket = null;
            return new LiveWatchInfo { Id = id, Title = (string)json.SelectToken("program.title") ?? id, Description = (string)json.SelectToken("program.description") ?? "", Owner = (string)json.SelectToken("program.supplier.name") ?? (string)json.SelectToken("socialGroup.name"), Thumbnail = (string)json.SelectToken("program.thumbnail.small"), Status = (string)json.SelectToken("program.status"), ProviderType = (string)json.SelectToken("program.providerType"), Socket = socket, Rejected = (json.SelectToken("userProgramWatch.rejectedReasons") as JArray)?.Count > 0 };
        }
        public static JObject StartMessage() => new JObject { ["type"] = "startWatching", ["data"] = new JObject { ["stream"] = new JObject { ["quality"] = "abr", ["protocol"] = "hls", ["latency"] = "high", ["chasePlay"] = false }, ["room"] = new JObject { ["protocol"] = "webSocket", ["commentable"] = false }, ["reconnect"] = false } };
    }
}
