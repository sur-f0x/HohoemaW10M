using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Modern;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views
{
    public sealed partial class UserMylistPage
    {
        public ObservableCollection<AccountMylist> IncrementalLoadingItems { get; } = new ObservableCollection<AccountMylist>();
        public ClassicPageCommands PageManager { get; } = new ClassicPageCommands();
        public ClassicNotifyValue<bool> IsLoginUserMylist { get; } = new ClassicNotifyValue<bool>();
        public ICommand AddMylistGroupCommand { get; private set; }
        public ICommand AddLocalMylistCommand => null;
        public ICommand ResetSortCommand { get; private set; }
        public ICommand SortAscendingCommand { get; private set; }
        public ICommand SortDescendingCommand { get; private set; }
        CancellationTokenSource loading;
        internal UserMylistPage(Action<AccountMylist> open)
        {
            InitializeComponent();
            var session = LoginSessionService.Current;
            PageManager.OpenPageCommand = new ClassicCommand(item => {
                if (item is AccountMylist && session.Identity != null) open((AccountMylist)item);
                return Task.CompletedTask;
            });
            var status = new TextBlock { Margin = new Thickness(16), TextWrapping = TextWrapping.Wrap }; ContentItemsView.Footer = status;
            int revision = -1;
            Func<Task> reload = async () => {
                loading?.Cancel();
                using (var request = new CancellationTokenSource())
                {
                    loading = request; int expected = session.Revision;
                    try
                    {
                        IncrementalLoadingItems.Clear(); IsLoginUserMylist.Value = session.Identity != null;
                        if (session.Identity == null) { status.Text = "ログインしてマイリストを表示してください。"; return; }
                        status.Text = "読み込み中…";
                        var later = new AccountMylist { IsWatchLater = true, Label = "あとで見る" };
                        IncrementalLoadingItems.Add(later);
                        using (var api = new NiconicoApiClient())
                        {
                            var service = new AccountMylistService(api);
                            var lists = await service.ListAsync(request.Token);
                            if (request.IsCancellationRequested || expected != session.Revision) return;
                            foreach (var list in lists) IncrementalLoadingItems.Add(list);
                            try
                            {
                                var page = await service.ItemsAsync(later, 1, request.Token);
                                if (request.IsCancellationRequested || expected != session.Revision) return;
                                later.Count = (int)page.Videos.TotalCount; later.ThumnailUrl = page.Videos.Items.FirstOrDefault()?.Thumbnail;
                                IncrementalLoadingItems[0] = later;
                            }
                            catch (ApiException ex) { System.Diagnostics.Debug.WriteLine("Watch later summary: HTTP=" + ex.Status); }
                            status.Text = "";
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex) { if (!request.IsCancellationRequested && expected == session.Revision) status.Text = AccountMylistActions.Failure("マイリスト取得", ex); }
                    finally { if (loading == request) loading = null; }
                }
            };
            AddMylistGroupCommand = new ClassicCommand(async _ => {
                if (session.Identity == null) return;
                int expected = session.Revision;
                var dialog = new NicoPlayerHohoema.Dialogs.EditMylistGroupDialog();
                if (await dialog.ShowAsync() != ContentDialogResult.Primary || expected != session.Revision) return;
                try { using (var api = new NiconicoApiClient()) await new AccountMylistService(api).CreateAsync(dialog.Model.Value, CancellationToken.None); if (expected == session.Revision) await reload(); }
                catch (Exception ex) { status.Text = AccountMylistActions.Failure("マイリスト作成", ex); }
            });
            Action<string,bool> sort = (property, reverse) => {
                if (loading != null) return;
                var sorted = property == "Count" ? IncrementalLoadingItems.OrderBy(item => item.Count).ToList() : IncrementalLoadingItems.OrderBy(item => item.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
                if (reverse) sorted.Reverse(); IncrementalLoadingItems.Clear(); foreach (var item in sorted) IncrementalLoadingItems.Add(item);
            };
            SortAscendingCommand = new ClassicCommand(value => { sort(value as string, false); return Task.CompletedTask; });
            SortDescendingCommand = new ClassicCommand(value => { sort(value as string, true); return Task.CompletedTask; });
            ResetSortCommand = new ClassicCommand(_ => reload());
            EventHandler changed = async (s,e) => { if (revision != session.Revision) { revision = session.Revision; await reload(); } };
            Loaded += async (s,e) => { revision = session.Revision; session.Changed += changed; await reload(); };
            Unloaded += (s,e) => { session.Changed -= changed; loading?.Cancel(); IncrementalLoadingItems.Clear(); };
            var refresh = new AppBarButton { Icon = new SymbolIcon(Symbol.Refresh), Label = "更新", Command = new ClassicCommand(_ => reload()) };
            var bar = FindBar(ContentItemsView.Header as DependencyObject); if (bar != null) bar.PrimaryCommands.Add(refresh);
            DataContext = this;
        }
        static CommandBar FindBar(DependencyObject root)
        {
            if (root == null) return null; if (root is CommandBar bar) return bar;
            for (int i = 0; i < Windows.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); i++)
            { var result = FindBar(Windows.UI.Xaml.Media.VisualTreeHelper.GetChild(root,i)); if(result != null)return result; }
            return null;
        }
    }
    public sealed partial class MylistPage
    {
        internal MylistPage(AccountMylist list, Func<string,Task> play, Func<VideoSummary,Task<bool>> save, Action deleted = null, Func<IReadOnlyList<VideoSummary>,Task> playAll = null)
        {
            InitializeComponent();
            var state = new ClassicMylistVideoState(); state.Mylist.Value = list;
            var items = new List<VideoSummary>(); var ids = new Dictionary<string,long>();
            var session = LoginSessionService.Current;
            int revision = session.Revision, page = 0;
            bool removed = false, visible = false, reloadAfter = false;
            CancellationTokenSource loading = null;
            Func<bool,Task> load = null;
            load = async more => {
                if (loading != null) { if (!more && visible) reloadAfter = true; return; }
                if (removed || !visible || session.Identity == null || revision != session.Revision) { if (session.Identity == null) state.Status = "ログインして表示してください。"; return; }
                using (var request = new CancellationTokenSource())
                {
                    loading = request;
                    try
                    {
                        state.Status = "読み込み中…";
                        using (var api = new NiconicoApiClient())
                        {
                            int next = more ? page + 1 : 1;
                            var result = await new AccountMylistService(api).ItemsAsync(list, next, request.Token);
                            if (request.IsCancellationRequested || revision != session.Revision) return;
                            if (!more) { items.Clear(); ids.Clear(); }
                            foreach (var video in result.Videos.Items) if (!items.Any(item => item.Id == video.Id)) items.Add(video);
                            foreach (var pair in result.ItemIds) ids[pair.Key] = pair.Value;
                            page = next; state.TotalCount = result.Videos.TotalCount;
                            state.Synchronize(items, play, save); state.HasNext = result.Videos.HasNext;
                            state.Status = items.Count == 0 ? "登録されている動画はありません。" : items.Count + "件を表示";
                            state.UserName = session.Identity.Nickname; state.RefreshBindings();
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex) { if (!request.IsCancellationRequested && revision == session.Revision) state.Status = AccountMylistActions.Failure("動画一覧の取得", ex); }
                    finally { if (loading == request) loading = null; if (reloadAfter && visible) { reloadAfter = false; _ = load(false); } }
                }
            };
            state.RefreshCommand = new ClassicCommand(_ => load(false)); state.MoreCommand = new ClassicCommand(_ => load(true));
            Func<bool,Task> beginAll = async reverse => {
                if (loading != null || revision != session.Revision || session.Identity == null) return;
                while (state.HasNext) { int previousPage = page; await load(true); if (previousPage == page || revision != session.Revision) return; }
                var sequence = (reverse ? items.AsEnumerable().Reverse() : items).Where(ClassicSettingsState.AllowsVideo).ToList();
                if (playAll != null) await playAll(sequence); else if (sequence.Count > 0) await play(sequence[0].Id);
            };
            state.PlayAllVideosFromHeadCommand = new ClassicCommand(_ => beginAll(false));
            state.PlayAllVideosFromTailCommand = new ClassicCommand(_ => beginAll(true));
            state.OpenMylistOwnerCommand = new ClassicCommand(async _ => { if(session.Identity != null)await OfficialWebsite.OpenAsync(new Uri("https://www.nicovideo.jp/user/" + session.Identity.UserId)); });
            state.EditMylistGroupCommand = new ClassicCommand(async _ => {
                if (list.IsWatchLater || revision != session.Revision || session.Identity == null) return;
                var dialog = new NicoPlayerHohoema.Dialogs.EditMylistGroupDialog(list);
                if (await dialog.ShowAsync() != ContentDialogResult.Primary || revision != session.Revision) return;
                try
                {
                    using (var api = new NiconicoApiClient()) await new AccountMylistService(api).EditAsync(dialog.Model.Value, CancellationToken.None);
                    if (revision != session.Revision) return;
                    list = dialog.Model.Value; state.Mylist.Value = list; state.RefreshBindings(); await load(false);
                }
                catch (Exception ex) { state.Status = AccountMylistActions.Failure("マイリスト編集", ex); }
            });
            state.DeleteMylistCommand = new ClassicCommand(async _ => {
                if (list.IsWatchLater || revision != session.Revision || session.Identity == null) return;
                var dialog = new ContentDialog { Title = "マイリストを削除", Content = "「" + list.Label + "」を削除しますか？", PrimaryButtonText = "削除", SecondaryButtonText = "キャンセル" };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary || revision != session.Revision) return;
                try
                {
                    using (var api = new NiconicoApiClient()) await new AccountMylistService(api).DeleteAsync(list, CancellationToken.None);
                    if (revision != session.Revision) return;
                    removed = true; items.Clear(); ids.Clear(); state.IncrementalLoadingItems.Clear(); state.HasNext = false; state.Mylist.Value = null; state.MylistOrigin.Value = ""; state.RefreshBindings(); state.Status = "マイリストを削除しました。"; deleted?.Invoke();
                }
                catch (Exception ex) { state.Status = AccountMylistActions.Failure("マイリスト削除", ex); }
            });
            ClassicPageWiring.List(this, ItemsList, ScrollToTopButton, state);
            ItemsList.ContainerContentChanging += (s,e) => {
                var video = e.Item as ClassicVideoItem; if (video == null || e.InRecycleQueue) return;
                var menu = e.ItemContainer.ContextFlyout as MenuFlyout; if (menu == null) return;
                menu.Items.Add(new MenuFlyoutSeparator());
                menu.Items.Add(new MenuFlyoutItem { Text = list.IsWatchLater ? "あとで見るから解除" : "このマイリストから削除", Command = new ClassicCommand(async _ => {
                    if (session.Identity == null || revision != session.Revision) return;
                    long itemId; if (!ids.TryGetValue(video.Video.Id, out itemId)) { state.Status = "一覧を更新してからお試しください。"; return; }
                    try { using (var api = new NiconicoApiClient()) await new AccountMylistService(api).RemoveItemAsync(list,itemId,CancellationToken.None); if (revision == session.Revision) await load(false); }
                    catch (Exception ex) { state.Status = AccountMylistActions.Failure("動画の登録解除", ex); }
                }) });
            };
            Action clear = () => { loading?.Cancel(); items.Clear(); ids.Clear(); state.IncrementalLoadingItems.Clear(); state.HasNext = false; };
            EventHandler changed = async (s,e) => {
                if (revision == session.Revision) return; clear(); state.MylistOrigin.Value = ""; state.RefreshBindings();
                if (list.IsWatchLater) { revision = session.Revision; await load(false); }
                else { state.Mylist.Value = null; state.UserName = ""; state.RefreshBindings(); state.Status = "マイリストを選び直してください。"; }
            };
            Loaded += async (s,e) => {
                visible = true;
                session.Changed += changed;
                if (list.IsWatchLater) revision = session.Revision;
                state.MylistOrigin.Value = !removed && !list.IsWatchLater && session.Identity != null && revision == session.Revision ? "LoginUser" : "";
                state.RefreshBindings(); await load(false);
            };
            Unloaded += (s,e) => { visible = false; reloadAfter = false; session.Changed -= changed; clear(); };
        }
    }
}
