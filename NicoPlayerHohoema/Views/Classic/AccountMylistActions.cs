using System;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Modern;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views
{
    static class AccountMylistActions
    {
        public static async Task SelectAndAddAsync(VideoSummary video)
        {
            if (LoginSessionService.Current.Identity == null)
            { await new ContentDialog { Title = "マイリスト", Content = "ログインしてから登録してください。", CloseButtonText = "閉じる" }.ShowAsync(); return; }
            int revision = LoginSessionService.Current.Revision;
            try
            {
                System.Collections.Generic.List<AccountMylist> lists;
                using (var api = new NiconicoApiClient()) lists = await new AccountMylistService(api).ListAsync(CancellationToken.None);
                if (revision != LoginSessionService.Current.Revision) return;
                lists.Insert(0, new AccountMylist { IsWatchLater = true, Label = "あとで見る" });
                var dialog = new NicoPlayerHohoema.Dialogs.ContentSelectDialog(lists);
                if (await dialog.ShowAsync() != ContentDialogResult.Primary || revision != LoginSessionService.Current.Revision) return;
                using (var api = new NiconicoApiClient()) await new AccountMylistService(api).AddAsync(dialog.Model.SelectedItem, video.Id, CancellationToken.None);
            }
            catch (Exception ex) { await new ContentDialog { Title = "マイリスト登録", Content = Failure("登録", ex), CloseButtonText = "閉じる" }.ShowAsync(); }
        }
        public static string Failure(string action, Exception error)
        {
            var api = error as ApiException;
            System.Diagnostics.Debug.WriteLine(action + ": " + error.GetType().Name + (api == null ? "" : " HTTP=" + api.Status));
            return action + "に失敗しました。" + (api == null ? "" : " HTTP=" + api.Status);
        }
        public static void Attach(MenuFlyout flyout, VideoSummary video, Action<string> report)
        {
            var target = new MenuFlyoutSubItem { Text = "マイリストに登録" };
            flyout.Items.Add(target);
            bool busy = false;
            flyout.Opening += async (s, e) => {
                if (busy) return; busy = true;
                int revision = LoginSessionService.Current.Revision;
                target.Items.Clear();
                target.Items.Add(new MenuFlyoutItem { Text = "読み込み中…", IsEnabled = false });
                try
                {
                    if (LoginSessionService.Current.Identity == null) { target.Items.Clear(); target.Items.Add(new MenuFlyoutItem { Text = "ログインしてください", IsEnabled = false }); return; }
                    using (var api = new NiconicoApiClient())
                    {
                        var lists = await new AccountMylistService(api).ListAsync(CancellationToken.None);
                        if (revision != LoginSessionService.Current.Revision) { target.Items.Clear(); return; }
                        target.Items.Clear();
                        foreach (var list in lists)
                            target.Items.Add(new MenuFlyoutItem { Text = list.Label, Command = new ClassicCommand(async _ => {
                                if (revision != LoginSessionService.Current.Revision || LoginSessionService.Current.Identity == null) return;
                                try
                                {
                                    using (var client = new NiconicoApiClient())
                                    {
                                        bool added = await new AccountMylistService(client).AddAsync(list, video.Id, CancellationToken.None);
                                        if (revision == LoginSessionService.Current.Revision) report(added ? "マイリストへ登録しました。" : "登録済みです。");
                                    }
                                }
                                catch (Exception ex) { if (revision == LoginSessionService.Current.Revision) report(Failure("マイリスト登録", ex)); }
                            }) });
                        if (lists.Count == 0) target.Items.Add(new MenuFlyoutItem { Text = "マイリストはありません", IsEnabled = false });
                    }
                }
                catch (Exception ex) { target.Items.Clear(); target.Items.Add(new MenuFlyoutItem { Text = "取得できませんでした", IsEnabled = false }); report(Failure("マイリスト取得", ex)); }
                finally { busy = false; }
            };
        }
    }
    public sealed class ClassicMylistFollowState
    {
        public ClassicNotifyValue<bool> IsFollowTarget { get; } = new ClassicNotifyValue<bool>();
        public System.Windows.Input.ICommand ToggleFollowCommand => null;
    }
    public sealed class ClassicMylistVideoState : ClassicVideoListState
    {
        public ClassicNotifyValue<AccountMylist> Mylist { get; } = new ClassicNotifyValue<AccountMylist>();
        public ClassicNotifyValue<string> MylistOrigin { get; } = new ClassicNotifyValue<string>();
        public ClassicPlayerSession NiconicoSession { get; } = new ClassicPlayerSession();
        public ClassicMylistFollowState FollowToggleButtonService { get; } = new ClassicMylistFollowState();
        public bool CanEditMylist => NiconicoSession.IsLoggedIn && Mylist.Value?.IsWatchLater == false;
        public bool IsLocalMylist => false;
        public bool IsLoginUserDeflist => Mylist.Value?.IsWatchLater == true;
        public bool IsLoginUserMylistWithoutDeflist => !IsLoginUserDeflist;
        public string MylistState => Mylist.Value?.Label ?? "";
        public long TotalCount { get; set; }
        public long DeflistRegistrationCount => TotalCount;
        public string DeflistRegistrationCapacity => "—";
        public long MaxItemsCount => TotalCount;
        public long MylistRegistrationCount => TotalCount;
        public string MylistRegistrationCapacity => "—";
        public System.Windows.Input.ICommand EditMylistGroupCommand { get; set; }
        public System.Windows.Input.ICommand DeleteMylistCommand { get; set; }
        public System.Windows.Input.ICommand OpenMylistOwnerCommand { get; set; }
        public System.Windows.Input.ICommand PlayAllVideosFromHeadCommand { get; set; }
        public System.Windows.Input.ICommand PlayAllVideosFromTailCommand { get; set; }
        public void RefreshBindings() { NiconicoSession.Refresh(); Changed(string.Empty); }
    }
}
