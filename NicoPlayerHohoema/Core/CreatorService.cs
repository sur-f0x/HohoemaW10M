using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class CreatorProfile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Icon { get; set; }
        public string Description { get; set; }
        public long Followers { get; set; }
    }
    public sealed class CreatorService
    {
        readonly NiconicoApiClient api;
        public CreatorService(NiconicoApiClient api) { this.api = api; }
        static void Validate(string id)
        { if (id == null || !System.Text.RegularExpressions.Regex.IsMatch(id, @"\A[0-9]+\z")) throw new ArgumentException("Invalid creator ID."); }
        public async Task<CreatorProfile> GetAsync(string id, CancellationToken token)
        {
            Validate(id);
            var json = await api.SendAsync(HttpMethod.Get, "https://nvapi.nicovideo.jp/v1/users/" + id, null, null, token).ConfigureAwait(false);
            var user = json.SelectToken("data.user");
            if ((string)user?["id"] != id) throw new FormatException("Requested creator missing.");
            return new CreatorProfile { Id = id, Name = (string)user["nickname"] ?? id,
                Icon = Https((string)user.SelectToken("icons.large") ?? (string)user.SelectToken("icons.small")),
                Description = VideoDetailsService.PlainText((string)user["description"]), Followers = (long?)user["followerCount"] ?? 0 };
        }
        internal static string Https(string value)
        { Uri uri; return Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.Scheme == "https" ? uri.AbsoluteUri : null; }
        public async Task<VideoSearchPage> GetVideosAsync(string id, int page, CancellationToken token)
        {
            Validate(id); if (page < 1 || page > 10000) throw new ArgumentOutOfRangeException(nameof(page));
            var json = await api.SendAsync(HttpMethod.Get, "https://nvapi.nicovideo.jp/v2/users/" + id + "/videos?sortKey=registeredAt&sortOrder=desc&pageSize=25&page=" + page, null, null, token).ConfigureAwait(false);
            return ParseVideos(json, page);
        }
        public static VideoSearchPage ParseVideos(JObject json, int page)
        {
            var source = json.SelectToken("data.items") as JArray;
            if (source == null) throw new FormatException("Missing creator videos.");
            var items = new JArray(source.Select(v => v["essential"] ?? v["video"] ?? v).Where(v => System.Text.RegularExpressions.Regex.IsMatch((string)v["id"] ?? "", @"\A(?:sm|so|nm)[0-9]+\z")).Select(v => v.DeepClone()));
            var result = SearchService.Parse(new JObject { ["data"] = new JObject { ["items"] = items } });
            result.TotalCount = (long?)json.SelectToken("data.totalCount") ?? items.Count;
            result.HasNext = page * 25L < result.TotalCount;
            foreach (var video in result.Items)
            {
                var original = source.Select(v => v["essential"] ?? v["video"] ?? v).First(v => (string)v["id"] == video.Id);
                video.Thumbnail = Https((string)original.SelectToken("thumbnail.url")) ?? video.Thumbnail;
            }
            return result;
        }
    }
}
