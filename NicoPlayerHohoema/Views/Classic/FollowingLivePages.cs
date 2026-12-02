using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Modern;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicActivityItem : ClassicVideoItem
    {
        public FollowingActivity Activity { get; set; }
        public string ItemTopic => Activity.Actor + " / " + Activity.Message;
        public bool IsLive => Activity.IsLive;
    }
    public sealed class ClassicActivityType
    {
        public string Key { get; set; }
        public string Label { get; set; }
    }
    public sealed class ClassicActivityState : ClassicVideoListState
    {
        public ClassicActivityType[] ActivityTypes { get; } = {
            new ClassicActivityType { Key="publish", Label="コンテンツ投稿" },
            new ClassicActivityType { Key="video", Label="動画" },
            new ClassicActivityType { Key="short_video", Label="ショート動画" },
            new ClassicActivityType { Key="live", Label="生放送" },
            new ClassicActivityType { Key="all", Label="すべて" }
        };
        public ClassicNotifyValue<ClassicActivityType> SelectedType { get; } = new ClassicNotifyValue<ClassicActivityType>();
    }
    public sealed partial class NicoRepoPage
    {
        public ClassicActivityState Model { get; } = new ClassicActivityState();
        CancellationTokenSource request;
        string cursor, actorType, actorId;
        int generation;
        bool visible;
        readonly Func<string,Task> playVideo, playLive;
        public NicoRepoPage() : this(null,null) { }
        internal NicoRepoPage(Func<string,Task> video, Func<string,Task> live)
        {
            playVideo=video;playLive=live; InitializeComponent();
            Model.SelectedType.Value=Model.ActivityTypes[0];
            Model.RefreshCommand=new ClassicCommand(_=>LoadAsync(false));
            Model.MoreCommand=new ClassicCommand(_=>LoadAsync(true));
            Model.HohoemaPlaylist.PlayCommand=new ClassicCommand(async value=>{
                var item=value as ClassicActivityItem; if(item==null)return;
                var action=item.IsLive?playLive:playVideo;if(action!=null)await action(item.Video.Id);
            });
            ClassicPageWiring.List(this,ItemsList,ScrollToTopButton,Model);
            NoTimelineItemsLayout.IsHitTestVisible=false;
            Model.SelectedType.PropertyChanged+=async(s,e)=>{if(visible&&Model.SelectedType.Value!=null)await LoadAsync(false);};
            Loaded+=async(s,e)=>{visible=true;await LoadAsync(false);};
            Unloaded+=(s,e)=>{visible=false;generation++;request?.Cancel();};
            LoginSessionService.Current.Changed+=SessionChanged;
            ItemsList.ContainerContentChanging+=(s,e)=>{
                if(e.InRecycleQueue)return;var item=e.Item as ClassicActivityItem;if(item==null)return;
                var flyout=new MenuFlyout();
                flyout.Items.Add(new MenuFlyoutItem {Text="開く",Command=new ClassicCommand(_=>item.IsLive?(playLive?.Invoke(item.Video.Id)??Task.CompletedTask):(playVideo?.Invoke(item.Video.Id)??Task.CompletedTask))});
                flyout.Items.Add(new MenuFlyoutItem {Text="この投稿者の新着",Command=new ClassicCommand(async _=>{
                    if(item.Activity.ActorType!="user"&&item.Activity.ActorType!="channel")return;
                    actorType=item.Activity.ActorType=="user"?"users":"channels";actorId=item.Activity.ActorId;await LoadAsync(false);
                })});
                flyout.Items.Add(new MenuFlyoutItem {Text="すべてのフォロー新着",Command=new ClassicCommand(async _=>{actorId=null;actorType=null;await LoadAsync(false);})});
                e.ItemContainer.ContextFlyout=flyout;
            };
        }
        async void SessionChanged(object sender,EventArgs e)
        {
            generation++;request?.Cancel();actorId=null;actorType=null;cursor=null;
            Model.IncrementalLoadingItems.Clear();Model.HasNext=false;Model.HasItem.Value=false;
            if(visible)await LoadAsync(false);
        }
        async Task LoadAsync(bool more)
        {
            if(more&&!Model.HasNext)return;
            request?.Cancel();var cts=new CancellationTokenSource();request=cts;int version=++generation,revision=LoginSessionService.Current.Revision;
            try {
                if(!more){cursor=null;Model.IncrementalLoadingItems.Clear();Model.HasItem.Value=false;Model.HasNext=false;}
                if(LoginSessionService.Current.Identity==null){Model.Status="ログインするとフォロー新着を表示できます。";return;}
                Model.Status="フォロー新着を読み込み中…";
                using(var api=new NiconicoApiClient()){
                    var page=await new FollowingActivityService(api).GetAsync(Model.SelectedType.Value?.Key??"publish",more?cursor:null,actorType,actorId,cts.Token);
                    if(cts.IsCancellationRequested||version!=generation||revision!=LoginSessionService.Current.Revision)return;
                    foreach(var activity in page.Items){
                        if(Model.IncrementalLoadingItems.OfType<ClassicActivityItem>().Any(x=>x.Activity.Id==activity.Id))continue;
                        Model.IncrementalLoadingItems.Add(new ClassicActivityItem { Activity=activity,Video=activity.Video });
                    }
                    Model.HasNext=!string.IsNullOrEmpty(page.NextCursor)&&page.NextCursor!=cursor;cursor=page.NextCursor;
                    Model.HasItem.Value=Model.IncrementalLoadingItems.Count>0;
                    Model.Status=Model.HasItem.Value?Model.IncrementalLoadingItems.Count+"件":"表示可能なフォロー新着がありません。";
                }
            } catch(OperationCanceledException) { }
            catch(Exception ex){if(version==generation){Model.Status="フォロー新着を取得できませんでした。ログイン状態を確認し、更新してください。";System.Diagnostics.Debug.WriteLine("Following activity failed: "+ex.GetType().Name);}}
            finally{if(ReferenceEquals(request,cts))request=null;cts.Dispose();}
        }
    }
    public sealed class ClassicLiveItem
    {
        public LiveSummary Live { get; set; }
        public string LiveId=>Live.Id;
        public string LiveTitle=>Live.Title;
        public string ChannelThumbnail=>Live.Thumbnail;
        public long ViewCounter=>Live.Views;
        public long CommentCount=>Live.Comments;
        public string DurationText=>Live.Owner;
        public string[] Elements=>new[]{Live.Status=="ON_AIR"?"Status_Start":Live.Status=="ENDED"?"Status_Closed":"Status_Pending"};
    }
    public sealed class ClassicLiveSearchState : ClassicVideoListState
    {
        public new string[] SearchTargets {get;}={"生放送"};
        public ClassicSearchOption[] LiveSearchSortOptionListItems {get;}=ClassicSearchOptions.LiveSortOptions();
        public ClassicSearchOption[] LiveSearchModeOptionListItems {get;}=new ClassicSearchOptions().LiveSearchModeOptionListItems;
        public ClassicSearchOption[] LiveSearchProviderOptionListItems {get;}=new ClassicSearchOptions().LiveSearchProviderOptionListItems;
        public ClassicNotifyValue<ClassicSearchOption> SelectedSearchMode {get;}=new ClassicNotifyValue<ClassicSearchOption>();
        public ClassicNotifyValue<ClassicSearchOption> SelectedProvider {get;}=new ClassicNotifyValue<ClassicSearchOption>();
        public ObservableCollection<ClassicLiveItem> Lives {get;}=new ObservableCollection<ClassicLiveItem>();
    }
    public sealed partial class SearchResultLivePage
    {
        public ClassicLiveSearchState Model {get;}=new ClassicLiveSearchState();
        string keyword;int page,generation;bool configuring,visible;CancellationTokenSource request;
        Func<string,Task> open;
        public SearchResultLivePage(){InitializeComponent();}
        internal SearchResultLivePage(string keyword,ClassicSearchOptions options,Func<string,Task> play):this()
        {
            this.keyword=keyword;open=play;configuring=true;
            Model.SelectedSearchTarget.Value="生放送";
            Model.SelectedSearchSort.Value=Model.LiveSearchSortOptionListItems[Math.Max(0,Array.IndexOf(options.LiveSearchSortOptionListItems,options.SelectedSearchSort.Value))];
            Model.SelectedSearchMode.Value=Model.LiveSearchModeOptionListItems[Math.Max(0,Array.IndexOf(options.LiveSearchModeOptionListItems,options.SelectedSearchMode.Value))];
            Model.SelectedProvider.Value=Model.LiveSearchProviderOptionListItems[Math.Max(0,Array.IndexOf(options.LiveSearchProviderOptionListItems,options.SelectedProvider.Value))];
            Model.RefreshCommand=new ClassicCommand(_=>LoadAsync(false));Model.MoreCommand=new ClassicCommand(_=>LoadAsync(true));
            Model.HohoemaPlaylist.PlayCommand=new ClassicCommand(value=>open(((ClassicLiveItem)value).LiveId));
            ClassicPageWiring.List(this,ItemsList,ScrollToTopButton,Model);ItemsList.ItemsSource=Model.Lives;
            Model.SelectedSearchSort.PropertyChanged+=async(s,e)=>{if(!configuring&&visible)await LoadAsync(false);};
            Model.SelectedSearchMode.PropertyChanged+=async(s,e)=>{if(!configuring&&visible)await LoadAsync(false);};
            Model.SelectedProvider.PropertyChanged+=async(s,e)=>{if(!configuring&&visible)await LoadAsync(false);};
            Loaded+=async(s,e)=>{visible=true;await LoadAsync(false);};Unloaded+=(s,e)=>{visible=false;generation++;request?.Cancel();};configuring=false;
        }
        async Task LoadAsync(bool more)
        {
            if(more&&!Model.HasNext)return;
            request?.Cancel();var cts=new CancellationTokenSource();request=cts;int version=++generation;
            try {
                if(!more){page=0;Model.Lives.Clear();Model.HasNext=false;}
                Model.Status="生放送を検索中…";
                int sort=Math.Max(0,Array.IndexOf(Model.LiveSearchSortOptionListItems,Model.SelectedSearchSort.Value));
                int mode=Math.Max(0,Array.IndexOf(Model.LiveSearchModeOptionListItems,Model.SelectedSearchMode.Value));
                int provider=Math.Max(0,Array.IndexOf(Model.LiveSearchProviderOptionListItems,Model.SelectedProvider.Value));
                Model.SearchOptionText=keyword+" / "+Model.LiveSearchModeOptionListItems[mode].Label+" / "+Model.LiveSearchSortOptionListItems[sort].Label;
                using(var api=new NiconicoApiClient()){
                    var result=await new LiveService(api).SearchAsync(keyword,page+1,new[]{"onAir","released","ended"}[mode],LiveService.Sorts[sort],new[]{"community","channel","official"}[provider],cts.Token);
                    if(cts.IsCancellationRequested||version!=generation)return;
                    foreach(var item in result.Items)if(!Model.Lives.Any(x=>x.LiveId==item.Id))Model.Lives.Add(new ClassicLiveItem{Live=item});
                    page++;Model.HasNext=result.HasNext;Model.Status=result.Total+"件中 "+Model.Lives.Count+"件";
                }
            }catch(OperationCanceledException){}
            catch(Exception ex){if(version==generation){Model.Status="生放送の検索に失敗しました。更新してください。";System.Diagnostics.Debug.WriteLine("Live search failed: "+ex.GetType().Name);}}
            finally{if(ReferenceEquals(request,cts))request=null;cts.Dispose();}
        }
    }
}
