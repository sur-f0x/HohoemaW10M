using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class VideoRelatedContents
    {
        public VideoSummary NextPart { get; set; }
        public VideoSummary JumpVideo { get; set; }
        public List<VideoSummary> DescriptionVideos { get; set; } = new List<VideoSummary>();
    }
    // Backport: Hohoema develop RelatedVideoContentsAggregator, related pane VM,
    // StringHelper.CalculateSimilarity and VideoCommentPlayer's owner @ジャンプ.
    public sealed class VideoRelatedService
    {
        readonly NiconicoApiClient api;
        public VideoRelatedService(NiconicoApiClient api) { this.api = api; }
        public static bool IsJumpScript(VideoComment comment) => comment.IsOwner && Regex.IsMatch(comment.Body ?? "", @"\A[@＠/]ジャンプ[\s　]");
        public static string JumpId(IEnumerable<VideoComment> comments, string currentId)
        {
            foreach (var comment in comments.Where(c => c.IsOwner).OrderBy(c => c.PositionMilliseconds))
            {
                var match = Regex.Match(comment.Body ?? "", @"\A[@＠/]ジャンプ[\s　]+((?:sm|so|nm)[0-9]+)(?:[\s　]|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (match.Success && !string.Equals(match.Groups[1].Value, currentId, StringComparison.OrdinalIgnoreCase)) return match.Groups[1].Value.ToLowerInvariant();
            }
            return null;
        }
        public static VideoSummary Summary(JToken value)
        {
            if (!(value is JObject)) return null;
            value = value["essential"] ?? value;
            string id = (string)value["id"];
            if (id == null || !Regex.IsMatch(id, @"\A(?:sm|so|nm)[0-9]+\z")) return null;
            return new VideoSummary { Id = id, Title = (string)value["title"] ?? id,
                Thumbnail = CreatorService.Https((string)value.SelectToken("thumbnail.url") ?? (string)value.SelectToken("thumbnail.listingUrl")),
                Owner = (string)value.SelectToken("owner.name"), Views = (long?)value.SelectToken("count.view") ?? 0, Comments = (long?)value.SelectToken("count.comment") ?? 0 };
        }
        public async Task<VideoSummary> GetSummaryAsync(string id, CancellationToken token)
        {
            OfflineVideo.ValidateId(id);
            var json = await api.SendAsync(HttpMethod.Get, "https://nvapi.nicovideo.jp/v1/videos?watchIds=" + Uri.EscapeDataString(id), null, null, token).ConfigureAwait(false);
            var value = (json.SelectToken("data.items") as JArray)?.Select(i => i["video"]).FirstOrDefault(v => (string)v?["id"] == id);
            return Summary(value);
        }
        public static string[] DescriptionIds(string description, string currentId) => Regex.Matches(description ?? "", @"https?://[a-z]+\.nicovideo\.jp/watch/((?:sm|so|nm)[0-9]+)", RegexOptions.IgnoreCase)
            .Cast<Match>().Select(m => m.Groups[1].Value.ToLowerInvariant()).Where(id => id != currentId).Distinct().Take(12).ToArray();
        public static double Similarity(string source, string target)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(target)) return 0;
            // Same Levenshtein score as upstream; rolling rows avoid a 2D allocation.
            source = source.Substring(0, Math.Min(source.Length, 512)); target = target.Substring(0, Math.Min(target.Length, 512));
            var previous = Enumerable.Range(0, target.Length + 1).ToArray(); var current = new int[target.Length + 1];
            for (int i = 1; i <= source.Length; i++)
            {
                current[0] = i;
                for (int j = 1; j <= target.Length; j++) current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + (source[i - 1] == target[j - 1] ? 0 : 1));
                var row = previous; previous = current; current = row;
            }
            return 1.0 - previous[target.Length] / (double)Math.Max(source.Length, target.Length);
        }
        public static VideoSummary DescriptionNext(string title, string registeredAt, IEnumerable<Tuple<VideoSummary, string>> candidates)
        {
            DateTimeOffset current;
            if (!DateTimeOffset.TryParse(registeredAt, out current)) return null;
            return candidates.Where(c => Similarity(title, c.Item1.Title) > 0.7)
                .Select(c => new { Video = c.Item1, Date = DateTimeOffset.TryParse(c.Item2, out var date) ? date : DateTimeOffset.MinValue })
                .Where(c => c.Date > current).OrderBy(c => c.Date).LastOrDefault()?.Video;
        }
        public async Task<VideoRelatedContents> GetAsync(VideoInfo video, CancellationToken token)
        {
            var result = new VideoRelatedContents { NextPart = Summary(video.Data.SelectToken("series.video.next")) };
            if (result.NextPart?.Id == video.Id) result.NextPart = null;
            var ids = DescriptionIds((string)video.Data.SelectToken("video.description"), video.Id);
            var candidates = await BoundedAsync.MapAsync<Tuple<VideoSummary, string>>(ids.Length, 3, async (i, ct) => {
                try
                {
                    var json = await api.SendAsync(HttpMethod.Get, "https://nvapi.nicovideo.jp/v1/videos?watchIds=" + ids[i], null, null, ct).ConfigureAwait(false);
                    var value = (json.SelectToken("data.items") as JArray)?.Select(item => item["video"]).FirstOrDefault(v => (string)v?["id"] == ids[i]);
                    var card = Summary(value); return card == null ? null : Tuple.Create(card, (string)value["registeredAt"]);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Description video unavailable: " + ex.GetType().Name); return null; }
            }, token).ConfigureAwait(false);
            var valid = candidates.Where(c => c != null).ToList();
            result.NextPart = result.NextPart ?? DescriptionNext(video.Title, (string)video.Data.SelectToken("video.registeredAt"), valid);
            result.DescriptionVideos = valid.Select(c => c.Item1).Where(c => c.Id != result.NextPart?.Id).ToList();
            return result;
        }
    }
}
