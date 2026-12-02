using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using NicoPlayerHohoema.Modern;
using NiconicoDiagnostics.Core;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicCacheState
    {
        public ObservableCollection<ClassicVideoItem> IncrementalLoadingItems { get; } = new ObservableCollection<ClassicVideoItem>();
        public ClassicPlaylistCommands HohoemaPlaylist { get; } = new ClassicPlaylistCommands();
        public ClassicNotifyValue<bool> IsRequireUpdateCacheSaveFolder { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsCacheUserAccepted { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<string> CacheSaveFolderPath { get; } = new ClassicNotifyValue<string>();
        public bool IsLoggedIn => LoginSessionService.Current.Identity != null;
        public ICommand RefreshCommand { get; set; }
        public ICommand OpenCurrentCacheFolderCommand { get; set; }
        public ICommand ChangeCacheFolderCommand { get; set; }
        public ICommand ReadCacheAcceptTextCommand { get; set; }
        public ICommand RequireEnablingCacheCommand => ReadCacheAcceptTextCommand;
    }
    public sealed partial class CacheManagementPage : Page
    {
        readonly ClassicCacheState model = new ClassicCacheState();
        readonly OfflineCacheService cache = OfflineCacheService.Current;
        readonly Func<string, Task> play;
        bool refreshing, loaded;
        public CacheManagementPage() : this(null) { }
        internal CacheManagementPage(Func<string, Task> play)
        {
            InitializeComponent(); this.play = play; DataContext = model;
            model.RefreshCommand = new ClassicCommand(_ => RefreshAsync());
            model.HohoemaPlaylist.PlayCommand = new ClassicCommand(async value => {
                var item = value as ClassicVideoItem;
                if (item?.CachedQualityVideos.FirstOrDefault()?.IsCached.Value == true && play != null) await play(item.Video.Id);
            });
            model.ReadCacheAcceptTextCommand = new ClassicCommand(async _ => {
                var file = await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///Assets/CacheUsageConfirmation.md"));
                await new ContentDialog { Title = "動画キャッシュ機能の利用に関する確認", Content = new ScrollViewer { Content = new TextBlock { Text = await FileIO.ReadTextAsync(file), TextWrapping = TextWrapping.Wrap } }, CloseButtonText = "閉じる" }.ShowAsync();
            });
            model.OpenCurrentCacheFolderCommand = new ClassicCommand(async _ => {
                if (!await Windows.System.Launcher.LaunchFolderAsync(await cache.CurrentFolderAsync()))
                    await ShowMessage("この端末では保存先フォルダを開けません。");
            });
            model.ChangeCacheFolderCommand = new ClassicCommand(async _ => {
                if (cache.IsBusy) { await ShowMessage("保存中は保存先を変更できません。"); return; }
                if (await cache.ChangeFolderAsync()) await RefreshAsync();
            });
            ScrollToTopButton.Click += (s, e) => { if (ItemsList.Items.Count > 0) ItemsList.ScrollIntoView(ItemsList.Items[0]); };
            Loaded += async (s, e) => { if (loaded) return; loaded = true; cache.Changed += CacheChanged; await RefreshAsync(); };
            Unloaded += (s, e) => { loaded = false; cache.Changed -= CacheChanged; };
            ItemsList.ContainerContentChanging += (s, e) => {
                var item = e.Item as ClassicVideoItem; if (item == null || e.InRecycleQueue) return;
                e.ItemContainer.ContextFlyout = new MenuFlyout { Items = {
                    new MenuFlyoutItem { Text = "再生", Command = item.PlayCommand },
                    new MenuFlyoutSeparator(),
                    new MenuFlyoutItem { Text = "キャッシュ取得", Command = new ClassicCommand(_ => cache.SaveAsync(item.Video.Id)) },
                    new MenuFlyoutItem { Text = "キャッシュ削除", Command = new ClassicCommand(async _ => {
                        if (cache.ActiveId == item.Video.Id) cache.Cancel();
                        await cache.DeleteAsync(item.Video.Id); await RefreshAsync();
                    }) }
                }};
            };
        }
        static async Task ShowMessage(string text) => await new ContentDialog { Title = "動画キャッシュ", Content = text, CloseButtonText = "閉じる" }.ShowAsync();
        async void CacheChanged(object sender, EventArgs args)
        {
            if (!loaded) return;
            try
            {
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => {
                    if (!loaded) return;
                    SynchronizeTransient();
                    if (!cache.IsBusy) _ = RefreshAsync();
                });
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache UI update failed: " + ex.GetType().Name); }
        }
        ClassicVideoItem CreateItem(VideoSummary video, string quality, bool complete, DateTimeOffset requested)
        {
            var item = new ClassicVideoItem { Video = video, CacheRequestTime = requested.ToLocalTime().ToString("yyyy/MM/dd HH:mm") };
            item.PlayCommand = new ClassicCommand(async _ => { if (item.CachedQualityVideos[0].IsCached.Value && play != null) await play(video.Id); });
            var state = new ClassicCacheQuality { Quality = quality };
            state.IsCached.Value = complete; state.CacheState.Value = complete ? "保存済み" : "取得中";
            state.IsCacheDownloading.Value = !complete; item.CachedQualityVideos.Add(state);
            return item;
        }
        void SynchronizeTransient()
        {
            var video = cache.ActiveVideo ?? cache.FailedVideo;
            string id = video?.Id;
            foreach (var stale in model.IncrementalLoadingItems.Where(item => !item.CachedQualityVideos[0].IsCached.Value && item.Video.Id != id).ToList()) model.IncrementalLoadingItems.Remove(stale);
            if (video == null || model.IncrementalLoadingItems.Any(item => item.Video.Id == id && item.CachedQualityVideos[0].IsCached.Value)) return;
            var row = model.IncrementalLoadingItems.FirstOrDefault(item => item.Video.Id == id);
            if (row == null) { row = CreateItem(video, OfflineCacheService.Qualities[(int)cache.ActiveQuality], false, cache.RequestedAt); model.IncrementalLoadingItems.Insert(0, row); }
            if (!ReferenceEquals(row.Video, video)) row.Video = video;
            var quality = row.CachedQualityVideos[0];
            quality.IsCacheDownloading.Value = cache.ActiveVideo != null;
            quality.ProgressPercent.Value = cache.ProgressPercent;
            quality.CacheState.Value = cache.ActiveVideo != null ? "取得中" : "失敗";
        }
        async Task RefreshAsync()
        {
            if (refreshing) return; refreshing = true;
            try
            {
                var items = await cache.ListAsync();
                model.CacheSaveFolderPath.Value = (await cache.CurrentFolderAsync()).Path;
                model.IncrementalLoadingItems.Clear();
                foreach (var entry in items)
                    model.IncrementalLoadingItems.Add(CreateItem(entry.Video, entry.Quality.HasValue && (int)entry.Quality.Value >= 0 && (int)entry.Quality.Value < OfflineCacheService.Qualities.Length ? OfflineCacheService.Qualities[(int)entry.Quality.Value] : "キャッシュ", true, entry.SavedAt));
                SynchronizeTransient();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache list failed: " + ex.GetType().Name); }
            finally { refreshing = false; }
        }
    }
}
