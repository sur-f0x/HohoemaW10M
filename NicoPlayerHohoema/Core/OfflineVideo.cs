using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    // Public metadata only: never persist watch responses, signed URLs or keys.
    public sealed class OfflineVideo
    {
        public VideoSummary Video { get; set; }
        public VideoDetails Details { get; set; }
        public string PublicThumbnail { get; set; }
        public VideoQualityPreference? Quality { get; set; }
        public List<VideoComment> Comments { get; set; } = new List<VideoComment>();
        public List<VideoSummary> Related { get; set; } = new List<VideoSummary>();
        public VideoRelatedContents Navigation { get; set; }
        public DateTimeOffset SavedAt { get; set; }
        public long Bytes { get; set; }
        public static string ValidateId(string id)
        {
            if (id == null || !Regex.IsMatch(id, @"\A(?:sm|so|nm)[0-9]+\z")) throw new ArgumentException("Invalid video ID.");
            return id;
        }
        public VideoInfo ToVideoInfo()
        {
            ValidateId(Video?.Id);
            var data = new JObject {
                ["video"] = new JObject { ["id"] = Video.Id, ["title"] = Video.Title,
                    ["count"] = new JObject { ["view"] = Video.Views },
                    ["thumbnail"] = new JObject { ["url"] = PublicThumbnail ?? Video.Thumbnail } },
                [Details?.IsChannel == true ? "channel" : "owner"] = new JObject {
                    ["id"] = Details?.OwnerId, ["nickname"] = Details?.Owner, ["name"] = Details?.Owner,
                    ["iconUrl"] = Details?.OwnerIcon }
            };
            return new VideoInfo(data);
        }
    }
}
