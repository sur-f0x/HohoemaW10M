using System;
using Newtonsoft.Json;
namespace NiconicoDiagnostics.Core
{
    public enum VideoQualityPreference { Lowest=0, UpTo480p=1, UpTo720p=2 }
    public sealed class PlaybackPreferences
    {
        public VideoQualityPreference Quality {get;set;}=VideoQualityPreference.Lowest;
        public bool CommentsEnabled {get;set;}=true;
        public bool ResumePlayback {get;set;}=true;
        public int CommentLimit {get;set;}=40;
        public bool RepeatVideo { get; set; }
        public bool AutoPlayNext { get; set; }
        public double PlaybackRate { get; set; } = 1;
        public double Volume { get; set; } = 1;
        public bool Muted { get; set; }
        public double CommentFontScale { get; set; } = 1;
        public double CommentOpacity { get; set; } = 1;
        public double CommentDuration { get; set; } = 8;
        public string CommentColor { get; set; } = "#FFFFFF";
        public bool NGCommentEnabled { get; set; }
        public string NGCommentPatterns { get; set; } = "";
        public bool GrassMower { get; set; }
        public double ForwardSeekSeconds { get; set; } = 30;
        public double BackSeekSeconds { get; set; } = 10;
        public void Normalize()
        {
            PlaybackRate = ValidRange(PlaybackRate, 0.5, 2, 1);
            Volume = ValidRange(Volume, 0, 1, 1);
            CommentFontScale = ValidRange(CommentFontScale, 0.1, 2, 1);
            CommentOpacity = ValidRange(CommentOpacity, 0, 1, 1);
            CommentDuration = ValidRange(CommentDuration, 1, 10, 8);
            ForwardSeekSeconds = ValidRange(ForwardSeekSeconds, 1, 300, 30);
            BackSeekSeconds = ValidRange(BackSeekSeconds, 1, 300, 10);
            if (CommentColor == null || !System.Text.RegularExpressions.Regex.IsMatch(CommentColor, "^#[0-9a-fA-F]{6}$")) CommentColor = "#FFFFFF";
            NGCommentPatterns = NGCommentPatterns ?? "";
            if(!Enum.IsDefined(typeof(VideoQualityPreference),Quality))Quality=VideoQualityPreference.Lowest;
            if(CommentLimit!=20&&CommentLimit!=40&&CommentLimit!=80&&CommentLimit!=120)CommentLimit=40;
        }
        static double ValidRange(double value, double minimum, double maximum, double fallback)
        {
            return double.IsNaN(value) || double.IsInfinity(value) || value < minimum || value > maximum ? fallback : value;
        }
        public static PlaybackPreferences Parse(string json)
        {
            var value=string.IsNullOrEmpty(json)?new PlaybackPreferences():JsonConvert.DeserializeObject<PlaybackPreferences>(json)??new PlaybackPreferences();
            value.Normalize();return value;
        }
    }
}

