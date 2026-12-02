using System;
using System.ComponentModel;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json;
using Windows.Storage;
namespace NicoPlayerHohoema.Modern
{
    public sealed class SettingsViewModel:INotifyPropertyChanged
    {
        const string StorageKey="PlaybackPreferences.v1";
        readonly PlaybackPreferences value;
        public SettingsViewModel()
        {
            try{value=PlaybackPreferences.Parse(ApplicationData.Current.LocalSettings.Values[StorageKey] as string);}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Settings load failed: "+ex.GetType().Name);value=new PlaybackPreferences();}
        }
        string status="変更は自動保存されます。";
        public string Status {get=>status;private set{status=value;Changed(nameof(Status));}}
        public int QualityIndex
        {
            get=>(int)value.Quality;
            set{if(value<0||value>2||value==QualityIndex)return;this.value.Quality=(VideoQualityPreference)value;Save(nameof(QualityIndex));}
        }
        public VideoQualityPreference Quality=>value.Quality;
        public bool CommentsEnabled {get=>value.CommentsEnabled;set{if(this.value.CommentsEnabled==value)return;this.value.CommentsEnabled=value;Save(nameof(CommentsEnabled));}}
        public bool ResumePlayback {get=>value.ResumePlayback;set{if(this.value.ResumePlayback==value)return;this.value.ResumePlayback=value;Save(nameof(ResumePlayback));}}
        public int DensityIndex
        {
            get=>value.CommentLimit==20?0:value.CommentLimit==80?2:value.CommentLimit==120?3:1;
            set{if(value<0||value>3||value==DensityIndex)return;this.value.CommentLimit=value==0?20:value==2?80:value==3?120:40;Save(nameof(DensityIndex));}
        }
        public int CommentLimit=>value.CommentLimit;
        public bool RepeatVideo
        {
            get => value.RepeatVideo;
            set { if (this.value.RepeatVideo == value) return; this.value.RepeatVideo = value; this.value.Normalize(); Save(nameof(RepeatVideo)); }
        }
        public bool AutoPlayNext
        {
            get => value.AutoPlayNext;
            set { if (this.value.AutoPlayNext == value) return; this.value.AutoPlayNext = value; this.value.Normalize(); Save(nameof(AutoPlayNext)); }
        }
        public double PlaybackRate
        {
            get => value.PlaybackRate;
            set { if (this.value.PlaybackRate == value) return; this.value.PlaybackRate = value; this.value.Normalize(); Save(nameof(PlaybackRate)); }
        }
        public double Volume
        {
            get => value.Volume;
            set { if (this.value.Volume == value) return; this.value.Volume = value; this.value.Normalize(); Save(nameof(Volume)); }
        }
        public bool Muted
        {
            get => value.Muted;
            set { if (this.value.Muted == value) return; this.value.Muted = value; this.value.Normalize(); Save(nameof(Muted)); }
        }
        public double CommentFontScale
        {
            get => value.CommentFontScale;
            set { if (this.value.CommentFontScale == value) return; this.value.CommentFontScale = value; this.value.Normalize(); Save(nameof(CommentFontScale)); }
        }
        public double CommentOpacity
        {
            get => value.CommentOpacity;
            set { if (this.value.CommentOpacity == value) return; this.value.CommentOpacity = value; this.value.Normalize(); Save(nameof(CommentOpacity)); }
        }
        public double CommentDuration
        {
            get => value.CommentDuration;
            set { if (this.value.CommentDuration == value) return; this.value.CommentDuration = value; this.value.Normalize(); Save(nameof(CommentDuration)); }
        }
        public string CommentColor
        {
            get => value.CommentColor;
            set { if (this.value.CommentColor == value) return; this.value.CommentColor = value; this.value.Normalize(); Save(nameof(CommentColor)); }
        }
        public bool NGCommentEnabled
        {
            get => value.NGCommentEnabled;
            set { if (this.value.NGCommentEnabled == value) return; this.value.NGCommentEnabled = value; this.value.Normalize(); Save(nameof(NGCommentEnabled)); }
        }
        public string NGCommentPatterns
        {
            get => value.NGCommentPatterns;
            set { if (this.value.NGCommentPatterns == value) return; this.value.NGCommentPatterns = value; this.value.Normalize(); Save(nameof(NGCommentPatterns)); }
        }
        public bool GrassMower
        {
            get => value.GrassMower;
            set { if (this.value.GrassMower == value) return; this.value.GrassMower = value; this.value.Normalize(); Save(nameof(GrassMower)); }
        }
        public double ForwardSeekSeconds
        {
            get => value.ForwardSeekSeconds;
            set { if (this.value.ForwardSeekSeconds == value) return; this.value.ForwardSeekSeconds = value; this.value.Normalize(); Save(nameof(ForwardSeekSeconds)); }
        }
        public double BackSeekSeconds
        {
            get => value.BackSeekSeconds;
            set { if (this.value.BackSeekSeconds == value) return; this.value.BackSeekSeconds = value; this.value.Normalize(); Save(nameof(BackSeekSeconds)); }
        }
        public event PropertyChangedEventHandler PropertyChanged;
        void Changed(string name)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
        void Save(string name)
        {
            try{ApplicationData.Current.LocalSettings.Values[StorageKey]=JsonConvert.SerializeObject(value);Status="保存しました。";}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Settings save failed: "+ex.GetType().Name);Status="保存できませんでした。現在のアプリには反映されています。";}
            Changed(name);
        }
    }
}


