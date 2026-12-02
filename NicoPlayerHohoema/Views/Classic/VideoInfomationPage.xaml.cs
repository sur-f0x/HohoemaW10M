using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;
using NicoPlayerHohoema.Modern;
using NiconicoDiagnostics.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicVideoTag { public string Tag { get; set; } }
    public sealed class ClassicExternalCommands
    {
        public ICommand OpenLinkCommand { get; set; }
        public ICommand CopyToClipboardCommand { get; set; }
        public ICommand CopyToClipboardWithShareTextCommand { get; set; }
        public ICommand OpenShareUICommand { get; set; }
    }
    public sealed class ClassicCacheCommands
    {
        public ICommand AddCacheRequestCommand { get; set; }
    }
    public sealed class ClassicVideoInfoState : INotifyPropertyChanged
    {
        readonly WatchViewModel watch;
        VideoInfo video;
        public string VideoId => video?.Id ?? "";
        public string VideoTitle => watch.Title;
        public string ThumbnailUrl => video?.Thumbnail;
        public long ViewCount => watch.Details?.Views ?? video?.Views ?? 0;
        public long CommentCount => watch.Details?.Comments ?? 0;
        public long? MylistCount => null;
        public int VideoLength => watch.Details?.DurationSeconds ?? 0;
        public string SubmitDate => watch.Details?.RegisteredAt ?? "";
        public string ProviderName => watch.Details?.Owner ?? video?.Owner ?? "";
        public string OwnerIconUrl => Creator?.OwnerIcon;
        VideoDetails Creator => watch.Details ?? (video == null ? null : new VideoDetails {
            Owner = video.Owner, OwnerId = (string)video.Data.SelectToken("owner.id") ?? (string)video.Data.SelectToken("channel.id"),
            OwnerIcon = (string)video.Data.SelectToken("owner.iconUrl") ?? (string)video.Data.SelectToken("channel.thumbnail.url"),
            IsChannel = video.Data["channel"] != null && video.Data["channel"].Type != Newtonsoft.Json.Linq.JTokenType.Null });
        public Func<VideoDetails, bool, Task> OpenCreator { get; set; }
        public string Description => watch.Description;
        public bool IsSelfZoningContent => false;
        public bool CanDownload => video != null;
        public ClassicCacheCommands VideoCacheManager { get; } = new ClassicCacheCommands();
        public ICommand AddMylistCommand { get; }
        public ClassicNotifyValue<bool> NowLoading { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsLoadFailed { get; } = new ClassicNotifyValue<bool>();
        public ObservableCollection<ClassicVideoTag> Tags { get; } = new ObservableCollection<ClassicVideoTag>();
        public ObservableCollection<ClassicVideoItem> RelatedVideos { get; } = new ObservableCollection<ClassicVideoItem>();
        public object[] VideoDescriptionHyperlinkItems { get; } = new object[0];
        public ClassicPageCommands PageManager { get; } = new ClassicPageCommands();
        public ClassicPlaylistCommands HohoemaPlaylist { get; } = new ClassicPlaylistCommands();
        public ClassicExternalCommands ExternalAccessService { get; } = new ClassicExternalCommands();
        public event PropertyChangedEventHandler PropertyChanged;
        public ClassicVideoInfoState(WatchViewModel watch, Func<string, Task> play, Func<string, Task> search, Func<VideoSummary, Task<bool>> save)
        {
            this.watch = watch;
            AddMylistCommand = new ClassicCommand(async _ => { if (video != null) await AccountMylistActions.SelectAndAddAsync(new VideoSummary { Id = video.Id, Title = video.Title, Thumbnail = video.Thumbnail }); });
            VideoCacheManager.AddCacheRequestCommand = new ClassicCommand(_ => OfflineCacheService.Current.SaveAsync(VideoId));
            PageManager.OpenContentOwnerPageCommand = new ClassicCommand(async _ => { var creator = Creator; if (creator != null && OpenCreator != null) await OpenCreator(creator, false); });
            PageManager.OpenVideoListPageCommand = new ClassicCommand(async _ => { var creator = Creator; if (creator != null && OpenCreator != null) await OpenCreator(creator, true); });
            watch.PropertyChanged += (s, e) => Changed();
            watch.TagItems.CollectionChanged += (s, e) => { Tags.Clear(); foreach (var tag in watch.TagItems) Tags.Add(new ClassicVideoTag { Tag = tag }); };
            watch.Related.CollectionChanged += (s, e) =>
            {
                RelatedVideos.Clear(); foreach (var summary in watch.Related)
                {
                    var item = new ClassicVideoItem { Video = summary, PlayCommand = new ClassicCommand(_ => play(summary.Id)), SaveCommand = new ClassicCommand(async _ => { if (save != null) await save(summary); }) };
                    RelatedVideos.Add(item);
                }
            };
            PageManager.OpenPageCommand = new ClassicCommand(async value => { var tag = value as ClassicVideoTag; if (tag != null) await search(tag.Tag); });
            HohoemaPlaylist.PlayCommand = new ClassicCommand(async value => { var item = value as ClassicVideoItem; string id = item?.Video.Id ?? VideoId; if (!string.IsNullOrEmpty(id)) await play(id); });
            ExternalAccessService.OpenLinkCommand = new ClassicCommand(async _ => { if (video != null) await NicoPlayerHohoema.Modern.OfficialWebsite.OpenAsync(new Uri("https://www.nicovideo.jp/watch/" + VideoId)); });
            ExternalAccessService.CopyToClipboardCommand = new ClassicCommand(value => { Copy(value is string ? (string)value : "https://www.nicovideo.jp/watch/" + VideoId); return Task.CompletedTask; });
            ExternalAccessService.CopyToClipboardWithShareTextCommand = new ClassicCommand(_ => { Copy(VideoTitle + " https://www.nicovideo.jp/watch/" + VideoId); return Task.CompletedTask; });
        }
        public void SetVideo(VideoInfo value) { video = value; Changed(); }
        void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        static void Copy(string text) { var data = new Windows.ApplicationModel.DataTransfer.DataPackage(); data.SetText(text); Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data); }
    }
    public sealed partial class VideoInfomationPage : Page
    {
        public ClassicVideoInfoState Model { get; private set; }
        public VideoInfomationPage() { InitializeComponent(); Loaded += (s, e) => DisableMissingActions(this); }
        public void Configure(WatchViewModel watch, Func<string, Task> play, Func<string, Task> search, Func<VideoSummary, Task<bool>> save)
        { Model = new ClassicVideoInfoState(watch, play, search, save); DataContext = Model; }
        static void DisableMissingActions(DependencyObject root)
        {
            var button = root as ButtonBase;
            if (button?.GetBindingExpression(ButtonBase.CommandProperty) != null && button.Command == null) button.IsEnabled = false;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) DisableMissingActions(VisualTreeHelper.GetChild(root, i));
        }
    }
}
