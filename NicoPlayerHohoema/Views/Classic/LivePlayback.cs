using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Modern;
using Newtonsoft.Json.Linq;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.Streaming.Adaptive;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicLivePlayerState : ClassicPlayerState
    {
        public ClassicPageCommands PageManager {get;}=new ClassicPageCommands();
        public string LiveTitle {get=>VideoTitle;set{VideoTitle=value;Changed(nameof(LiveTitle));}}
        public ClassicNotifyValue<bool> NowConnecting {get;}=new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> CanRefresh {get;}=new ClassicNotifyValue<bool>{Value=true};
        public ClassicNotifyValue<bool> IsWatchWithTimeshift {get;}=new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsLowLatency {get;}=new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<string> PermanentDisplayText {get;}=new ClassicNotifyValue<string>{Value="生放送を選択してください。"};
        public ClassicNotifyValue<string> CurrentQuality {get;}=new ClassicNotifyValue<string>();
        public ClassicNotifyValue<long> WatchCount {get;}=new ClassicNotifyValue<long>();
        public ClassicNotifyValue<long> CommentCount {get;}=new ClassicNotifyValue<long>();
        public ClassicNotifyValue<object> BroadcasterLiveOperationCommand {get;}=new ClassicNotifyValue<object>();
        public ClassicNotifyValue<object> OperaterLiveOperationCommand {get;}=new ClassicNotifyValue<object>();
        public ClassicNotifyValue<object> PressLiveOperationCommand {get;}=new ClassicNotifyValue<object>();
        public string RoomName=>null;
        public string LiveStatusType=>"OnAir";
        public TimeSpan LiveElapsedTime {get;set;}
        public System.Windows.Input.ICommand RefreshCommand {get;set;}
        public void NotifyTime()=>Changed(nameof(LiveElapsedTime));
    }
    public sealed partial class LivePlayerPage
    {
        public ClassicLivePlayerState Model {get;}=new ClassicLivePlayerState();
        readonly MediaPlayer livePlayer=new MediaPlayer {AutoPlay=true};
        readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        LiveWatchConnection connection; CancellationTokenSource request;
        MediaSource source;AdaptiveMediaSource adaptive;LiveDeliveryHttp deliveryHttp;ManagedLiveHls managed;
        int generation,reconnects;string id;bool visible;
        public event EventHandler CloseRequested;
        public event EventHandler<bool> FullScreenChanged;
        public event EventHandler<LiveWatchInfo> InfoRequested;
        LiveWatchInfo info;
        public LiveWatchInfo CurrentInfo=>info;
        void InitializeLive()
        {
            RequestedTheme=ElementTheme.Dark;
            Model.TogglePlayPauseCommand=new ClassicCommand(_=>{if(livePlayer.PlaybackSession.PlaybackState==MediaPlaybackState.Playing)livePlayer.Pause();else if(source!=null)livePlayer.Play();return Task.CompletedTask;});
            Model.RefreshCommand=new ClassicCommand(_=>id==null?Task.CompletedTask:OpenAsync(id));
            Model.ToggleFullScreenCommand=new ClassicCommand(_=>{Model.IsFullScreen.Value=!Model.IsFullScreen.Value;return Task.CompletedTask;});
            Model.PlayerViewManager.ClosePlayerCommand=new ClassicCommand(_=>{Stop();ExitFullScreen();CloseRequested?.Invoke(this,EventArgs.Empty);return Task.CompletedTask;});
            Model.PageManager.OpenPageCommand=new ClassicCommand(_=>{if(info!=null)InfoRequested?.Invoke(this,info);return Task.CompletedTask;});
            Model.IsMuted.PropertyChanged+=(s,e)=>livePlayer.IsMuted=Model.IsMuted.Value;
            Model.SoundVolume.PropertyChanged+=(s,e)=>livePlayer.Volume=Math.Max(0,Math.Min(1,Model.SoundVolume.Value));
            Model.ToggleMuteCommand=new ClassicCommand(_=>{Model.IsMuted.Value=!Model.IsMuted.Value;return Task.CompletedTask;});
            Model.IsFullScreen.PropertyChanged+=(s,e)=>{
                var view=Windows.UI.ViewManagement.ApplicationView.GetForCurrentView();
                if(Model.IsFullScreen.Value)view.TryEnterFullScreenMode();else view.ExitFullScreenMode();
                FullScreenChanged?.Invoke(this,Model.IsFullScreen.Value);
            };
            DataContext=Model;mediaElem.SetMediaPlayer(livePlayer);
            CommentTextBox.IsEnabled=false;CommentTextBox.PlaceholderText="生放送のコメント投稿は未対応です";
            CommentSubmitButton.IsEnabled=false;CO_CommentTextBox.IsEnabled=false;CommentCommandEditButton.IsEnabled=false;
            clock.Tick+=(s,e)=>{Model.LiveElapsedTime=livePlayer.PlaybackSession.Position;Model.NotifyTime();};
            livePlayer.PlaybackSession.PlaybackStateChanged+=(s,e)=>{_=UiAsync(()=>{Model.NowPlaying.Value=s.PlaybackState==MediaPlaybackState.Playing;Model.NowBuffering.Value=s.PlaybackState==MediaPlaybackState.Buffering;return Task.CompletedTask;});};
            livePlayer.MediaOpened+=(s,e)=>{_=UiAsync(()=>{Model.NowConnecting.Value=false;Model.PermanentDisplayText.Value="";return Task.CompletedTask;});};
            livePlayer.MediaFailed+=(s,e)=>{_=UiAsync(()=>{Model.NowConnecting.Value=false;Model.PermanentDisplayText.Value="生放送の再生に失敗しました。更新して再接続してください。";System.Diagnostics.Debug.WriteLine("Live playback failed: "+e.Error+" HRESULT=0x"+e.ExtendedErrorCode.HResult.ToString("X8"));return Task.CompletedTask;});};
            Loaded+=(s,e)=>{visible=true;MobileStatusBar.SetHidden(source!=null);clock.Start();DisableUnconnected(this);};
            Unloaded+=(s,e)=>{visible=false;clock.Stop();Stop();ExitFullScreen();MobileStatusBar.SetHidden(false);};
            LoginSessionService.Current.Changed+=(s,e)=>Stop();
        }
        public Task OpenAsync(string liveId)=>OpenAsync(liveId,true);
        async Task OpenAsync(string liveId,bool resetRetry)
        {
            Stop(); if(resetRetry)reconnects=0;
            id=liveId;Model.LiveTitle=liveId;Model.NowConnecting.Value=true;Model.PermanentDisplayText.Value="生放送を接続中…";
            var cts=new CancellationTokenSource();request=cts;int version=generation;
            try{
                using(var api=new NiconicoApiClient())info=await new LiveService(api).WatchAsync(liveId,cts.Token);
                if(version!=generation||cts.IsCancellationRequested)return;
                Model.LiveTitle=info.Title;Model.IsWatchWithTimeshift.Value=info.Status=="ENDED";
                if(info.Rejected||info.Socket==null){Model.PermanentDisplayText.Value="この放送は視聴できません。放送状況・ログイン状態・視聴権限を確認してください。";Model.NowConnecting.Value=false;return;}
                var firstStream=new TaskCompletionSource<bool>();
                connection=new LiveWatchConnection(message=>UiAsync(async()=>{
                    if(version!=generation||cts.IsCancellationRequested)return;
                    string type=(string)message["type"];
                    if(type=="stream"){
                        Uri uri;
                        if(!Uri.TryCreate((string)message.SelectToken("data.uri"),UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length>0)throw new FormatException("Invalid live stream URI.");
                        // Release the old session before replacing path-scoped CloudFront
                        // cookies; disposing it afterwards would delete the new cookies.
                        livePlayer.Source=null;source?.Dispose();source=null;managed?.Dispose();managed=null;adaptive?.Dispose();adaptive=null;deliveryHttp?.Dispose();deliveryHttp=null;
                        var nextHttp=new LiveDeliveryHttp(message);
                        AdaptiveMediaSourceCreationResult result=null;
                        try{if(Windows.System.Profile.AnalyticsInfo.VersionInfo.DeviceFamily!="Windows.Mobile")result=await AdaptiveMediaSource.CreateFromUriAsync(uri,nextHttp.Client).AsTask(cts.Token);}
                        catch{nextHttp.Dispose();throw;}
                        if(version!=generation||cts.IsCancellationRequested){result?.MediaSource?.Dispose();nextHttp.Dispose();return;}
                        if(result==null||result.Status!=AdaptiveMediaSourceCreationStatus.Success){
                            System.Diagnostics.Debug.WriteLine("Opening managed live samples: "+(result==null?"Windows Mobile":result.Status.ToString()));
                            result?.MediaSource?.Dispose();
                            ManagedLiveHls compatible;
                            try{compatible=await ManagedLiveHls.OpenAsync(nextHttp.Client,uri,cts.Token);}catch{nextHttp.Dispose();throw;}
                            if(version!=generation||cts.IsCancellationRequested){compatible.Dispose();nextHttp.Dispose();return;}
                            managed=compatible;deliveryHttp=nextHttp;Model.CurrentQuality.Value="H.264 / AAC";source=MediaSource.CreateFromMediaStreamSource(managed.Stream);livePlayer.Source=source;livePlayer.Play();firstStream.TrySetResult(true);MobileStatusBar.SetHidden(visible);return;
                        }
                        var next=result.MediaSource;
                        if(next.AvailableBitrates.Count>0){var rates=next.AvailableBitrates.Where(x=>x<=3000000).ToArray();next.InitialBitrate=rates.Length>0?rates.Max():next.AvailableBitrates.Min();next.DesiredMaxBitrate=next.InitialBitrate;}
                        deliveryHttp=nextHttp;adaptive=next;source=MediaSource.CreateFromAdaptiveMediaSource(adaptive);livePlayer.Source=source;
                        Model.CurrentQuality.Value=(string)message.SelectToken("data.quality");MobileStatusBar.SetHidden(visible);livePlayer.Play();firstStream.TrySetResult(true);
                    }else if(type=="statistics"){
                        Model.WatchCount.Value=(long?)message.SelectToken("data.viewers")??0;Model.CommentCount.Value=(long?)message.SelectToken("data.comments")??0;
                    }else if(type=="reconnect"){
                        if(++reconnects>3){Stop();Model.PermanentDisplayText.Value="再接続できませんでした。更新してください。";return;}
                        int wait=Math.Max(1,Math.Min(60,(int?)message.SelectToken("data.waitTimeSec")??1));
                        Model.PermanentDisplayText.Value="生放送を再接続しています…";firstStream.TrySetResult(true);
                        _=ReconnectAsync(liveId,wait,version,cts.Token);
                    }else if(type=="error"||type=="disconnect"){
                        firstStream.TrySetResult(true);Stop();Model.PermanentDisplayText.Value="放送が終了したか、接続が切断されました。更新してください。";
                        System.Diagnostics.Debug.WriteLine("Live watch session: "+type);
                    }
                }));
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cts.Token)){
                    timeout.CancelAfter(TimeSpan.FromSeconds(40));await connection.ConnectAsync(info.Socket,timeout.Token);
                    var delay=Task.Delay(TimeSpan.FromSeconds(40),timeout.Token);
                    if(await Task.WhenAny(firstStream.Task,delay)!=firstStream.Task){cts.Token.ThrowIfCancellationRequested();throw new TimeoutException();}
                }
            }catch(OperationCanceledException){if(version==generation){Stop();Model.PermanentDisplayText.Value="接続がタイムアウトしました。更新してください。";}}
            catch(Exception ex){if(version==generation){Stop();Model.PermanentDisplayText.Value="生放送に接続できませんでした。更新してください。";System.Diagnostics.Debug.WriteLine("Live watch failed: "+ex.GetType().Name+" HRESULT=0x"+ex.HResult.ToString("X8"));}}
        }
        async Task ReconnectAsync(string liveId,int wait,int version,CancellationToken token)
        {
            try{await Task.Delay(TimeSpan.FromSeconds(wait),token);if(version==generation)await OpenAsync(liveId,false);}catch(OperationCanceledException){}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Live reconnect failed: "+ex.GetType().Name);}
        }
        Task UiAsync(Func<Task> action)
        {
            if(Dispatcher.HasThreadAccess)return action();
            var done=new TaskCompletionSource<bool>();
            var pending=Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal,async()=>{try{await action();done.TrySetResult(true);}catch(Exception ex){done.TrySetException(ex);}});
            return done.Task;
        }
        public bool ExitFullScreen(){if(!Model.IsFullScreen.Value)return false;Model.IsFullScreen.Value=false;return true;}
        public void Stop()
        {
            generation++;request?.Cancel();request=null;connection?.Dispose();connection=null;
            livePlayer.Pause();livePlayer.Source=null;source?.Dispose();source=null;managed?.Dispose();managed=null;adaptive?.Dispose();adaptive=null;deliveryHttp?.Dispose();deliveryHttp=null;Model.NowConnecting.Value=false;Model.NowPlaying.Value=false;
        }
        static void DisableUnconnected(DependencyObject root)
        {
            var button=root as ButtonBase;if(button?.GetBindingExpression(ButtonBase.CommandProperty)!=null&&button.Command==null)button.IsEnabled=false;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)DisableUnconnected(VisualTreeHelper.GetChild(root,i));
        }
    }
}
