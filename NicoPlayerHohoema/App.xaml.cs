using System;
using NicoPlayerHohoema.Modern;
using System.IO;
using System.Net;
using System.Net.Http;
using NiconicoDiagnostics.Core;
using Windows.ApplicationModel.Activation;
using Windows.Media.Core;
using Windows.Media.Playback;

using Windows.Web.Http.Filters;

using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace NicoPlayerHohoema
{
    sealed class UiContext : System.Threading.SynchronizationContext
    {
        readonly Windows.UI.Core.CoreDispatcher dispatcher;
        public UiContext(Windows.UI.Core.CoreDispatcher dispatcher) { this.dispatcher = dispatcher; }
        public override async void Post(System.Threading.SendOrPostCallback callback, object state)
        {
            await dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => {
                var previous = System.Threading.SynchronizationContext.Current;
                System.Threading.SynchronizationContext.SetSynchronizationContext(this);
                try { callback(state); }
                finally { System.Threading.SynchronizationContext.SetSynchronizationContext(previous); }
            });
        }
    }
    sealed partial class App : Application
    {
        public App()
        {
            StartupTrace.Mark(AppRelease.Name + " " + AppRelease.Version + " App constructor");
            UnhandledException += (sender, args) => { System.Diagnostics.Debug.WriteLine("Unhandled UI exception: " + args.Message); LogStartupException("Unhandled UI exception", args.Exception); };
            StartupTrace.Mark("Application resources begin");
            InitializeComponent();
            StartupTrace.Mark("Application resources complete");
        }
        static void LogStartupException(string stage, Exception exception)
        {
            for (int depth = 0; exception != null && depth < 5; depth++, exception = exception.InnerException)
            {
                System.Diagnostics.Debug.WriteLine(stage + " [" + depth + "]: " + exception.GetType().FullName + " HRESULT=0x" + exception.HResult.ToString("X8"));
                System.Diagnostics.Debug.WriteLine(exception.Message);
                System.Diagnostics.Debug.WriteLine(exception.StackTrace);
            }
        }
        System.Threading.Tasks.Task sessionReady = System.Threading.Tasks.Task.CompletedTask;
        NiconicoApiClient api;
        Windows.Web.Http.HttpClient mediaHttp;

        MediaPlayer player;
        SystemPlaybackControls systemPlayback;
        bool offlinePlayback;
        Windows.Storage.Streams.IRandomAccessStream nativeStream;
        CommentOverlay commentOverlay;
        TextBlock status;
        Button play;
        readonly HistoryService history = new HistoryService();
        Views.ClassicScreenCoordinator home;
        Views.VideoInfomationPage videoInfoPage;
        VideoInfo openedVideo;
        readonly WatchViewModel watchModel = new WatchViewModel();
        readonly WatchLaterViewModel watchLater = new WatchLaterViewModel();
        readonly PlaybackPositionService positions = new PlaybackPositionService();
        DispatcherTimer progressTimer; bool playbackReady; double pendingResume;
        string currentVideoId = "sm9";
        VideoQualityPreference activeQuality;
        double? qualityResumePosition;
        string qualityResumeVideoId;
        bool qualityWasPlaying;
        Func<System.Threading.Tasks.Task> applyQuality;
        Func<string, System.Threading.Tasks.Task> openLinkedVideo;
        string pendingLinkedVideo;
        bool openingLinkedVideo;
        readonly System.Collections.Generic.Queue<string> playlist = new System.Collections.Generic.Queue<string>();
        Func<System.Threading.Tasks.Task> advancePlaylist;
        bool closing;
        static void CloseStep(Action action)
        {
            try{action();}catch(Exception ex){System.Diagnostics.Debug.WriteLine("Application close cleanup failed: "+ex.GetType().Name);}
        }
        async void CloseApplication(Views.VideoPlayerPage view,bool waitForPosition)
        {
            if(closing){if(!waitForPosition)Exit();return;}
            closing=true;
            System.Diagnostics.Debug.WriteLine("Application close requested; stopping playback.");
            var saved=SavePositionAsync();
            playbackReady=false;play.IsEnabled=false;pendingLinkedVideo=null;playlist.Clear();
            CloseStep(()=>cancellation.Cancel());
            CloseStep(()=>player.Pause());
            CloseStep(()=>systemPlayback?.Shutdown());
            CloseStep(()=>home?.StopLive());
            CloseStep(()=>view.Shutdown());
            CloseStep(()=>commentOverlay?.Stop());
            CloseStep(()=>progressTimer?.Stop());
            CloseStep(()=>OfflineCacheService.Current.Cancel());
            CloseStep(()=>player.Source=null);
            CloseStep(()=>nativeStream?.Dispose());nativeStream=null;
            CloseStep(()=>mediaHttp?.Dispose());mediaHttp=null;
            CloseStep(()=>api?.Dispose());api=null;
            try{
                if(waitForPosition)await System.Threading.Tasks.Task.WhenAny(saved,System.Threading.Tasks.Task.Delay(300));
            }finally{Exit();}
        }
        SettingsViewModel preferences;
        System.Threading.CancellationTokenSource cancellation = new System.Threading.CancellationTokenSource();
        void ReportFailure(string detail)
        {
            System.Diagnostics.Debug.WriteLine(detail);
            status.Text = "再生に失敗しました。Visual Studioの出力を確認してください。";
            play.IsEnabled = true;
        }
        async System.Threading.Tasks.Task LoadCommentsAsync(VideoInfo video, System.Threading.CancellationToken token)
        {
            try
            {
                var comments=await new CommentService(api).GetAsync(video,token);
                if(!token.IsCancellationRequested) commentOverlay.SetComments(System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(comments, c => !VideoRelatedService.IsJumpScript(c))));
                if(!token.IsCancellationRequested) await watchModel.LoadJumpAsync(api, video, comments, token);
                System.Diagnostics.Debug.WriteLine("Comments loaded: count="+comments.Count);
            }
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Comments unavailable (video continues): "+ex.GetType().Name);}
        }
        async System.Threading.Tasks.Task RecordHistoryAsync()
        {
            var video = openedVideo;
            if(video==null)return;
            try{await history.RecordAsync(video);if(home!=null)await home.RefreshHistoryAsync();}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("History write failed (playback continues): "+ex.GetType().Name);}
        }
        async System.Threading.Tasks.Task SavePositionAsync()
        {
            if(!playbackReady||openedVideo==null)return;
            string id=openedVideo.Id;double position=player.PlaybackSession.Position.TotalSeconds,duration=player.PlaybackSession.NaturalDuration.TotalSeconds;
            if(duration<=0)return;
            try{await positions.SaveAsync(id,position,duration);}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Playback position save failed: "+ex.GetType().Name);}
        }
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            try { LaunchApplication(args); }
            catch (Exception ex) { LogStartupException("Application startup failed", ex); throw; }
        }
        protected override async void OnActivated(IActivatedEventArgs args)
        {
            var protocol = args as ProtocolActivatedEventArgs;
            if (protocol == null) { base.OnActivated(args); return; }
            System.Threading.SynchronizationContext.SetSynchronizationContext(new UiContext(Window.Current.Dispatcher));
            try
            {
                string id;
                if (!VideoNavigation.TryGetActivationId(protocol.Uri.OriginalString, out id))
                {
                    if (VideoNavigation.IsOfficialWebUri(protocol.Uri)) await OfficialWebsite.OpenAsync(protocol.Uri);
                    else { LaunchApplication(null); status.Text = "この動画リンクには対応していません。"; }
                    return;
                }
                pendingLinkedVideo = id;
                LaunchApplication(null);
                await OpenPendingLinkAsync();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Video link activation failed: " + ex.GetType().Name + " HRESULT=0x" + ex.HResult.ToString("X8")); }
        }
        async System.Threading.Tasks.Task OpenPendingLinkAsync()
        {
            if (closing || openingLinkedVideo || pendingLinkedVideo == null || openLinkedVideo == null || !play.IsEnabled) return;
            openingLinkedVideo = true;
            try
            {
                await sessionReady;
                while (pendingLinkedVideo != null && play.IsEnabled)
                {
                    var id = pendingLinkedVideo; pendingLinkedVideo = null;
                    await openLinkedVideo(id);
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Video link open failed: " + ex.GetType().Name); }
            finally { openingLinkedVideo = false; }
        }
        protected override async void OnBackgroundActivated(BackgroundActivatedEventArgs args)
        {
            if (args.TaskInstance.Task.Name != RankingTileService.TaskName) return;
            var deferral = args.TaskInstance.GetDeferral();
            using (var token = new System.Threading.CancellationTokenSource())
            {
                Windows.ApplicationModel.Background.BackgroundTaskCanceledEventHandler canceled = (s, reason) => token.Cancel();
                args.TaskInstance.Canceled += canceled;
                try { await RankingTileService.UpdateAsync(token.Token); }
                finally { args.TaskInstance.Canceled -= canceled; deferral.Complete(); }
            }
        }
        void LaunchApplication(LaunchActivatedEventArgs args)
        {
            if(closing)return;
            if (player != null) { Window.Current.Activate(); return; }
            StartupTrace.Mark("OnLaunched");
            System.Threading.SynchronizationContext.SetSynchronizationContext(new UiContext(Window.Current.Dispatcher));
            preferences = new SettingsViewModel();
            status = new TextBlock { Text = "動画を選択してください。", TextWrapping = TextWrapping.Wrap };
            play = new Button { Content = "再読み込み", Visibility=Visibility.Collapsed };
            player = new MediaPlayer { AutoPlay = false };
            var classicPlayer = StartupTrace.Create("VideoPlayerPage", () => new Views.VideoPlayerPage());
            StartupTrace.Observe("VideoPlayerPage", classicPlayer);
            classicPlayer.Configure(player, preferences);
            watchModel.PropertyChanged += (s, e) => classicPlayer.Model.VideoTitle = watchModel.Title;
            player.MediaOpened += async (s, e) => await status.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => { if(closing)return; System.Diagnostics.Debug.WriteLine("MediaOpened: CanSeek=" + player.PlaybackSession.CanSeek + " Duration=" + player.PlaybackSession.NaturalDuration);                 if((pendingResume>0 || qualityResumePosition.HasValue)&&player.PlaybackSession.CanSeek)
                {
                    double target=qualityResumePosition ?? PlaybackPositions.ResumeTarget(pendingResume,player.PlaybackSession.NaturalDuration.TotalSeconds);
                    if(target>0){try{player.PlaybackSession.Position=TimeSpan.FromSeconds(target);System.Diagnostics.Debug.WriteLine("Playback resumed: seconds="+(int)target);}catch(Exception ex){System.Diagnostics.Debug.WriteLine("Resume seek failed; start normally: "+ex.GetType().Name);}}
                }
                bool shouldPlay = !qualityResumePosition.HasValue || qualityWasPlaying;
                qualityResumePosition=null;pendingResume=0;playbackReady=true;
                if (shouldPlay) player.Play(); else player.Pause();
                progressTimer.Start();
                status.Text = "再生中"; _ = RecordHistoryAsync();
                if (activeQuality != preferences.Quality && applyQuality != null) _ = applyQuality(); });
            player.MediaEnded += async (s, e) => await status.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal,()=>{System.Diagnostics.Debug.WriteLine("MediaEnded");_ = SavePositionAsync(); if (!preferences.RepeatVideo && playlist.Count > 0) _ = advancePlaylist();});
            player.PlaybackSession.PlaybackStateChanged += (s, e) => System.Diagnostics.Debug.WriteLine("Playback state: " + s.PlaybackState);
            player.MediaFailed += async (s, e) => await status.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => { playbackReady=false;progressTimer?.Stop();ReportFailure("Playback failed: " + e.Error + " HRESULT=0x" + (e.ExtendedErrorCode == null ? "00000000" : e.ExtendedErrorCode.HResult.ToString("X8"))); });
            progressTimer=new DispatcherTimer {Interval=TimeSpan.FromSeconds(15)};
            progressTimer.Tick+=async(s,e)=>await SavePositionAsync();
            player.PlaybackSession.PlaybackStateChanged+=async(s,e)=>
            {
                if(s.PlaybackState==MediaPlaybackState.Paused)await status.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal,()=>{_ = SavePositionAsync();});
            };
            Func<string,System.Threading.Tasks.Task> startPlayback = async videoId =>
            {
                if(closing||!play.IsEnabled)return;
                home?.StopLive();
                play.IsEnabled = false;
                classicPlayer.Model.EndPlayRecommendAction = null;
                if (qualityResumeVideoId != videoId) qualityResumePosition = null;
                currentVideoId = videoId;
                watchModel.Reset(); watchLater.SetCurrent(null);
                var selectedQuality = preferences.Quality;
                activeQuality = selectedQuality;
                cancellation.Cancel(); cancellation.Dispose(); cancellation = new System.Threading.CancellationTokenSource();
                status.Text = "動画を読み込んでいます...";
                string stage = "reset player";
                try
                {
                    await SavePositionAsync();progressTimer.Stop();playbackReady=false;
                    systemPlayback.Clear();
                    openedVideo = null;
                    pendingResume=0;
                    if(preferences.ResumePlayback)
                        try{pendingResume=await positions.GetAsync(videoId);}catch(Exception ex){System.Diagnostics.Debug.WriteLine("Playback position load failed: "+ex.GetType().Name);}
                    commentOverlay.Stop();
                    player.Source = null;
                    nativeStream?.Dispose(); nativeStream = null;

                    mediaHttp?.Dispose(); api?.Dispose();
                    var cookies = NiconicoCookieSession.Shared.Cookies;
                    api = new NiconicoApiClient(new HttpClientHandler { CookieContainer = cookies, UseCookies = true });
                    stage = "video metadata"; status.Text = "動画情報を取得しています...";
                    VideoInfo video;
                    var cached = await OfflineCacheService.Current.ReadAsync(videoId);
                    offlinePlayback = cached != null;
                    classicPlayer.Model.IsPlayWithCache.Value = offlinePlayback;
                    if (cached != null)
                    {
                        video = cached.ToVideoInfo();
                        watchModel.LoadOffline(cached);
                        commentOverlay.SetComments(System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(cached.Comments, c => !VideoRelatedService.IsJumpScript(c))));
                        nativeStream = await (await OfflineCacheService.Current.GetFileAsync(videoId)).OpenAsync(Windows.Storage.FileAccessMode.Read);
                    }
                    else
                    {
                    await sessionReady;
                    video = await new VideoService(api).GetAsync(videoId, cancellation.Token);
                    var commentTask = LoadCommentsAsync(video, cancellation.Token);
                    _ = watchModel.LoadAsync(api, video, cancellation.Token);
                    stage = "HLS access rights"; status.Text = "再生を準備しています...";
                    var stream = await new StreamingService(api).CreateAsync(video, selectedQuality, cancellation.Token);
                    stage = "native HTTPS client";
                    var filter = new HttpBaseProtocolFilter();
                    foreach (Cookie c in cookies.GetCookies(stream.ContentUri))
                        filter.CookieManager.SetCookie(new Windows.Web.Http.HttpCookie(c.Name, c.Domain, c.Path) { Value = c.Value, Secure = c.Secure, HttpOnly = c.HttpOnly });
                    mediaHttp = new Windows.Web.Http.HttpClient(filter);
                    stage = "managed AES-128 HLS and fMP4 remux";
                    status.Text = "新しい再生方式で動画を準備しています。";
                    var progressive = await ManagedHlsPlayback.OpenStreamingAsync(mediaHttp, stream.ContentUri, cancellation.Token);
                    stage = "UWP native MP4 playback";
                    nativeStream = progressive.AsRandomAccessStream();
                    }
                    classicPlayer.Model.VideoId = video.Id;
                    videoInfoPage.Model.SetVideo(video);
                    watchLater.SetCurrent(video);
                    play.Content = "この動画を再読み込み"; play.Visibility=Visibility.Visible;
                    openedVideo = video;
                    systemPlayback.SetVideo(video.Title, watchModel.Details?.Owner ?? video.Owner, video.Thumbnail);
                    classicPlayer.Model.WritingComment.Value = "";
                    classicPlayer.Model.CommandEditerVM.Refresh(CommentPostingService.AllowsAnonymous(video));
                    systemPlayback.SetSource(MediaSource.CreateFromStream(nativeStream, "video/mp4"));
                    status.Text = "動画を開いています...";
                    System.Diagnostics.Debug.WriteLine("New pipeline: C# HLS/AES/fMP4 -> UWP MP4; no FFmpeg.");
                } catch (OperationCanceledException) {}
                catch (Exception ex)
                {
                    string report = "Failed at " + stage + ": " + ex.GetType().Name + " HRESULT=0x" + ex.HResult.ToString("X8");
                    if (ex is ApiException) report += " HTTP=" + ((ApiException)ex).Status;

                    System.Diagnostics.Debug.WriteLine(ex.StackTrace); // No message/body/URI/cookie.
                    await status.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => ReportFailure(report));
                }
                finally { if(!closing){play.IsEnabled = true; _ = OpenPendingLinkAsync();} }
            };
            advancePlaylist = async () => { if (play.IsEnabled && playlist.Count > 0) await startPlayback(playlist.Dequeue()); };
            systemPlayback = new SystemPlaybackControls(player, Window.Current.Dispatcher, async () => {
                if (playlist.Count > 0) { await advancePlaylist(); return; }
                var next = System.Linq.Enumerable.FirstOrDefault(watchModel.Related, v => v.Id != currentVideoId && Views.ClassicSettingsState.AllowsVideo(v));
                if (next != null && play.IsEnabled) await startPlayback(next.Id);
            });
            systemPlayback.Clear();
            watchModel.Related.CollectionChanged += (s, e) => systemPlayback.SetNextAvailable(
                playlist.Count > 0 || System.Linq.Enumerable.Any(watchModel.Related, v => v.Id != currentVideoId && Views.ClassicSettingsState.AllowsVideo(v)));
            watchModel.PropertyChanged += (s, e) => {
                if (openedVideo != null && watchModel.Details?.Id == openedVideo.Id)
                    systemPlayback.SetVideo(openedVideo.Title, watchModel.Details.Owner);
            };
            var loginSession = LoginSessionService.Current;
            int sessionRevision = loginSession.Revision;
            loginSession.Changed += (s, e) =>
            {
                if (sessionRevision == loginSession.Revision) return;
                sessionRevision = loginSession.Revision;
                playlist.Clear();
                // Restoring a login must not interrupt a local, network-free movie.
                if (offlinePlayback && openedVideo != null) { OfflineCacheService.Current.Cancel(); return; }
                cancellation.Cancel();
                OfflineCacheService.Current.Cancel();
                systemPlayback.Clear();
                player.Pause();
                player.Source = null;
                nativeStream?.Dispose(); nativeStream = null;
                mediaHttp?.Dispose(); mediaHttp = null;
                api?.Dispose(); api = null;
                commentOverlay?.Stop();
                progressTimer?.Stop();
                playbackReady = false;
                openedVideo = null;
                watchModel.Reset();
                watchLater.SetCurrent(null);
                classicPlayer.Model.EndPlayRecommendAction = null;
                play.IsEnabled = true;
                status.Text = loginSession.Identity == null ? "ログアウトしました。動画を選択してください。" : "ログインしました。動画を選択してください。";
            };
            play.Click += async (s,e) => await startPlayback(currentVideoId);
            applyQuality = async () =>
            {
                if (!playbackReady || !play.IsEnabled || offlinePlayback) return;
                qualityWasPlaying = player.PlaybackSession.PlaybackState == Windows.Media.Playback.MediaPlaybackState.Playing;
                qualityResumeVideoId = currentVideoId;
                qualityResumePosition = player.PlaybackSession.Position.TotalSeconds;
                await startPlayback(currentVideoId);
            };
            preferences.PropertyChanged += async (s, e) =>
            {
                if (e.PropertyName == nameof(preferences.QualityIndex)) await applyQuality();
            };
            classicPlayer.SubmitCommentAsync = async (text, commands, position) =>
            {
                if (offlinePlayback) throw new InvalidOperationException("Offline comments cannot be posted.");
                var video = openedVideo;
                var revision = NicoPlayerHohoema.Modern.LoginSessionService.Current.Revision;
                if (video == null || !playbackReady || NicoPlayerHohoema.Modern.LoginSessionService.Current.Identity == null)
                    throw new InvalidOperationException("Playback is not ready.");
                var token = cancellation.Token;
                using (var postingApi = new NiconicoApiClient())
                {
                    var currentVideo = await new VideoService(postingApi).GetAsync(video.Id, token);
                    token.ThrowIfCancellationRequested();
                    if (revision != LoginSessionService.Current.Revision) throw new OperationCanceledException();
                    var posted = await new CommentPostingService(postingApi).PostAsync(currentVideo, text, commands, position, token);
                    if (ReferenceEquals(video, openedVideo) && revision == NicoPlayerHohoema.Modern.LoginSessionService.Current.Revision && !token.IsCancellationRequested)
                        commentOverlay.AddComment(posted);
                }
                System.Diagnostics.Debug.WriteLine("Comment post succeeded.");
            };
            commentOverlay = new CommentOverlay(classicPlayer.CommentCanvas, player);
            commentOverlay.Enabled = preferences.CommentsEnabled; commentOverlay.CommentLimit = preferences.CommentLimit;
            commentOverlay.FontScale = preferences.CommentFontScale;
            commentOverlay.DurationSeconds = preferences.CommentDuration;
            classicPlayer.CommentCanvas.Opacity = preferences.CommentOpacity;
            commentOverlay.Filter.Configure(preferences.NGCommentEnabled, preferences.NGCommentPatterns, preferences.GrassMower);
            classicPlayer.Model.CommentFontScale.PropertyChanged += (s, e) => commentOverlay.FontScale = classicPlayer.Model.CommentFontScale.Value;
            classicPlayer.Model.CommentDisplayDuration.PropertyChanged += (s, e) => commentOverlay.DurationSeconds = classicPlayer.Model.CommentDisplayDuration.Value;
            classicPlayer.Model.CommentOpacity.PropertyChanged += (s, e) => classicPlayer.CommentCanvas.Opacity = classicPlayer.Model.CommentOpacity.Value;
            preferences.PropertyChanged += (s, e) => {
                if (e.PropertyName == nameof(preferences.NGCommentEnabled) || e.PropertyName == nameof(preferences.NGCommentPatterns) || e.PropertyName == nameof(preferences.GrassMower))
                    commentOverlay.Filter.Configure(preferences.NGCommentEnabled, preferences.NGCommentPatterns, preferences.GrassMower);
                commentOverlay.Enabled = preferences.CommentsEnabled; commentOverlay.CommentLimit = preferences.CommentLimit; };
            classicPlayer.AddActions(() => startPlayback(currentVideoId), async () =>
            {
                if (!playbackReady || !player.PlaybackSession.CanSeek) return;
                player.PlaybackSession.Position = TimeSpan.Zero; await SavePositionAsync(); player.Play();
            }, () => watchLater.SaveCurrentAsync());
            var navigation = StartupTrace.Create("MenuNavigatePageBase", () => new Views.MenuNavigatePageBase());
            new Views.MobileVisibleArea(navigation);
            StartupTrace.Observe("MenuNavigatePageBase", navigation);
            home = StartupTrace.Create("ClassicScreenCoordinator", () => new Views.ClassicScreenCoordinator(navigation, history, preferences, watchLater, classicPlayer,
                async id => { if (!play.IsEnabled) return; playlist.Clear(); await startPlayback(id); }, async videos => {
                    if (!play.IsEnabled || videos.Count == 0) return;
                    playlist.Clear(); foreach (var video in videos) playlist.Enqueue(video.Id);
                    navigation.SelectedIndex = 2; await advancePlaylist();
                }));
            openLinkedVideo = async id => { playlist.Clear(); classicPlayer.ExitFullScreen(); navigation.SelectedIndex = 2; navigation.ReturnToCallerOnBack = true; await startPlayback(id); };
            home.LiveStarting = () => { player.Pause(); classicPlayer.ExitFullScreen(); };
            navigation.BackHandler = () => home.ExitLiveFullScreen() || classicPlayer.ExitFullScreen();
            classicPlayer.FullScreenChanged += (s, full) => navigation.SetMenuVisible(!full);
            classicPlayer.CloseRequested += (s, e) => navigation.SelectedIndex = 0;
            videoInfoPage = StartupTrace.Create("VideoInfomationPage", () => new Views.VideoInfomationPage());
            videoInfoPage.Configure(watchModel, async id => { if (!play.IsEnabled) return; playlist.Clear(); navigation.SelectedIndex = 2; await startPlayback(id); }, home.SearchTagAsync, watchLater.SaveVideoAsync);
            videoInfoPage.Model.OpenCreator = home.OpenCreatorAsync;
            classicPlayer.InfoRequested += (s, e) => { classicPlayer.ExitFullScreen(); navigation.ShowContent(videoInfoPage, "動画情報"); };
            classicPlayer.BindRelated(videoInfoPage.Model.RelatedVideos, watchModel, async id => { playlist.Clear(); navigation.SelectedIndex = 2; await startPlayback(id); });
            classicPlayer.ShowStatus(status);
            StartupTrace.Mark("Window content assignment");
            StartupTrace.Mark("initial theme begin");
            Views.ClassicSettingsState.ApplyTheme(navigation);
            StartupTrace.Mark("initial theme complete");
            Window.Current.Content = navigation;
            var defaultFullScreen = Windows.Storage.ApplicationData.Current.LocalSettings.Values["Classic.UI.DefaultFullScreen"];
            if (defaultFullScreen is bool && (bool)defaultFullScreen)
                Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().TryEnterFullScreenMode();
            StartupTrace.Mark("Window Activate begin"); Window.Current.Activate();
            StartupTrace.Mark("Window Activate complete");
            _ = Window.Current.Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () => StartupTrace.Mark("first UI dispatcher cycle complete"));
            sessionReady = loginSession.RestoreAsync();
            _ = watchLater.LoadAsync();
            _ = RankingTileService.InitializeAsync();
            EnteredBackground += (s, e) => { if(!closing){commentOverlay.SetBackground(true); classicPlayer.SetBackground(true);} };
            LeavingBackground += (s, e) => { if(!closing){classicPlayer.SetBackground(false); commentOverlay.SetBackground(false);} };
            // Consolidated means removal from the task switcher, not merely Home,
            // screen lock, or switching to another app. Single main-view app.
            Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().Consolidated += (s,e)=>CloseApplication(classicPlayer,true);
            Window.Current.CoreWindow.Closed += (s,e)=>CloseApplication(classicPlayer,false);
            Resuming += (s, e) => { if (!closing && playbackReady) progressTimer.Start(); };
            Suspending += async (s, e) =>
            {
                var deferral = e.SuspendingOperation.GetDeferral();
                try
                {
                    await SavePositionAsync();
                    OfflineCacheService.Current.Cancel();
                    progressTimer.Stop();
                    commentOverlay.SetBackground(true);
                    // Keep the paused source and its stream alive so the system
                    // Play button can resume without rebuilding the foreground UI.
                }
                finally { deferral.Complete(); }
            };
        }
    }
}


































