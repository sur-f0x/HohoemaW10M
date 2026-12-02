using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Modern;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;

namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicCommand : ICommand
    {
        readonly Func<object, Task> run;
        bool busy;
        public ClassicCommand(Func<object, Task> run) { this.run = run; }
        public bool CanExecute(object value) => !busy;
        public async void Execute(object value)
        {
            if (busy) return;
            busy = true; CanExecuteChanged?.Invoke(this, EventArgs.Empty);
            try { await run(value); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Classic UI action failed: " + ex); }
            finally { busy = false; CanExecuteChanged?.Invoke(this, EventArgs.Empty); }
        }
        public event EventHandler CanExecuteChanged;
    }
    public static class ClassicList
    {
        public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached("Command", typeof(ICommand), typeof(ClassicList), new PropertyMetadata(null, Changed));
        public static ICommand GetCommand(DependencyObject value) => (ICommand)value.GetValue(CommandProperty);
        public static void SetCommand(DependencyObject value, ICommand command) => value.SetValue(CommandProperty, command);
        static void Changed(DependencyObject value, DependencyPropertyChangedEventArgs args)
        {
            var list = value as ListViewBase;
            if (list == null) return;
            list.ItemClick -= Clicked;
            if (args.NewValue != null) list.ItemClick += Clicked;
        }
        static void Clicked(object sender, ItemClickEventArgs args)
        {
            var command = GetCommand((DependencyObject)sender);
            if (command?.CanExecute(args.ClickedItem) == true) command.Execute(args.ClickedItem);
        }
    }
    public sealed class ClassicCacheQuality
    {
        public string Quality { get; set; }
        public ClassicNotifyValue<bool> IsCacheDownloading { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsCached { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<int> ProgressPercent { get; } = new ClassicNotifyValue<int>();
        public ClassicNotifyValue<string> CacheState { get; } = new ClassicNotifyValue<string>();
    }
    public class ClassicVideoItem : INotifyPropertyChanged
    {
        VideoSummary video;
        public VideoSummary Video { get => video; set { video = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty)); } }
        public event PropertyChangedEventHandler PropertyChanged;
        public string Label => Video.Title;
        public bool HasTitle => !string.IsNullOrEmpty(Label);
        public string FirstImageUrl => Video.Thumbnail;
        public bool HasImageUrl => !string.IsNullOrEmpty(FirstImageUrl);
        public bool HasImageCaption => false;
        public string ImageCaption => string.Empty;
        public string RecommendSourceTag => string.Empty;
        public string InvisibleDescription => string.Empty;
        public bool IsVisible => true;
        public Color ThemeColor => Colors.Transparent;
        public string OptionText => Video.Id;
        public string Description => Video.Counts;
        public ObservableCollection<ClassicCacheQuality> CachedQualityVideos { get; } = new ObservableCollection<ClassicCacheQuality>();
        public int Rank { get; set; }
        public ICommand PlayCommand { get; set; }
        public ICommand SaveCommand { get; set; }
        public ICommand RemoveHistoryCommand { get; set; }
        string cacheRequestTime;
        public string CacheRequestTime { get => cacheRequestTime; set { cacheRequestTime = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CacheRequestTime))); } }
    }
    public sealed class ClassicPageCommands
    {
        public ICommand OpenPageCommand { get; set; }
        public ICommand OpenContentOwnerPageCommand { get; set; }
        public ICommand OpenVideoListPageCommand { get; set; }
    }
    public sealed class ClassicPlaylistCommands
    {
        public ICommand PlayCommand { get; set; }
    }
    public class ClassicVideoListState : INotifyPropertyChanged
    {
        public ObservableCollection<ClassicVideoItem> IncrementalLoadingItems { get; } = new ObservableCollection<ClassicVideoItem>();
        // The original history XAML names the same list Histories.
        public ObservableCollection<ClassicVideoItem> Histories => IncrementalLoadingItems;
        public ClassicPlaylistCommands HohoemaPlaylist { get; } = new ClassicPlaylistCommands();
        public ClassicPageCommands PageManager { get; } = new ClassicPageCommands();
        public ClassicNotifyValue<bool> CanChangeSort { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<bool> HasItem { get; } = new ClassicNotifyValue<bool>();
        public string[] SearchTargets { get; } = { "キーワード", "タグ" };
        public ClassicNotifyValue<string> SelectedSearchTarget { get; } = new ClassicNotifyValue<string>();
        public ClassicSearchOption[] VideoSearchOptionListItems { get; } = new ClassicSearchOptions().VideoSearchOptionListItems;
        public ClassicNotifyValue<ClassicSearchOption> SelectedSearchSort { get; } = new ClassicNotifyValue<ClassicSearchOption>();
        public string[] RankingTimeSpanItems { get; } = { "毎時", "24時間", "週間", "月間", "合計" };
        public string[] RankingTargetItems { get; } = { "人気順" };
        public ClassicNotifyValue<string> SelectedRankingTarget { get; } = new ClassicNotifyValue<string> { Value = "人気順" };
        public ClassicNotifyValue<string> SelectedRankingTimeSpan { get; } = new ClassicNotifyValue<string> { Value = "24時間" };
        string status, searchOptionText;
        bool hasNext;
        public string Status { get => status; set { status = value; Changed(nameof(Status)); } }
        public bool HasNext { get => hasNext; set { hasNext = value; Changed(nameof(HasNext)); } }
        public string SearchOptionText { get => searchOptionText; set { searchOptionText = value; Changed(nameof(SearchOptionText)); } }
        public ICommand RefreshCommand { get; set; }
        public ICommand MoreCommand { get; set; }
        public ICommand RemoveAllHistoryCommand { get; set; }
        public Func<string, Task> RemoveHistory { get; set; }
        public ICommand ChangeSearchTargetCommand { get; set; }
        public string UserName { get; set; }
        bool ownerVideoPrivate;
        public bool IsOwnerVideoPrivate { get => ownerVideoPrivate; set { ownerVideoPrivate = value; Changed(nameof(IsOwnerVideoPrivate)); } }
        public object[] RecommendSourceTags { get; } = new object[0];
        public ICommand OpenVideoOwnerUserPageCommand { get; set; }
        public ICommand CreateSubscriptionGroupCommand => null;
        public object SubscriptionSource => null;
        public event PropertyChangedEventHandler PropertyChanged;
        protected void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        public void Synchronize(System.Collections.Generic.IEnumerable<VideoSummary> videos, Func<string, Task> play, Func<VideoSummary, Task<bool>> save)
        {
            var snapshot = videos.Where(ClassicSettingsState.AllowsVideo).ToList();
            // CollectionChanged arrives once per appended video. Keep existing
            // containers when the source is an extension of the current list.
            bool extends = snapshot.Count >= IncrementalLoadingItems.Count &&
                IncrementalLoadingItems.Select(item => item.Video)
                    .SequenceEqual(snapshot.Take(IncrementalLoadingItems.Count));
            if (!extends) IncrementalLoadingItems.Clear();
            foreach (var video in snapshot.Skip(IncrementalLoadingItems.Count))
            {
                var item = new ClassicVideoItem { Video = video, Rank = IncrementalLoadingItems.Count + 1 };
                item.PlayCommand = new ClassicCommand(_ => play(video.Id));
                item.SaveCommand = new ClassicCommand(async _ => { if (save != null) Status = await save(video) ? "あとで見るに保存しました。" : "保存できませんでした。"; });
                if (RemoveHistory != null) item.RemoveHistoryCommand = new ClassicCommand(_ => RemoveHistory(video.Id));
                IncrementalLoadingItems.Add(item);
            }
            HasItem.Value = IncrementalLoadingItems.Count > 0;
        }
        public ClassicVideoListState()
        {
            HohoemaPlaylist.PlayCommand = new ClassicCommand(async value => { var item = value as ClassicVideoItem; if (item?.PlayCommand?.CanExecute(null) == true) item.PlayCommand.Execute(null); await Task.CompletedTask; });
        }
    }
    public static class ClassicPageWiring
    {
        public static void List(Page page, ListViewBase list, ButtonBase top, ClassicVideoListState state)
        {
            page.DataContext = state;
            if (top != null) top.Click += (sender, args) => { if (list.Items.Count > 0) list.ScrollIntoView(list.Items[0]); };
            var footer = new StackPanel { Margin = new Thickness(16) };
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            status.SetBinding(TextBlock.TextProperty, new Binding { Path = new PropertyPath("Status") });
            var more = new Button { Content = "さらに読み込む" };
            more.SetBinding(Button.CommandProperty, new Binding { Path = new PropertyPath("MoreCommand") });
            more.SetBinding(UIElement.VisibilityProperty, new Binding { Path = new PropertyPath("HasNext"), Converter = new BooleanVisibilityConverter() });
            footer.Children.Add(status); footer.Children.Add(more); list.Footer = footer;
            list.Loaded += (sender, args) => AttachFlyouts(list);
            list.ContainerContentChanging += (sender, args) =>
            {
                var item = args.Item as ClassicVideoItem;
                if (item == null || args.InRecycleQueue) return;
                var flyout = new MenuFlyout { Items = {
                    new MenuFlyoutItem { Text = "再生", Command = item.PlayCommand },
                    new MenuFlyoutItem { Text = "あとで見る", Command = item.SaveCommand }
                }};
                AccountMylistActions.Attach(flyout, item.Video, message => state.Status = message);
                flyout.Items.Add(new MenuFlyoutSeparator());
                flyout.Items.Add(new MenuFlyoutItem { Text = "キャッシュ取得", Command = new ClassicCommand(_ => OfflineCacheService.Current.SaveAsync(item.Video.Id)) });
                flyout.Items.Add(new MenuFlyoutItem { Text = "キャッシュ削除", Command = new ClassicCommand(async _ => {
                    var cache = OfflineCacheService.Current;
                    if (cache.ActiveId == item.Video.Id) cache.Cancel();
                    await cache.DeleteAsync(item.Video.Id); state.Status = cache.Status;
                }) });
                if (item.RemoveHistoryCommand != null)
                    flyout.Items.Add(new MenuFlyoutItem { Text = "履歴から削除", Command = item.RemoveHistoryCommand });
                args.ItemContainer.ContextFlyout = flyout;
            };
        }
        static void AttachFlyouts(DependencyObject root)
        {
            var button = root as ButtonBase;
            if (button != null && FlyoutBase.GetAttachedFlyout(button) != null)
                button.Click += (s, e) => FlyoutBase.ShowAttachedFlyout((FrameworkElement)s);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) AttachFlyouts(VisualTreeHelper.GetChild(root, i));
        }
    }
    public sealed partial class SearchResultKeywordPage : Page
    {
        public ClassicVideoListState Model { get; } = new ClassicVideoListState();
        public SearchResultKeywordPage() { InitializeComponent(); ClassicPageWiring.List(this, ItemsList, ScrollToTopButton, Model); }
    }
    public sealed partial class SearchResultTagPage : Page
    {
        public ClassicVideoListState Model { get; } = new ClassicVideoListState();
        public SearchResultTagPage() { InitializeComponent(); ClassicPageWiring.List(this, ItemsList, ScrollToTopButton, Model); }
    }
    public sealed partial class RankingCategoryPage : Page
    {
        public ClassicVideoListState Model { get; } = new ClassicVideoListState();
        public RankingCategoryPage() { InitializeComponent(); ClassicPageWiring.List(this, ItemsList, ScrollToTopButton, Model); }
    }
    public sealed partial class WatchHistoryPage : Page
    {
        public ClassicVideoListState Model { get; } = new ClassicVideoListState();
        public WatchHistoryPage() { InitializeComponent(); ClassicPageWiring.List(this, ItemsList, ScrollToTopButton, Model); }
    }
    public sealed partial class VideoInfoControl : UserControl { public VideoInfoControl() { InitializeComponent(); } }
    public sealed partial class RankingCategoryListPage : Page
    {
        public RankingCategoryListPage()
        {
            InitializeComponent();
            ContentLayoutRoot.SizeChanged += (s, e) => FitGroups();
            HeaderLayout.SizeChanged += (s, e) => FitGroups();
        }
        void FitGroups()
        {
            // Constrain the original wrapping columns from the outer viewport.
            // The content height never feeds back into this calculation.
            CategoryGroups.Height = Math.Max(1, ContentLayoutRoot.ActualHeight - HeaderLayout.ActualHeight - 16);
        }
    }
}
namespace NicoPlayerHohoema.Views.Controls
{
    public sealed partial class RankingCategoryListItem : UserControl { public RankingCategoryListItem() { InitializeComponent(); } }
}
namespace NicoPlayerHohoema.Views.HohoemaListItem
{
    public sealed partial class HohoemaListItemVideo : UserControl { public HohoemaListItemVideo() { InitializeComponent(); } }
}
namespace NicoPlayerHohoema.Views.StateTrigger
{
    public sealed class EqualConditionStateTrigger : StateTriggerBase
    {
        public static readonly DependencyProperty ConditionProperty = DependencyProperty.Register(nameof(Condition), typeof(object), typeof(EqualConditionStateTrigger), new PropertyMetadata(null, Changed));
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(object), typeof(EqualConditionStateTrigger), new PropertyMetadata(null, Changed));
        public static readonly DependencyProperty InvertedProperty = DependencyProperty.Register(nameof(Inverted), typeof(bool), typeof(EqualConditionStateTrigger), new PropertyMetadata(false, Changed));
        public object Condition { get => GetValue(ConditionProperty); set => SetValue(ConditionProperty, value); }
        public object Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public bool Inverted { get => (bool)GetValue(InvertedProperty); set => SetValue(InvertedProperty, value); }
        static void Changed(DependencyObject value, DependencyPropertyChangedEventArgs args)
        { var trigger = (EqualConditionStateTrigger)value; trigger.SetActive(string.Equals(trigger.Condition?.ToString(), trigger.Value?.ToString(), StringComparison.OrdinalIgnoreCase) != trigger.Inverted); }
    }
}
namespace NicoPlayerHohoema.Views.TemplateSelector
{
    public sealed class NicoVideoCacheQualityTemplateSelector : DataTemplateSelector
    {
        public DataTemplate UnknownTemplate { get; set; }
        public DataTemplate DefaultTemplate { get; set; }
        protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) => item == null ? UnknownTemplate : DefaultTemplate;
    }
}
namespace NicoPlayerHohoema.Modern
{
    public sealed class ClassicVisibilityConverter : IValueConverter
    {
        public string Mode { get; set; }
        public object Convert(object value, Type type, object parameter, string language)
        {
            bool visible;
            if (Mode == "NotNull" || Mode == "Null") visible = (value != null && !(value is string && string.IsNullOrEmpty((string)value))) == (Mode == "NotNull");
            else if (Mode == "Collection" || Mode == "EmptyCollection")
            {
                var items = value as System.Collections.IEnumerable;
                bool any = false;
                if (items != null) { var iterator = items.GetEnumerator(); try { any = iterator.MoveNext(); } finally { (iterator as IDisposable)?.Dispose(); } }
                visible = any == (Mode == "Collection");
            }
            else visible = !(value is bool && (bool)value);
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }
        public object ConvertBack(object value, Type type, object parameter, string language) => throw new NotSupportedException();
    }
}
