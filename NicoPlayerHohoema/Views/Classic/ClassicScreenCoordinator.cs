using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using System.ComponentModel;
using NicoPlayerHohoema.Modern;
using NiconicoDiagnostics.Core;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicRankingCategory
    {
        public RankingGenre Genre { get; set; }
        public string Source => Genre.Label;
        public bool IsFavorite { get; set; }
    }
    public sealed class ClassicRankingGroup
    {
        public ObservableCollection<ClassicRankingCategory> ChildItems { get; } = new ObservableCollection<ClassicRankingCategory>();
        public ICommand SelectedCommand { get; set; }
    }
    public sealed class ClassicRankingCategoriesState : INotifyPropertyChanged
    {
        public ObservableCollection<ClassicRankingGroup> RankingCategoryItems { get; } = new ObservableCollection<ClassicRankingGroup>();
        public ICommand SelectedCommand { get; set; }
        public ICommand AddFavRankingCategory { get; set; }
        public ICommand AddDislikeRankingCategory { get; set; }
        public ICommand RefreshCommand {get;set;}
        string status="カテゴリを読み込みます。";
        public string Status {get=>status;set{status=value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Status)));}}
        public event PropertyChangedEventHandler PropertyChanged;
    }
    public sealed class ClassicScreenCoordinator
    {
        readonly MenuNavigatePageBase shell;
        readonly HomeViewModel home;
        readonly SearchViewModel search = new SearchViewModel();
        readonly Func<string, Task> play;
        readonly Func<VideoSummary, Task<bool>> save;
        readonly CreatorNavigation creatorNavigation;
        LivePlayerPage livePlayer;
        public Action LiveStarting { get; set; }
        LivePlayerPage GetLivePlayer()
        {
            if(livePlayer!=null)return livePlayer;
            livePlayer=new LivePlayerPage();
            livePlayer.CloseRequested+=(s,e)=>shell.SelectedIndex=0;
            livePlayer.FullScreenChanged+=(s,full)=>shell.SetMenuVisible(!full);
            livePlayer.InfoRequested+=(s,info)=>shell.ShowContent(new LiveInfomationPage(info,OpenLiveAsync),"生放送情報");
            return livePlayer;
        }
        public void StopLive(){livePlayer?.Stop();livePlayer?.ExitFullScreen();}
        public bool ExitLiveFullScreen()=>livePlayer?.ExitFullScreen()??false;
        async Task OpenLiveAsync(string id)
        {
            LiveStarting?.Invoke();
            var page=GetLivePlayer();shell.ShowContent(page,"生放送");
            await page.OpenAsync(id);
            if(page.CurrentInfo!=null){var menu=shell.Items.FirstOrDefault(x=>x.PageType=="LiveInfomation");if(menu!=null)menu.Content=new LiveInfomationPage(page.CurrentInfo,OpenLiveAsync);}
        }
        public Task OpenCreatorAsync(VideoDetails creator, bool videos) => creatorNavigation.OpenAsync(creator, videos);
        readonly RankingCategoryListPage categories = StartupTrace.Create("RankingCategoryListPage", () => new RankingCategoryListPage());
        readonly RankingCategoryPage ranking = StartupTrace.Create("RankingCategoryPage", () => new RankingCategoryPage());
        readonly WatchHistoryPage recent = StartupTrace.Create("WatchHistoryPage", () => new WatchHistoryPage());
        readonly ClassicSearchPage searchForm = StartupTrace.Create("ClassicSearchPage", () => new ClassicSearchPage());
        readonly SearchResultKeywordPage keywordResults = StartupTrace.Create("SearchResultKeywordPage", () => new SearchResultKeywordPage());
        readonly SearchResultTagPage tagResults = StartupTrace.Create("SearchResultTagPage", () => new SearchResultTagPage());
        readonly ClassicRankingCategoriesState categoryState = new ClassicRankingCategoriesState();
        bool initialized, configuringSearch, loadingCategories;
        readonly HashSet<string> favorites;
        readonly HashSet<string> hidden;
        internal ClassicScreenCoordinator(MenuNavigatePageBase shell, HistoryService history, SettingsViewModel preferences, WatchLaterViewModel later, object watch, Func<string, Task> play, Func<IReadOnlyList<VideoSummary>, Task> playAll = null)
        {
            this.shell = shell; this.play = play; save = later.SaveVideoAsync;
            creatorNavigation = new CreatorNavigation(shell, PlayAsync, save, history);
            home = new HomeViewModel(history);
            home.Term = RankingTileService.Term;
            ranking.Model.SelectedRankingTimeSpan.Value = ranking.Model.RankingTimeSpanItems[Array.IndexOf(new[] { "hour", "24h", "week", "month", "total" }, home.Term)];
            favorites = ReadSet("FavoriteGenres"); hidden = ReadSet("HiddenGenres");
            categoryState.AddFavRankingCategory = new ClassicCommand(_ => EditCategoriesAsync(true));
            categoryState.AddDislikeRankingCategory = new ClassicCommand(_ => EditCategoriesAsync(false));
            categoryState.RefreshCommand = new ClassicCommand(_ => LoadHomeAsync());
            categoryState.SelectedCommand = new ClassicCommand(async value =>
            {
                var category = value as ClassicRankingCategory; if (category == null) return;
                StartupTrace.Mark("ranking selection begin: " + category.Genre.Key);
                home.SelectedGenre = category.Genre;
                shell.ShowContent(ranking, category.Source + "ランキング");
                StartupTrace.Mark("ranking content assigned");
                await home.LoadAsync();
                StartupTrace.Mark("ranking request complete: " + home.Ranking.Count);
            });
            categories.DataContext = categoryState;
            StartupTrace.Observe("Ranking category screen",categories);
            categories.Loaded += async (s, e) => { StartupTrace.Mark("ranking categories Loaded handler"); if (!initialized) { initialized = true; await categories.Dispatcher.RunIdleAsync(_ => { }); await LoadHomeAsync(); } };
            ranking.Model.RefreshCommand = new ClassicCommand(_ => home.LoadAsync());
            ranking.Model.MoreCommand = new ClassicCommand(_ => home.LoadAsync(true));
            ranking.Model.PageManager.OpenPageCommand = new ClassicCommand(_ => { shell.SelectedIndex = 0; return Task.CompletedTask; });
            ranking.Model.SelectedRankingTimeSpan.PropertyChanged += async (s, e) =>
            {
                int selectedPeriod = Array.IndexOf(ranking.Model.RankingTimeSpanItems, ranking.Model.SelectedRankingTimeSpan.Value);
                // A selector can temporarily clear its selection while loading.
                if (selectedPeriod < 0) return;
                home.Term = new[] { "hour", "24h", "week", "month", "total" }[selectedPeriod];
                RankingTileService.Term = home.Term;
                _ = RankingTileService.UpdateAsync(System.Threading.CancellationToken.None);
                await home.LoadAsync();
                StartupTrace.Mark("ranking request complete: " + home.Ranking.Count);
            };
            home.Ranking.CollectionChanged += (s, e) =>
            {
                StartupTrace.Mark("ranking items apply begin: " + home.Ranking.Count);
                ranking.Model.Synchronize(home.Ranking, PlayAsync, save);
                StartupTrace.Mark("ranking items apply complete: " + home.Ranking.Count);
                if (home.Ranking.Count == 1) StartupTrace.Mark("ranking first item applied");
            };
            StartupTrace.Observe("Ranking results", ranking);
            home.Recent.CollectionChanged += (s, e) => { recent.Model.Synchronize(home.Recent, PlayAsync, save); recent.Model.Status = home.Recent.Count == 0 ? "視聴履歴はありません。" : home.Recent.Count + "件"; };
            home.PropertyChanged += (s, e) => { ranking.Model.Status = home.Status; ranking.Model.HasNext = home.HasNext; ranking.Model.CanChangeSort.Value = !home.IsBusy; };
            recent.Model.RemoveHistory = home.RemoveHistoryAsync;
            recent.Model.RefreshCommand = new ClassicCommand(_ => RefreshHistoryAsync());
            recent.Model.RemoveAllHistoryCommand = new ClassicCommand(_ => home.ClearHistoryAsync());
            StartupTrace.Observe("Keyword search results", keywordResults);
            StartupTrace.Observe("Tag search results", tagResults);
            foreach (var model in new[] { keywordResults.Model, tagResults.Model }) ConfigureSearchModel(model);
            search.Results.CollectionChanged += (s, e) => { foreach (var model in SearchStates()) model.Synchronize(search.Results, PlayAsync, save); };
            search.PropertyChanged += (s, e) => { foreach (var model in SearchStates()) { model.Status = search.Status; model.HasNext = search.HasNext; model.CanChangeSort.Value = !search.IsBusy; } };
            searchForm.SearchRequested += async (s, e) =>
            {
                if(searchForm.Model.SelectedTarget.Value=="生放送")
                {
                    string liveId;
                    if(LiveService.TryGetId(searchForm.Model.SearchText.Value,out liveId)){await OpenLiveAsync(liveId);return;}
                    shell.ShowContent(new SearchResultLivePage(searchForm.Model.SearchText.Value,searchForm.Model.SearchOptionVM.Value??new ClassicSearchOptions("生放送"),OpenLiveAsync),"生放送検索結果");return;
                }
                if (searchForm.Model.SelectedTarget.Value != "キーワード" && searchForm.Model.SelectedTarget.Value != "タグ")
                { shell.ShowContent(searchForm.Model.SelectedTarget.Value == "生放送" ? (object)new SearchResultLivePage() : new SearchResultMylistPage(), searchForm.Model.SelectedTarget.Value + "検索結果"); return; }
                var options = searchForm.Model.SearchOptionVM.Value ?? new ClassicSearchOptions();
                await SearchAsync(searchForm.Model.SearchText.Value, searchForm.Model.SelectedTarget.Value == "タグ", Array.IndexOf(options.VideoSearchOptionListItems, options.SelectedSearchSort.Value));
            };
            shell.SearchRequested += async (s, query) => { searchForm.Model.RecordQuery(query); shell.SelectedIndex = 1; await SearchAsync(query, false, 0); };
            var settings = StartupTrace.Create("SettingsPage", () => new SettingsPage());
            settings.Model.VideoFilterChanged += (s, e) =>
            {
                ranking.Model.Synchronize(home.Ranking, PlayAsync, save);
                recent.Model.Synchronize(home.Recent, PlayAsync, save);
                foreach (var model in SearchStates()) model.Synchronize(search.Results, PlayAsync, save);
            };
            var saved = new ClassicSavedVideosPage(later, PlayAsync);

            shell.Items.Add(new ShellPage { Header = "ランキング", Content = categories });
            shell.Items.Add(new ShellPage { Header = "検索", Content = searchForm });
            shell.Items.Add(new ShellPage { Header = "視聴", Content = watch });
            shell.Items.Add(new ShellPage { Header = "設定", Content = settings });
            shell.Items.Add(new ShellPage { Header = "あとで見る", Content = new MylistPage(new AccountMylist { IsWatchLater = true, Label = "あとで見る" }, PlayAsync, save, playAll: playAll) });
            shell.Items.Add(new ShellPage { Header = "視聴履歴", Content = recent });
            shell.Items.Add(new ShellPage { Header = "ログイン", Content = new ClassicLoginPage() });
            shell.Items.Add(new ShellPage { Header = "フォロー", PageType = "FollowManage", CreateContent = () => new FollowManagePage() });
            shell.Items.Add(new ShellPage { Header = "フォロー新着", PageType = "NicoRepo", CreateContent = () => new NicoRepoPage(PlayAsync,OpenLiveAsync) });
            shell.Items.Add(new ShellPage { Header = "マイリスト", PageType = "UserMylist", CreateContent = () => new UserMylistPage(list => shell.ShowContent(new MylistPage(list, PlayAsync, save, () => shell.ShowRootPage(), playAll), list.Label)) });
            shell.Items.Add(new ShellPage { Header = "端末のあとで見る", PageType = "LocalWatchLater", Content = saved });
            shell.Items.Add(new ShellPage { Header = "購読", PageType = "Subscription", CreateContent = () => Windows.System.Profile.AnalyticsInfo.VersionInfo.DeviceFamily == "Windows.Mobile" ? (object)new SubscriptionPage_Mobile() : new SubscriptionPage() });
            shell.Items.Add(new ShellPage { Header = "キャッシュ管理", PageType = "CacheManagement", CreateContent = () => new CacheManagementPage(PlayAsync) });
            shell.Items.Add(new ShellPage { Header = "オススメ", PageType = "Recommend", CreateContent = () => creatorNavigation.CreateRecommendations() });
            shell.Items.Add(new ShellPage { Header = "生放送検索", PageType = "SearchResultLive", IsLive = true, CreateContent = () => {searchForm.Model.SelectedTarget.Value="生放送";return searchForm;} });
            shell.Items.Add(new ShellPage { Header = "タイムシフト", PageType = "Timeshift", IsLive = true, CreateContent = () => new TimeshiftPage() });
            shell.Items.Add(new ShellPage { Header = "生放送情報", PageType = "LiveInfomation", IsLive = true, CreateContent = () => new LiveInfomationPage() });
            shell.Items.Add(new ShellPage { Header = "投稿者情報", PageType = "UserInfo", ShowInMenu = false, CreateContent = () => new UserInfoPage() });
            shell.Items.Add(new ShellPage { Header = "投稿動画", PageType = "UserVideo", ShowInMenu = false, CreateContent = () => new UserVideoPage() });
            shell.Items.Add(new ShellPage { Header = "チャンネル動画", PageType = "ChannelVideo", ShowInMenu = false, CreateContent = () => new ChannelVideoPage() });
            shell.Items.Add(new ShellPage { Header = "マイリストの動画", PageType = "Mylist", ShowInMenu = false, CreateContent = () => new MylistPage() });
            shell.Items.Add(new ShellPage { Header = "マイリスト検索", PageType = "SearchResultMylist", ShowInMenu = false, CreateContent = () => new SearchResultMylistPage() });
            shell.Items.Add(new ShellPage { Header = "検索サマリー", PageType = "SearchSummary", ShowInMenu = false, CreateContent = () => new SearchSummaryPage() });
            shell.Items.Add(new ShellPage { Header = "デバッグ", PageType = "Debug", ShowInMenu = false, CreateContent = () => new DebugPage() });
            shell.Items.Add(new ShellPage { Header = "生放送プレイヤー", PageType = "LivePlayer", IsLive = true, CreateContent = () => GetLivePlayer() });
            shell.Items.Add(new ShellPage { Header = "導入", PageType = "PrologueIntroduction", ShowInMenu = false, CreateContent = () => new PrologueIntroductionPage() });
            shell.Items.Add(new ShellPage { Header = "アカウントの導入", PageType = "NicoAccountIntroduction", ShowInMenu = false, CreateContent = () => new NicoAccountIntroductionPage() });
            shell.Items.Add(new ShellPage { Header = "キャッシュの導入", PageType = "VideoCacheIntroduction", ShowInMenu = false, CreateContent = () => new VideoCacheIntroductionPage() });
            shell.Items.Add(new ShellPage { Header = "導入完了", PageType = "EpilogueIntroduction", ShowInMenu = false, CreateContent = () => new EpilogueIntroductionPage() });
            // Set content before the shell enters its visual tree. Changing theme
            // and presenting the same page again inside Loaded re-enters layout.
            StartupTrace.Mark("startup page selection begin");
            var startup = ApplicationData.Current.LocalSettings.Values["Classic.UI.Startup"] as string;
            shell.SelectedIndex = startup == "検索" ? 1 : startup == "視聴履歴" ? 5 : startup == "あとで見る" ? 4 : 0;
            StartupTrace.Mark("startup page selection complete");
            bool queued = false;
            shell.Loaded += (s, e) =>
            {
                StartupTrace.Mark("coordinator Loaded begin");
                if (queued) return;
                queued = true;
                _ = shell.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, async () =>
                {
                    StartupTrace.Mark("deferred history load begin");
                    try { await RefreshHistoryAsync(); StartupTrace.Mark("deferred history load complete"); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Startup history load failed: " + ex.GetType().Name + " HRESULT=0x" + ex.HResult.ToString("X8")); System.Diagnostics.Debug.WriteLine(ex.StackTrace); }
                });
                StartupTrace.Mark("coordinator Loaded complete");
            };
        }
        IEnumerable<ClassicVideoListState> SearchStates() { yield return keywordResults.Model; yield return tagResults.Model; }
        void ConfigureSearchModel(ClassicVideoListState model)
        {
            model.RefreshCommand = new ClassicCommand(_ => search.SearchAsync());
            model.MoreCommand = new ClassicCommand(_ => search.SearchAsync(true));
            model.PageManager.OpenPageCommand = new ClassicCommand(_ => { shell.SelectedIndex = 1; shell.ShowRootPage(); return Task.CompletedTask; });
            model.SelectedSearchTarget.Value = "キーワード";
            model.SelectedSearchSort.Value = model.VideoSearchOptionListItems[0];
            model.ChangeSearchTargetCommand = new ClassicCommand(async target => { if (!configuringSearch) await SearchAsync(search.Keyword, (string)target == "タグ", search.SortIndex); });
            model.SelectedSearchSort.PropertyChanged += async (s, e) => { if (!configuringSearch) await SearchAsync(search.Keyword, search.ModeIndex == 1, Array.IndexOf(model.VideoSearchOptionListItems, model.SelectedSearchSort.Value)); };
        }
        public async Task SearchTagAsync(string tag) { searchForm.Model.RecordQuery(tag); shell.SelectedIndex = 1; await SearchAsync(tag, true, 0); }
        async Task SearchAsync(string query, bool tag, int sort)
        {
            string videoId;
            if (!tag && VideoNavigation.TryGetId(query, out videoId))
            {
                try { await PlayAsync(videoId); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Direct video navigation failed: " + ex); }
                return;
            }
            StartupTrace.Mark("search request begin");
            // SearchViewModel serializes requests and cancels obsolete tag queries.
            if (search.IsBusy) return;
            configuringSearch = true;
            try
            {
                search.Keyword = query; search.ModeIndex = tag ? 1 : 0; search.SortIndex = Math.Max(0, sort);
                foreach (var model in SearchStates())
                {
                    model.SelectedSearchTarget.Value = tag ? "タグ" : "キーワード";
                    model.SelectedSearchSort.Value = model.VideoSearchOptionListItems[search.SortIndex];
                    model.SearchOptionText = query + " / " + model.SelectedSearchSort.Value.Label;
                }
            }
            finally { configuringSearch = false; }
            try
            {
                StartupTrace.Mark("search content assign begin");
                shell.ShowContent(tag ? (object)tagResults : keywordResults, tag ? "タグ検索結果" : "キーワード検索結果");
                StartupTrace.Mark("search content assigned");
                await search.SearchAsync();
                StartupTrace.Mark("search results applied: " + search.Results.Count);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Classic search failed: " + ex);
                foreach (var model in SearchStates()) model.Status = "検索に失敗しました。出力ログを確認してください。";
            }
        }
        async Task PlayAsync(string id) { shell.SelectedIndex = 2; await play(id); }
        public Task RefreshHistoryAsync() => home.RefreshHistoryAsync();
        async Task LoadHomeAsync()
        {
            if(loadingCategories)return;
            loadingCategories=true;
            try
            {
                categoryState.Status="カテゴリを取得しています...";
                StartupTrace.Mark("ranking genres request begin");
                // The category chooser needs no video list. Avoid constructing
                // the hidden ranking result list during the first layout.
                await home.LoadGenresAsync();
                StartupTrace.Mark("ranking genres request complete: "+home.Genres.Count);
                RebuildCategories();
                categoryState.Status=home.Genres.Count==0?"カテゴリがありません。更新を押してください。":"";
                StartupTrace.Mark("ranking category groups applied");
            }
            catch(Exception ex)
            {
                initialized=false;categoryState.Status="カテゴリを取得できませんでした。更新を押してください。";
                System.Diagnostics.Debug.WriteLine("Ranking category load failed: "+ex.GetType().Name+" HRESULT=0x"+ex.HResult.ToString("X8"));
                System.Diagnostics.Debug.WriteLine(ex.StackTrace);
            }
            finally{loadingCategories=false;}
        }
        void RebuildCategories()
        {
            categoryState.RankingCategoryItems.Clear();
            if (favorites.Count > 0) AddGroup(home.Genres.Where(g => favorites.Contains(g.Key)), true);
            AddGroup(home.Genres.Where(g => !hidden.Contains(g.Key)), false);
        }
        void AddGroup(IEnumerable<RankingGenre> genres, bool favorite)
        {

            var group = new ClassicRankingGroup { SelectedCommand = categoryState.SelectedCommand };
            foreach (var genre in genres)
            {
                group.ChildItems.Add(new ClassicRankingCategory
                {
                    Genre = genre,
                    IsFavorite = favorite
                });
            }
            if (group.ChildItems.Count > 0) categoryState.RankingCategoryItems.Add(group);
        }
        async Task EditCategoriesAsync(bool favorite)
        {
            if (home.Genres.Count == 0) { await LoadHomeAsync(); if (home.Genres.Count == 0) return; }
            var set = favorite ? favorites : hidden;
            var dialog = new Dialogs.MultiChoiceDialog { Title = favorite ? "好きなカテゴリを編集" : "非表示カテゴリを編集", Items = home.Genres, DisplayMemberPath = "Label", PrimaryButtonText = "保存" };
            foreach (var genre in home.Genres) if (set.Contains(genre.Key)) dialog.InitialSelection.Add(genre);
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
            set.Clear(); foreach (RankingGenre genre in dialog.SelectedItems) set.Add(genre.Key);
            ApplicationData.Current.LocalSettings.Values["Classic.UI." + (favorite ? "FavoriteGenres" : "HiddenGenres")] = string.Join(",", set);
            RebuildCategories();
        }
        static HashSet<string> ReadSet(string key) => new HashSet<string>((ApplicationData.Current.LocalSettings.Values["Classic.UI." + key] as string ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(RankingService.NormalizeGenre));
    }
}
