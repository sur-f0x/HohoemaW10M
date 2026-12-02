using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class AccountMylist
    {
        public long Id { get; set; }
        public string Label { get; set; }
        public string Description { get; set; }
        public bool IsPublic { get; set; }
        public bool IsWatchLater { get; set; }
        public string SortKey { get; set; } = "addedAt";
        public string SortOrder { get; set; } = "desc";
        public int Count { get; set; }
        public string ThumnailUrl { get; set; }
        public string Origin => "LoginUser";
    }
    public sealed class AccountMylistItems
    {
        public VideoSearchPage Videos { get; set; }
        public Dictionary<string, long> ItemIds { get; set; } = new Dictionary<string, long>();
    }
    public sealed class AccountMylistService
    {
        readonly NiconicoApiClient api;
        const string Url = "https://nvapi.nicovideo.jp/v1/users/me/mylists";
        const string WatchLaterUrl = "https://nvapi.nicovideo.jp/v1/users/me/watch-later";
        public static readonly string[] SortKeys = { "addedAt", "registeredAt", "title", "viewCount", "lastCommentTime", "commentCount", "mylistCount", "duration", "mylistComment" };
        public AccountMylistService(NiconicoApiClient api) { this.api = api; }
        static string Endpoint(AccountMylist list)
        {
            if (list == null || (!list.IsWatchLater && list.Id <= 0)) throw new ArgumentException("Invalid mylist.");
            return list.IsWatchLater ? WatchLaterUrl : Url + "/" + list.Id;
        }
        public async Task<List<AccountMylist>> ListAsync(CancellationToken token)
        {
            var json = await api.SendAccountFormAsync(HttpMethod.Get, Url + "?sampleItemCount=1", null, token).ConfigureAwait(false);
            var lists = json.SelectToken("data.mylists") as JArray ?? throw new FormatException("Missing mylists.");
            return lists.Where(list => (long?)list["id"] > 0).Select(list => new AccountMylist {
                Id = (long)list["id"], Label = (string)list["name"], Count = (int?)list["itemsCount"] ?? 0,
                Description = (string)list["description"] ?? "", IsPublic = (bool?)list["isPublic"] ?? false,
                SortKey = (string)list["defaultSortKey"] ?? "addedAt", SortOrder = (string)list["defaultSortOrder"] ?? "desc",
                ThumnailUrl = CreatorService.Https((string)list.SelectToken("sampleItems[0].video.thumbnail.url") ?? (string)list.SelectToken("sampleItems[0].video.thumbnail.listingUrl"))
            }).ToList();
        }
        public async Task<AccountMylistItems> ItemsAsync(AccountMylist list, int page, CancellationToken token)
        {
            if (page <= 0) throw new ArgumentOutOfRangeException(nameof(page));
            string sort = SortKeys.Contains(list.SortKey) ? list.SortKey : "addedAt";
            string order = list.SortOrder == "asc" ? "asc" : "desc";
            var json = await api.SendAccountFormAsync(HttpMethod.Get, Endpoint(list) + "?pageSize=25&page=" + page + "&sortKey=" + sort + "&sortOrder=" + order, null, token).ConfigureAwait(false);
            return ParseItems(json, list.IsWatchLater);
        }
        public static AccountMylistItems ParseItems(JObject json, bool watchLater)
        {
            var list = json.SelectToken(watchLater ? "data.watchLater" : "data.mylist") as JObject ?? throw new FormatException("Missing mylist.");
            var source = list["items"] as JArray ?? throw new FormatException("Missing items.");
            var items = new JArray(); var ids = new Dictionary<string, long>();
            foreach (var item in source)
            {
                string status = (string)item["status"];
                if (status != null && status != "public") continue;
                var video = item["video"] as JObject;
                video = video?["essential"] as JObject ?? video;
                var card = VideoRelatedService.Summary(video); if (card == null) continue;
                if (items.Any(v => (string)v["id"] == card.Id)) continue;
                var safe = (JObject)video.DeepClone();
                if (safe["thumbnail"] is JObject thumbnail && card.Thumbnail != null) thumbnail["listingUrl"] = card.Thumbnail;
                items.Add(safe);
                long? itemId = (long?)item["itemId"]; if (itemId > 0) ids[card.Id] = itemId.Value;
            }
            var page = SearchService.Parse(new JObject { ["data"] = new JObject { ["items"] = items, ["hasNext"] = (bool?)list["hasNext"] ?? false,
                ["totalCount"] = (long?)list[watchLater ? "totalCount" : "totalItemCount"] ?? (long?)list["itemsCount"] ?? items.Count } });
            return new AccountMylistItems { Videos = page, ItemIds = ids };
        }
        public async Task<VideoSearchPage> VideosAsync(long id, int page, CancellationToken token) => (await ItemsAsync(new AccountMylist { Id = id }, page, token).ConfigureAwait(false)).Videos;
        static Dictionary<string,string> Fields(AccountMylist list)
        {
            if (string.IsNullOrWhiteSpace(list.Label) || list.Label.Length > 100) throw new ArgumentException("マイリスト名は1～100文字で入力してください。");
            return new Dictionary<string,string> { ["name"] = list.Label.Trim(), ["description"] = list.Description ?? "", ["isPublic"] = list.IsPublic ? "true" : "false",
                ["defaultSortKey"] = SortKeys.Contains(list.SortKey) ? list.SortKey : "addedAt", ["defaultSortOrder"] = list.SortOrder == "asc" ? "asc" : "desc" };
        }
        public Task<JObject> CreateAsync(AccountMylist list, CancellationToken token) => api.SendAccountFormAsync(HttpMethod.Post, Url, Fields(list), token);
        public Task<JObject> EditAsync(AccountMylist list, CancellationToken token)
        {
            if (list.IsWatchLater) throw new ArgumentException("Cannot edit watch later.");
            return api.SendAccountFormAsync(HttpMethod.Put, Endpoint(list), Fields(list), token);
        }
        public Task<JObject> DeleteAsync(AccountMylist list, CancellationToken token)
        {
            if (list.IsWatchLater) throw new ArgumentException("Cannot delete watch later.");
            return api.SendAccountFormAsync(HttpMethod.Delete, Endpoint(list), null, token);
        }
        public async Task<bool> AddAsync(AccountMylist list, string videoId, CancellationToken token)
        {
            OfflineVideo.ValidateId(videoId);
            try
            {
                if (list.IsWatchLater) await api.SendAccountFormAsync(HttpMethod.Post, Endpoint(list), new Dictionary<string,string> { ["watchId"] = videoId, ["memo"] = "" }, token).ConfigureAwait(false);
                else await api.SendAccountFormAsync(HttpMethod.Post, Endpoint(list) + "/items?itemId=" + videoId + "&description=", null, token).ConfigureAwait(false);
                return true;
            }
            catch (ApiException ex) when (ex.Status == 409) { return false; }
        }
        public Task<JObject> RemoveItemAsync(AccountMylist list, long itemId, CancellationToken token)
        {
            if (itemId <= 0) throw new ArgumentOutOfRangeException(nameof(itemId));
            return api.SendAccountFormAsync(HttpMethod.Delete, Endpoint(list) + (list.IsWatchLater ? "" : "/items") + "?itemIds=" + itemId, null, token);
        }
    }
}
