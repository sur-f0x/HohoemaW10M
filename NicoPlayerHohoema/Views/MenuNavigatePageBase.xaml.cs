using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Windows.Storage;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Newtonsoft.Json;
namespace NicoPlayerHohoema.Views
{
    public sealed class ShellPage : INotifyPropertyChanged
    {
        public string Header { get; set; }
        public string Label => Header;
        string overrideLabel;
        public string OverrideLabel {get=>overrideLabel;set{overrideLabel=string.IsNullOrWhiteSpace(value)?null:value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(OverrideLabel)));}}
        public event PropertyChangedEventHandler PropertyChanged;
        public ICommand ChangeOverrideLabelCommand {get;set;}
        public ICommand RemovePinCommand {get;set;}
        object content;
        public Func<object> CreateContent { get; set; }
        public object Content { get { if (content == null && CreateContent != null) content = CreateContent(); return content; } set => content = value; }
        public bool ShowInMenu { get; set; } = true;
        string pageType;
        public string PageType
        {
            get => pageType ?? (Header == "ランキング" ? "RankingCategoryList" : Header == "検索" ? "Search" : Header == "設定" ? "Settings" : Header == "視聴履歴" ? "WatchHistory" : Header == "ログイン" ? "Login" : Header == "視聴" ? "VideoPlayer" : Header == "あとで見る" ? "WatchLater" : Header);
            set => pageType = value;
        }
        public bool IsLive { get; set; }
    }
    public sealed class ClassicShellMenu
    {
        public ObservableCollection<ShellPage> MenuItems { get; } = new ObservableCollection<ShellPage>();
        public ObservableCollection<ShellPage> Mylists { get; } = new ObservableCollection<ShellPage>();
        public ObservableCollection<ShellPage> LocalMylists { get; } = new ObservableCollection<ShellPage>();
        public ClassicPageCommands PageManager { get; set; }
    }
    public sealed class ClassicLoginCommands { public ICommand LoginCommand { get; set; } }
    public sealed class ClassicShellState : INotifyPropertyChanged
    {
        public ClassicNotifyValue<bool> IsOpenPane { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsVisibleMenu { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<bool> ShowPageHeader { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<bool> IsTVModeEnable { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> CanGoBackNavigation { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<string> ServiceLevel { get; } = new ClassicNotifyValue<string> { Value = "WithoutLoggedIn" };
        public ClassicNotifyValue<string> SearchKeyword { get; } = new ClassicNotifyValue<string>();
        public ObservableCollection<string> SearchSuggestionWords { get; } = new ObservableCollection<string>();
        public ObservableCollection<ShellPage> PinItems { get; } = new ObservableCollection<ShellPage>();
        public ClassicShellMenu VideoMenu { get; } = new ClassicShellMenu();
        public ClassicShellMenu LiveMenu { get; } = new ClassicShellMenu();
        public ClassicPageCommands PageManager { get; } = new ClassicPageCommands();
        public ClassicLoginCommands NiconicoLoginService { get; } = new ClassicLoginCommands();
        public bool NowWorking => false;
        public string WorkTitle => "";
        public double WorkTotalCount => 1;
        public double WorkCount => 0;
        public string UserIconUrl => Modern.LoginSessionService.Current.Identity?.IconUrl;
        public string UserName => Modern.LoginSessionService.Current.Identity?.Nickname ?? "";
        public ICommand TogglePlayerFloatDisplayCommand => null;
        public ICommand OpenAccountInfoCommand { get; set; }
        public ICommand LogoutFromNiconicoCommand { get; set; }
        public ICommand OpenDebugPageCommand => null;
        public bool IsNeedFullScreenToggleHelp => false;
        public bool IsDebug => false;
        public ICommand TogglePaneOpenCommand { get; set; }
        public ICommand GoBackNavigationCommand { get; set; }
        public ICommand AddPinToCurrentPageCommand { get; set; }
        public ICommand ToggleFullScreenCommand { get; set; }
        public void RefreshAccount()
        {
            ServiceLevel.Value = Modern.LoginSessionService.Current.Identity == null ? "WithoutLoggedIn" : "LoggedIn";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UserName)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UserIconUrl)));
        }
        string titleText = "Hohoema";
        public string TitleText { get => titleText; set { titleText = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TitleText))); } }
        public event PropertyChangedEventHandler PropertyChanged;
    }
    public sealed partial class MenuNavigatePageBase : ContentControl
    {
        readonly Stack<Tuple<object, string>> history = new Stack<Tuple<object, string>>();
        readonly ClassicShellState model = new ClassicShellState();
        SplitView split;
        ContentPresenter presenter;
        object currentContent;
        int selectedIndex = -1;
        public ObservableCollection<ShellPage> Items { get; } = new ObservableCollection<ShellPage>();
        public event EventHandler<string> SearchRequested;
        public Func<bool> BackHandler { get; set; }
        public bool ReturnToCallerOnBack { get; set; }
        public void SetMenuVisible(bool visible) { model.IsVisibleMenu.Value = visible; }
        public void Navigate(string target)
        {
            if (target == "NextIntroduction")
            {
                string current = currentContent?.GetType().Name;
                target = current == "PrologueIntroductionPage" ? "NicoAccountIntroduction" : current == "NicoAccountIntroductionPage" ? "VideoCacheIntroduction" : current == "VideoCacheIntroductionPage" ? "EpilogueIntroduction" : "RankingCategoryList";
            }
            var page = Items.FirstOrDefault(p => p.PageType == target);
            if (page != null) SelectedIndex = Items.IndexOf(page);
        }
        public int SelectedIndex
        {
            get => selectedIndex;
            set { if (value < 0 || value >= Items.Count) return; ReturnToCallerOnBack = false; selectedIndex = value; ShowRootPage(); }
        }
        public MenuNavigatePageBase()
        {
            InitializeComponent(); DataContext = model;
            model.PageManager.OpenPageCommand = new ClassicCommand(async value =>
            {
                var page = value as ShellPage;
                if (value is ListViewItem) page = ((ListViewItem)value).Content as ShellPage;
                if (page == null) page = Items.FirstOrDefault(p => p.PageType == value?.ToString());
                if (page != null) SelectedIndex = Items.IndexOf(page);
                else await new ContentDialog { Title = "画面が未接続です", Content = "この画面は復元作業が必要です。", CloseButtonText = "閉じる" }.ShowAsync();
            });
            model.VideoMenu.PageManager = model.PageManager; model.LiveMenu.PageManager = model.PageManager;
            model.NiconicoLoginService.LoginCommand = new ClassicCommand(_ => { var page = Items.FirstOrDefault(p => p.PageType == "Login"); if (page != null) SelectedIndex = Items.IndexOf(page); return Task.CompletedTask; });
            model.TogglePaneOpenCommand = new ClassicCommand(_ => { model.IsOpenPane.Value = !model.IsOpenPane.Value; return Task.CompletedTask; });
            model.GoBackNavigationCommand = new ClassicCommand(_ => { GoBack(); return Task.CompletedTask; });
            model.ToggleFullScreenCommand = new ClassicSettingsState().ToggleFullScreenCommand;

            model.LogoutFromNiconicoCommand = new ClassicCommand(async _ =>
            {
                try { await Modern.LoginSessionService.Current.LogoutAsync(); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cookie logout failed: " + ex.GetType().Name); }
            });
            model.OpenAccountInfoCommand = new ClassicCommand(async _ =>
            {
                var identity = Modern.LoginSessionService.Current.Identity;
                if (identity == null) { Navigate("Login"); return; }
                var dialog = new ContentDialog {
                    Title = "アカウント情報", PrimaryButtonText = "閉じる", SecondaryButtonText = "ログイン設定",
                    Content = new TextBlock {
                        Text = identity.Nickname + "\nユーザーID " + identity.UserId + (identity.IsPremium ? "\nプレミアム会員" : "\n一般会員"),
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                if (await dialog.ShowAsync() == ContentDialogResult.Secondary) Navigate("Login");
            });
            Modern.LoginSessionService.Current.Changed += (s, e) => model.RefreshAccount();
            model.RefreshAccount();
            model.AddPinToCurrentPageCommand = new ClassicCommand(_ =>
            {
                if (selectedIndex >= 0 && !model.PinItems.Contains(Items[selectedIndex])) model.PinItems.Add(Items[selectedIndex]);
                PersistPins(); return Task.CompletedTask;
            });
            Items.CollectionChanged += (s, e) => RebuildMenus();
            model.PinItems.CollectionChanged += (s, e) => PersistPins();
            Loaded += (s, e) => { if (selectedIndex < 0 && Items.Count > 0) SelectedIndex = 0; SystemNavigationManager.GetForCurrentView().BackRequested += BackRequested; RestorePins(); WirePins(GetTemplateChild("PaneScrollableContentLayout") as DependencyObject); };
            Unloaded += (s, e) => SystemNavigationManager.GetForCurrentView().BackRequested -= BackRequested;
        }
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            split = GetTemplateChild("ContentSplitView") as SplitView;
            presenter = GetTemplateChild("ContentLayout") as ContentPresenter;
            if (presenter != null) presenter.Content = currentContent;
            var mobileSearch = GetTemplateChild("Mobile_SearchTextBox") as AutoSuggestBox;
            var searchButton = GetTemplateChild("Mobile_ShowSearchButton") as Button;
            if (searchButton != null && mobileSearch != null) searchButton.Click += (s, e) => { SetSearchOverlay(true); mobileSearch.Focus(FocusState.Programmatic); };
            if (mobileSearch != null) mobileSearch.LostFocus += (s, e) => CloseMobileSearch();
            var barrier = GetTemplateChild("Mobile_BarrierSearchTextBoxBorder") as Border;
            if (barrier != null && mobileSearch != null) barrier.Tapped += (s, e) => CloseMobileSearch();
        }
        void SetSearchOverlay(bool open)
        {
            foreach (var name in new[] { "Mobile_SearchTextBox", "Mobile_BlindSearchTextBoxBorder", "Mobile_BarrierSearchTextBoxBorder" })
            {
                var element = GetTemplateChild(name) as FrameworkElement;
                if (element != null) element.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        bool CloseMobileSearch()
        {
            var input = GetTemplateChild("Mobile_SearchTextBox") as AutoSuggestBox;
            bool wasOpen = input?.Visibility == Visibility.Visible;
            SetSearchOverlay(false);
            if (wasOpen)
            {
                (GetTemplateChild("Mobile_ShowSearchButton") as Button)?.Focus(FocusState.Programmatic);
                Windows.UI.ViewManagement.InputPane.GetForCurrentView().TryHide();
            }
            return wasOpen;
        }
        public void ShowContent(object content, string title)
        {
            ReturnToCallerOnBack = false;
            if (!ReferenceEquals(currentContent, content)) history.Push(Tuple.Create(currentContent, model.TitleText));
            Present(content, title); ClosePane(); UpdateBack();
        }
        public void ShowRootPage()
        {
            if (selectedIndex < 0) return;
            history.Clear(); var page = Items[selectedIndex]; Present(page.Content, page.Header); ClosePane(); UpdateBack();
        }
        void Present(object content, string title)
        {
            CloseMobileSearch(); currentContent = content;
            // The original player already owns its controls; the shell page
            // header would add a second toolbar labelled "視聴" above it.
            model.ShowPageHeader.Value = !(content is VideoPlayerPage) && !(content is LivePlayerPage);
            if (presenter != null) presenter.Content = content;
            model.TitleText = title;
        }
        void ClosePane() { if (split == null || split.DisplayMode == SplitViewDisplayMode.Overlay) model.IsOpenPane.Value = false; }
        void RebuildMenus()
        {
            model.VideoMenu.MenuItems.Clear(); model.LiveMenu.MenuItems.Clear();
            foreach (var page in Items)
            {
                if(page.RemovePinCommand==null)
                {
                    page.RemovePinCommand=new ClassicCommand(_=>{model.PinItems.Remove(page);return Task.CompletedTask;});
                    page.ChangeOverrideLabelCommand=new ClassicCommand(async _=>
                    {
                        var dialog=new Dialogs.TextInputDialog();dialog.Configure("ピンのタイトル変更",page.OverrideLabel??page.Header);
                        if(await dialog.ShowAsync()==ContentDialogResult.Primary){page.OverrideLabel=dialog.Model.Text.Value;PersistPins();}
                    });
                }
                if (page.PageType == "Login" || !page.ShowInMenu) continue;
                (page.IsLive ? model.LiveMenu : model.VideoMenu).MenuItems.Add(page);
            }
        }
        bool GoBack()
        {
            if (CloseMobileSearch()) return true;
            if (BackHandler?.Invoke() == true) return true;
            if (model.IsOpenPane.Value && split?.DisplayMode == SplitViewDisplayMode.Overlay) { model.IsOpenPane.Value = false; return true; }
            if (ReturnToCallerOnBack) { ReturnToCallerOnBack = false; return false; }
            if (history.Count > 0) { var previous = history.Pop(); Present(previous.Item1, previous.Item2); UpdateBack(); return true; }
            if (selectedIndex != 0) { SelectedIndex = 0; return true; }
            return false;
        }
        void UpdateBack() { model.CanGoBackNavigation.Value = history.Count > 0 || selectedIndex != 0; }
        void BackRequested(object sender, BackRequestedEventArgs args) { if (GoBack()) args.Handled = true; }
        void SearchTextBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
        {
            CloseMobileSearch();
            if (string.IsNullOrWhiteSpace(args.QueryText)) return;
            Windows.UI.ViewManagement.InputPane.GetForCurrentView().TryHide(); ClosePane();
            SearchRequested?.Invoke(this, args.QueryText.Trim());
        }
        void RestorePins()
        {
            var saved = ApplicationData.Current.LocalSettings.Values["Classic.UI.Pins"] as string;
            if (saved == null) return;
            Dictionary<string,string> labels=null;
            try{labels=JsonConvert.DeserializeObject<Dictionary<string,string>>(ApplicationData.Current.LocalSettings.Values["Classic.UI.PinLabels"] as string??"{}");}
            catch(JsonException){System.Diagnostics.Debug.WriteLine("Invalid pin labels ignored.");}
            foreach (var id in saved.Split('|')) { var page = Items.FirstOrDefault(p => p.PageType == id); if(page!=null&&labels!=null&&labels.ContainsKey(id))page.OverrideLabel=labels[id]; if (page != null && !model.PinItems.Contains(page)) model.PinItems.Add(page); }
        }
        void PersistPins()
        {
            ApplicationData.Current.LocalSettings.Values["Classic.UI.Pins"] = string.Join("|", model.PinItems.Select(p => p.PageType));
            ApplicationData.Current.LocalSettings.Values["Classic.UI.PinLabels"]=JsonConvert.SerializeObject(model.PinItems.ToDictionary(p=>p.PageType,p=>p.OverrideLabel));
        }
        void WirePins(DependencyObject root)
        {
            if(root==null)return;
            var list=root as ListView;
            if(list!=null&&ReferenceEquals(list.ItemsSource,model.PinItems))
            {
                list.ContainerContentChanging+=(s,e)=>{if(!e.InRecycleQueue)SetPinFlyout(e.ItemContainer,e.Item as ShellPage);};
                foreach(var item in list.Items)SetPinFlyout(list.ContainerFromItem(item) as ListViewItem,item as ShellPage);
            }
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)WirePins(VisualTreeHelper.GetChild(root,i));
        }
        static void SetPinFlyout(Windows.UI.Xaml.Controls.Primitives.SelectorItem container,ShellPage page)
        {if(container==null||page==null)return;var flyout=new MenuPinItemFlyout();foreach(var item in flyout.Items)item.DataContext=page;container.ContextFlyout=flyout;}
    }
}
