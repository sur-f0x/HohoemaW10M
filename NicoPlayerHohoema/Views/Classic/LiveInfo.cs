using System;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicLiveInfoVideo
    {
        public LiveWatchInfo Info {get;set;}
        public string Title=>Info.Title;
        public string Description=>System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(Info.Description??"","<[^>]*>",""));
        public string ThumbnailUrl=>Info.Thumbnail;
        public Visibility HasThumbnailUrl=>string.IsNullOrEmpty(ThumbnailUrl)?Visibility.Collapsed:Visibility.Visible;
        public string Id=>Info.Id;
        public string ProviderType=>string.Equals(Info.ProviderType,"channel",StringComparison.OrdinalIgnoreCase)?"Channel":string.Equals(Info.ProviderType,"official",StringComparison.OrdinalIgnoreCase)?"Official":"User";
        public string CurrentStatus=>Info.Status=="ENDED"?"Closed":Info.Status=="ON_AIR"?"OnAir":"ComingSoon";
        public bool TimeshiftEnabled=>false;
    }
    public sealed class ClassicLiveInfoData
    {
        public ClassicLiveInfoVideo Video {get;set;}
        public ClassicLiveInfoChannel Channel {get;set;}
    }
    public sealed class ClassicLiveInfoChannel
    {
        public string Name {get;set;}
        public string Description=>"";
        public string Thumbnail=>null;
        public string UserCount=>"—";
        public string Level=>"—";
    }
    public sealed class ClassicLiveInfoState
    {
        public ClassicLiveInfoData LiveInfo {get;set;}
        public ClassicNotifyValue<bool> IsLiveInfoLoaded {get;}=new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsTsPreserved {get;}=new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsPremiumAccount {get;}=new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsLoggedIn {get;}=new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<Visibility> IsShowOpenLiveContentButton {get;}=new ClassicNotifyValue<Visibility>{Value=Visibility.Visible};
        public ClassicNotifyValue<Visibility> IsShowAddTimeshiftButton {get;}=new ClassicNotifyValue<Visibility>{Value=Visibility.Collapsed};
        public ClassicNotifyValue<Visibility> IsShowDeleteTimeshiftButton {get;}=new ClassicNotifyValue<Visibility>{Value=Visibility.Collapsed};
        public Uri HtmlDescription=>null;
        public ClassicPlaylistCommands HohoemaPlaylist {get;}=new ClassicPlaylistCommands();
        public object[] DescriptionHyperlinkItems {get;}=new object[0];
        public object ExpiredTime=>null;
    }
    public sealed partial class LiveInfomationPage:Page
    {
        public LiveInfomationPage(){InitializeComponent();var state=new ClassicLiveInfoState{LiveInfo=new ClassicLiveInfoData{Video=new ClassicLiveInfoVideo{Info=new LiveWatchInfo{Title="生放送を選択してください",Description="生放送検索またはフォロー新着から放送を開いてください。"}},Channel=new ClassicLiveInfoChannel()}};state.IsLiveInfoLoaded.Value=true;state.IsShowOpenLiveContentButton.Value=Visibility.Collapsed;DataContext=state;}
        internal LiveInfomationPage(LiveWatchInfo info,Func<string,Task> open):this()
        {
            var state=new ClassicLiveInfoState { LiveInfo=new ClassicLiveInfoData { Video=new ClassicLiveInfoVideo{Info=info},Channel=new ClassicLiveInfoChannel{Name=info.Owner} } };
            state.HohoemaPlaylist.PlayCommand=new ClassicCommand(_=>open(info.Id));state.IsLiveInfoLoaded.Value=true;
            state.IsLoggedIn.Value=Modern.LoginSessionService.Current.Identity!=null;
            DataContext=state;
        }
    }
}
