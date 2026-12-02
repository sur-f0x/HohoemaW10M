using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Modern;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Views
{
    public sealed class CreatorFollowState
    {
        public ClassicNotifyValue<bool> IsFollowTarget { get; } = new ClassicNotifyValue<bool>();
        public ICommand ToggleFollowCommand => null;
    }
    public sealed class CreatorProfileState : INotifyPropertyChanged
    {
        public CreatorProfile Profile { get; set; }
        public string UserName => Profile?.Name ?? "読み込み中...";
        public string UserIconUri => Profile?.Icon;
        public string Description => Profile?.Description ?? "";
        public long FollowerCount => Profile?.Followers ?? 0;
        public long? StampCount => null;
        public CreatorFollowState FollowToggleButtonService { get; } = new CreatorFollowState();
        public ICommand CreateSubscriptionGroupCommand => null;
        public ICommand OpenUserMylistPageCommand => null;
        public ICommand LogoutCommand => null;
        public bool IsLoggedIn => LoginSessionService.Current.Identity != null;
        public bool IsLoginUser => false;
        public bool IsVideoPrivate { get; set; }
        public bool HasOwnerVideo => VideoInfoItems.Count != 0;
        public bool NowLoading { get; set; }
        public string Status { get; set; }
        public object[] MylistGroups { get; } = new object[0];
        public ClassicNotifyValue<bool> IsNGVideoOwner { get; } = new ClassicNotifyValue<bool>();
        public ObservableCollection<ClassicVideoItem> VideoInfoItems { get; } = new ObservableCollection<ClassicVideoItem>();
        public ClassicPageCommands PageManager { get; } = new ClassicPageCommands();
        public ClassicPlaylistCommands HohoemaPlaylist { get; } = new ClassicPlaylistCommands();
        public ClassicExternalCommands ExternalAccessService { get; } = new ClassicExternalCommands();
        public event PropertyChangedEventHandler PropertyChanged;
        public void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
    sealed class CreatorNavigation
    {
        readonly MenuNavigatePageBase shell;
        readonly Func<string, Task> play;
        readonly Func<VideoSummary, Task<bool>> save;
        readonly HistoryService history;
        public CreatorNavigation(MenuNavigatePageBase shell, Func<string, Task> play, Func<VideoSummary, Task<bool>> save, HistoryService history)
        { this.shell = shell; this.play = play; this.save = save; this.history = history; }
        static bool UserId(string id) => System.Text.RegularExpressions.Regex.IsMatch(id ?? "", @"\A[0-9]+\z");
        public async Task OpenAsync(VideoDetails creator, bool videos)
        {
            string id = creator?.OwnerId;
            if (creator?.IsChannel == true)
            {
                string channel = (id ?? "").StartsWith("ch") ? id : "ch" + id;
                if (System.Text.RegularExpressions.Regex.IsMatch(channel, @"\Ach[0-9]+\z"))
                    await NicoPlayerHohoema.Modern.OfficialWebsite.OpenAsync(new Uri("https://ch.nicovideo.jp/" + channel + (videos ? "/video" : "")));
                return;
            }
            if (!UserId(id)) { await new ContentDialog { Title = "投稿者情報", Content = "投稿者情報を取得できませんでした。動画を再読み込みしてください。", PrimaryButtonText = "閉じる" }.ShowAsync(); return; }
            if (videos)
            {
                var page = new UserVideoPage();
                var state = new ClassicVideoListState { UserName = creator.Owner };
                state.OpenVideoOwnerUserPageCommand = new ClassicCommand(_ => OpenAsync(creator, false));
                AttachFeed(page, state, async (api, number, token) => await new CreatorService(api).GetVideosAsync(id, number, token));
                shell.ShowContent(page, creator.Owner + "の投稿動画");
                return;
            }
            var profilePage = new UserInfoPage();
            var model = new CreatorProfileState { Profile = new CreatorProfile { Id = id, Name = creator.Owner, Icon = creator.OwnerIcon } };
            model.PageManager.OpenVideoListPageCommand = new ClassicCommand(_ => OpenAsync(creator, true));
            model.HohoemaPlaylist.PlayCommand = new ClassicCommand(value => play(((ClassicVideoItem)value).Video.Id));
            model.ExternalAccessService.OpenLinkCommand = new ClassicCommand(async _ => await NicoPlayerHohoema.Modern.OfficialWebsite.OpenAsync(new Uri("https://www.nicovideo.jp/user/" + id)));
            profilePage.DataContext = model;
            var cancellation = new CancellationTokenSource();
            profilePage.Unloaded += (s, e) => cancellation.Cancel();
            bool started = false;
            profilePage.Loaded += async (s, e) =>
            {
                if (started) return; started = true;
                model.NowLoading = true; model.Notify();
                try
                {
                    using (var api = new NiconicoApiClient())
                    {
                        var service = new CreatorService(api);
                        var profileTask = service.GetAsync(id, cancellation.Token);
                        var videoTask = service.GetVideosAsync(id, 1, cancellation.Token);
                        try { model.Profile = await profileTask; } catch (Exception ex) { Log(ex); model.Status = "投稿者情報を取得できませんでした。"; }
                        try
                        {
                            var result = await videoTask;
                            foreach (var video in result.Items.Where(ClassicSettingsState.AllowsVideo).Take(10)) model.VideoInfoItems.Add(Item(video));
                        }
                        catch (ApiException ex) { model.IsVideoPrivate = ex.Status == 403; Log(ex); }
                        catch (Exception ex) { Log(ex); model.Status = "投稿動画を取得できませんでした。"; }
                    }
                }
                finally { model.NowLoading = false; model.Notify(); }
            };
            profilePage.Loaded += (s, e) => DisableMissing(profilePage);
            shell.ShowContent(profilePage, creator.Owner + "の詳細");
        }
        ClassicVideoItem Item(VideoSummary video) => new ClassicVideoItem { Video = video, PlayCommand = new ClassicCommand(_ => play(video.Id)), SaveCommand = new ClassicCommand(async _ => { await save(video); }) };
        public Page CreateRecommendations()
        {
            var page = new RecommendPage(); var model = new ClassicVideoListState();
            AttachFeed(page, model, async (api, number, token) =>
            {
                var recent = await history.LoadAsync(); token.ThrowIfCancellationRequested();
                if (recent.Count == 0) return new VideoSearchPage { Items = new List<VideoSummary>() };
                var seen = new HashSet<string>(recent.Select(v => v.Id)); int successful = 0;
                var result = new List<VideoSummary>();
                foreach (var seed in recent.Take(3))
                {
                    try
                    {
                        var candidates = await new VideoDetailsService(api).GetRelatedAsync(seed.Id, token);
                        successful++;
                        foreach (var video in candidates) if (seen.Add(video.Id)) result.Add(video);
                    }
                    catch (ApiException ex) { Log(ex); }
                }
                if (successful == 0) throw new InvalidOperationException("Recommendation sources unavailable.");
                return new VideoSearchPage { Items = result, TotalCount = result.Count };
            }, "視聴履歴を基にしたおすすめです。履歴がない場合は動画を再生してください。", "視聴履歴を基にしたおすすめ・");
            return page;
        }
        void AttachFeed(Page page, ClassicVideoListState model, Func<NiconicoApiClient, int, CancellationToken, Task<VideoSearchPage>> load, string empty = "投稿動画はありません。", string caption = "")
        {
            var cancellation = new CancellationTokenSource(); int number = 0, generation = 0; bool busy = false;
            var videos = new List<VideoSummary>();
            Func<bool, Task> refresh = async more =>
            {
                if (busy || cancellation.IsCancellationRequested || (more && !model.HasNext)) return;
                var token = cancellation.Token; int currentGeneration = generation;
                busy = true; model.Status = "読み込み中...";
                try
                {
                    int next = more ? number + 1 : 1;
                    using (var api = new NiconicoApiClient())
                    {
                        var result = await load(api, next, token); token.ThrowIfCancellationRequested();
                        if (currentGeneration != generation) return;
                        if (!more) videos.Clear();
                        var known = new HashSet<string>(videos.Select(v => v.Id));
                        videos.AddRange(result.Items.Where(v => known.Add(v.Id)));
                        number = next; model.HasNext = result.HasNext;
                        model.Synchronize(videos, play, save); model.Status = videos.Count == 0 ? empty : caption + videos.Count + "件";
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Log(ex); if (currentGeneration == generation && !token.IsCancellationRequested) model.Status = "取得できませんでした。「更新」で再試行してください。"; }
                finally { if (currentGeneration == generation) busy = false; }
            };
            model.RefreshCommand = new ClassicCommand(_ => refresh(false)); model.MoreCommand = new ClassicCommand(_ => refresh(true));
            model.HohoemaPlaylist.PlayCommand = new ClassicCommand(value => play(((ClassicVideoItem)value).Video.Id));
            page.DataContext = model;
            var list = page.FindName("ItemsList") as ListView;
            if (list != null) ClassicPageWiring.List(page, list, page.FindName("ScrollToTopButton") as ButtonBase, model);
            page.Loaded += async (s, e) =>
            {
                cancellation.Cancel(); cancellation = new CancellationTokenSource(); generation++; busy = false;
                DisableMissing(page); await refresh(false);
            };
            page.Unloaded += (s, e) => cancellation.Cancel();
        }
        static void DisableMissing(DependencyObject root)
        {
            var button = root as ButtonBase;
            if (button?.GetBindingExpression(ButtonBase.CommandProperty) != null && button.Command == null) button.IsEnabled = false;
            if (root is ToggleSwitch) ((ToggleSwitch)root).IsEnabled = false;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) DisableMissing(VisualTreeHelper.GetChild(root, i));
        }
        static void Log(Exception ex) => System.Diagnostics.Debug.WriteLine("Creator/recommendation request failed: " + ex.GetType().Name + (ex is ApiException ? " HTTP=" + ((ApiException)ex).Status : ""));
    }
}
