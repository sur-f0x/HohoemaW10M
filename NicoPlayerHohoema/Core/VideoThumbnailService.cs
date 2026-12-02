using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class VideoThumbnailService
    {
        readonly NiconicoApiClient api;
        public VideoThumbnailService(NiconicoApiClient api) { this.api = api; }
        public async Task<IReadOnlyDictionary<string, string>> GetAsync(IEnumerable<string> ids, CancellationToken token = default(CancellationToken))
        {
            var requested = ids.Where(id => id != null &&
                System.Text.RegularExpressions.Regex.IsMatch(id, @"\A(?:sm|so|nm)[0-9]+\z")).Distinct().ToArray();
            var videos = await BoundedAsync.MapAsync<VideoSummary>(requested.Length, 3, async (index, ct) =>
            {
                string id = requested[index];
                try
                {
                    var response = await api.SendAsync(HttpMethod.Get,
                        "https://nvapi.nicovideo.jp/v1/videos?watchIds=" + Uri.EscapeDataString(id),
                        null, null, ct).ConfigureAwait(false);
                    foreach (var item in response.SelectToken("data.items") as JArray ?? new JArray())
                    {
                        var video = item["video"];
                        if ((string)video?["id"] != id) continue;
                        string thumbnail = (string)video?.SelectToken("thumbnail.url") ??
                            (string)video?.SelectToken("thumbnail.listingUrl") ?? (string)video?.SelectToken("thumbnail.player");
                        Uri uri;
                        if (Uri.TryCreate(thumbnail, UriKind.Absolute, out uri) && uri.Scheme == "https")
                            return new VideoSummary { Id = id, Thumbnail = uri.AbsoluteUri };
                    }
                }
                catch (ApiException ex)
                {
                    System.Diagnostics.Debug.WriteLine("History thumbnail unavailable: HTTP=" + ex.Status);
                }
                return null;
            }, token).ConfigureAwait(false);
            return videos.Where(video => video != null).ToDictionary(video => video.Id, video => video.Thumbnail);
        }
    }
}
