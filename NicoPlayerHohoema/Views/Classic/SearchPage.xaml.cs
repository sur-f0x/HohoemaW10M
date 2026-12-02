using System.Linq;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using NicoPlayerHohoema.Modern;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
namespace NicoPlayerHohoema.Views
{
    public sealed partial class ClassicSearchPage:Page
    {
        public ClassicSearchState Model {get;}=new ClassicSearchState();
        public event EventHandler SearchRequested;
        public ClassicSearchPage()
        {
            InitializeComponent();DataContext=Model;
            Model.Submitted+=()=>{Windows.UI.ViewManagement.InputPane.GetForCurrentView().TryHide();SearchRequested?.Invoke(this,EventArgs.Empty);};
            HistoryList.ContainerContentChanging+=(s,e)=>
            {
                if(e.InRecycleQueue)return;var item=e.Item as ClassicSearchHistory;if(item==null)return;
                var flyout=new SearchHistoryListItemFlyout();foreach(var entry in flyout.Items)entry.DataContext=item;
                e.ItemContainer.ContextFlyout=flyout;
            };
        }
        void SearchKeyDown(object sender,KeyRoutedEventArgs e){if(e.Key==Windows.System.VirtualKey.Enter){e.Handled=true;Model.Submit();}}
        void HistoryClicked(object sender,ItemClickEventArgs e){Model.SearchText.Value=((ClassicSearchHistory)e.ClickedItem).Keyword;Model.Submit();}
    }
    public sealed class ClassicNotifyValue<T>:INotifyPropertyChanged
    {
        T value;public T Value {get=>value;set{if(System.Collections.Generic.EqualityComparer<T>.Default.Equals(this.value,value))return;this.value=value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Value)));}}
        public event PropertyChangedEventHandler PropertyChanged;
    }
    public sealed class ClassicSearchHistory {public string Keyword {get;set;}public ICommand DeleteSearchHistoryItemCommand {get;set;}}
    public sealed class ClassicSearchOption {public string Label {get;set;}public override string ToString()=>Label;}
    public sealed class ClassicSearchOptions
    {
        public string Target {get;set;}="キーワード";
        public ClassicSearchOption[] VideoSearchOptionListItems {get;}=new[]{new ClassicSearchOption{Label="人気順"},new ClassicSearchOption{Label="投稿が新しい順"},new ClassicSearchOption{Label="再生数順"},new ClassicSearchOption{Label="コメント数順"}};
        public ClassicNotifyValue<ClassicSearchOption> SelectedSearchSort {get;}=new ClassicNotifyValue<ClassicSearchOption>();
        public ClassicSearchOption[] MylistSearchOptionListItems {get;}=new[]{new ClassicSearchOption{Label="更新が新しい順"},new ClassicSearchOption{Label="作成が新しい順"},new ClassicSearchOption{Label="登録動画数順"}};
        public ClassicSearchOption[] LiveSearchModeOptionListItems {get;}=new[]{new ClassicSearchOption{Label="放送中"},new ClassicSearchOption{Label="放送予定"},new ClassicSearchOption{Label="終了"}};
        public ClassicSearchOption[] LiveSearchProviderOptionListItems {get;}=new[]{new ClassicSearchOption{Label="ユーザー"},new ClassicSearchOption{Label="チャンネル"},new ClassicSearchOption{Label="公式"}};
        public ClassicSearchOption[] LiveSearchSortOptionListItems {get;}=LiveSortOptions();
        public static ClassicSearchOption[] LiveSortOptions()=>new[]{"開始が早い順","開始が新しい順","人気順","予約数が多い順","予約数が少ない順","来場者数が多い順","来場者数が少ない順","コメント数が多い順","コメント数が少ない順","レベルが高い順","レベルが低い順","開設が新しい順","開設が古い順"}.Select(label=>new ClassicSearchOption{Label=label}).ToArray();
        public ClassicNotifyValue<ClassicSearchOption> SelectedSearchMode {get;}=new ClassicNotifyValue<ClassicSearchOption>();
        public ClassicNotifyValue<ClassicSearchOption> SelectedProvider {get;}=new ClassicNotifyValue<ClassicSearchOption>();
        public ClassicSearchOptions(string target="キーワード")
        {Target=target;SelectedSearchSort.Value=target=="生放送"?LiveSearchSortOptionListItems[0]:target=="マイリスト"?MylistSearchOptionListItems[0]:VideoSearchOptionListItems[0];SelectedSearchMode.Value=LiveSearchModeOptionListItems[0];SelectedProvider.Value=LiveSearchProviderOptionListItems[0];}
    }
    public sealed class ClassicSearchState
    {
        public string[] TargetListItems {get;}=new[]{"キーワード","タグ","生放送","マイリスト"};
        public ClassicNotifyValue<string> SelectedTarget {get;}=new ClassicNotifyValue<string>{Value="キーワード"};
        public ClassicNotifyValue<string> SearchText {get;}=new ClassicNotifyValue<string>{Value=""};
        public ClassicNotifyValue<ClassicSearchOptions> SearchOptionVM {get;}=new ClassicNotifyValue<ClassicSearchOptions>{Value=new ClassicSearchOptions()};
        public ObservableCollection<ClassicSearchHistory> SearchHistoryItems {get;}=new ObservableCollection<ClassicSearchHistory>();
        readonly NiconicoDiagnostics.Core.SearchHistoryCollection history;
        const string HistoryKey = "Classic.SearchHistory.v1";
        public ICommand ClearSearchHistoryCommand { get; }
        public ICommand DoSearchCommand {get;}
        public event Action Submitted;
        public ClassicSearchState()
        {
            history = NiconicoDiagnostics.Core.SearchHistoryCollection.Parse(
                Windows.Storage.ApplicationData.Current.LocalSettings.Values[HistoryKey] as string);
            RefreshHistory();
            DoSearchCommand = new SearchCommand(Submit);
            ClearSearchHistoryCommand = new SearchCommand(() =>
            {
                history.Clear();
                RefreshHistory();
                SaveHistory();
            });
            SelectedTarget.PropertyChanged += (s, e) => SearchOptionVM.Value = new ClassicSearchOptions(SelectedTarget.Value);
        }
        public void RecordQuery(string query)
        {
            history.Add(query);
            RefreshHistory();
            SaveHistory();
        }
        void RefreshHistory()
        {
            SearchHistoryItems.Clear();
            foreach (var query in history.Items)
            {
                var entry = new ClassicSearchHistory { Keyword = query };
                entry.DeleteSearchHistoryItemCommand = new SearchCommand(() =>
                {
                    history.Remove(query);
                    RefreshHistory();
                    SaveHistory();
                });
                SearchHistoryItems.Add(entry);
            }
        }
        void SaveHistory()
        {
            try { Windows.Storage.ApplicationData.Current.LocalSettings.Values[HistoryKey] = history.ToJson(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Search history save failed: " + ex.GetType().Name); }
        }
        public void Submit()
        {
            if (string.IsNullOrWhiteSpace(SearchText.Value)) return;
            RecordQuery(SearchText.Value);
            Submitted?.Invoke();
        }
        sealed class SearchCommand:ICommand
        {
            readonly Action run;public SearchCommand(Action run){this.run=run;}public bool CanExecute(object p)=>true;public void Execute(object p)=>run();
            public event EventHandler CanExecuteChanged {add{}remove{}}
        }
    }
}
namespace NicoPlayerHohoema.Views.TemplateSelector
{
    public sealed class SearchTargetContentTemplateSelector:DataTemplateSelector
    {
        public DataTemplate Video {get;set;}public DataTemplate Mylist {get;set;}public DataTemplate LiveVideo {get;set;}
        protected override DataTemplate SelectTemplateCore(object item,DependencyObject container)
        {var options=item as NicoPlayerHohoema.Views.ClassicSearchOptions;return options?.Target=="生放送"?LiveVideo:options?.Target=="マイリスト"?Mylist:Video;}
    }
}
namespace NicoPlayerHohoema.Modern
{
    public sealed class ClassicTextConverter:Windows.UI.Xaml.Data.IValueConverter
    {
        public object Convert(object value,Type type,object parameter,string language)
        {var text=value?.ToString()??"";return text=="WithoutLoggedIn"?"未ログイン":text=="Search"?"検索":text;}
        public object ConvertBack(object value,Type type,object parameter,string language)=>value;
    }
}

