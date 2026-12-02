using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using NicoPlayerHohoema.Modern;
using Windows.Media.Playback;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicEndRecommendation
    {
        public ClassicVideoItem NextVideo { get; set; }
    }
    public sealed class ClassicPlayerSession : INotifyPropertyChanged
    {
        public bool IsLoggedIn => NicoPlayerHohoema.Modern.LoginSessionService.Current.Identity != null;
        public event PropertyChangedEventHandler PropertyChanged;
        public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLoggedIn)));
    }
    public sealed class ClassicPlayerViewManager
    {
        public bool IsPlayerSmallWindowModeEnabled => false;
        public bool IsPlayerShowWithSecondaryView => false;
        public ICommand ClosePlayerCommand { get; set; }
    }
    public class ClassicPlayerState : INotifyPropertyChanged
    {
        public ClassicNotifyValue<double> SliderVideoPosition { get; } = new ClassicNotifyValue<double>();
        public ClassicNotifyValue<double> VideoLength { get; } = new ClassicNotifyValue<double>();
        public ClassicNotifyValue<double> SoundVolume { get; } = new ClassicNotifyValue<double> { Value = 1 };
        public ClassicNotifyValue<double> PlaybackRate { get; } = new ClassicNotifyValue<double> { Value = 1 };
        public double[] PlaybackRateList { get; } = { .5, .75, 1, 1.25, 1.5, 1.75, 2 };
        public ClassicNotifyValue<bool> IsMuted { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> NowPlaying { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> NowBuffering { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> NowCanSeek { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsFullScreen { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsForceLandscape { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsSmallWindowModeEnable { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsDisplayControlUI { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<bool> IsCommentDisplayEnable { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<bool> IsCommentDisabledFromNicoScript { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsSeekDisabledFromNicoScript { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsPlayWithCache { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> NowCommentWriting { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> NowSubmittingComment { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> PlaylistCanGoBack { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> PlaylistCanGoNext { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<double> CommentOpacity { get; } = new ClassicNotifyValue<double> { Value = 1 };
        public ClassicNotifyValue<double> CommentFontScale { get; } = new ClassicNotifyValue<double> { Value = 1 };
        public ClassicNotifyValue<double> CommentCanvasHeight { get; } = new ClassicNotifyValue<double>();
        public ClassicNotifyValue<double> CommentDisplayDuration { get; } = new ClassicNotifyValue<double> { Value = 8 };
        public ClassicNotifyValue<Windows.UI.Color> CommentDefaultColor { get; } = new ClassicNotifyValue<Windows.UI.Color> { Value = Windows.UI.Colors.White };
        public ClassicNotifyValue<string> SleepTimerStatus { get; } = new ClassicNotifyValue<string> { Value = "スリープタイマーは無効です" };
        public ClassicNotifyValue<int> SleepTimerIndex { get; } = new ClassicNotifyValue<int>();
        internal SettingsViewModel Preferences { get; set; }
        public ClassicNotifyValue<object> SeekFeedback { get; } = new ClassicNotifyValue<object>();
        public ClassicNotifyValue<object> CurrentSidePaneContent { get; } = new ClassicNotifyValue<object>();
        public ClassicNotifyValue<string> CurrentSidePaneContentType { get; } = new ClassicNotifyValue<string>();
        public ClassicPlayerSession NiconicoSession { get; } = new ClassicPlayerSession();
        public ClassicPlayerViewManager PlayerViewManager { get; } = new ClassicPlayerViewManager();
        public ClassicPlaylistCommands HohoemaPlaylist { get; } = new ClassicPlaylistCommands();
        public ObservableCollection<ClassicVideoItem> Videos { get; } = new ObservableCollection<ClassicVideoItem>();
        public ClassicRelatedPaneState RelatedContent { get; } = new ClassicRelatedPaneState();
        public object[] Mylists { get; } = new object[0];
        public ClassicQualityChoice[] VideoQualities { get; } = {
            new ClassicQualityChoice { Value = "最低画質", Index = 0 },
            new ClassicQualityChoice { Value = "480p以下", Index = 1 },
            new ClassicQualityChoice { Value = "720p以下", Index = 2 }
        };
        public ClassicQualityChoice CurrentDmcQualityVideoContent
        {
            get => VideoQualities[Preferences?.QualityIndex ?? 0];
            set { if (value != null && Preferences != null) Preferences.QualityIndex = value.Index; }
        }
        public ClassicNotifyValue<string> CurrentVideoQuality { get; } = new ClassicNotifyValue<string>();
        public bool NowPlayingWithDmcVideo => true;
        public string VideoHeight => CurrentDmcQualityVideoContent.Value;
        public ICommand ChangePlayQualityCommand { get; set; }
        public void RefreshQuality()
        {
            CurrentVideoQuality.Value = CurrentDmcQualityVideoContent.Value;
            Changed(nameof(CurrentDmcQualityVideoContent));
            Changed(nameof(VideoHeight));
        }
        public bool IsTVModeEnabled => false;
        public bool IsNotSupportVideoType => false;
        public bool IsDisplayControlUIValue => IsDisplayControlUI.Value;
        string title = "動画を選択してください。", id = "";
        public string VideoTitle { get => title; set { title = value; Changed(nameof(VideoTitle)); } }
        public string VideoId { get => id; set { id = value; Changed(nameof(VideoId)); } }
        ClassicEndRecommendation endPlayRecommendAction;
        public ClassicEndRecommendation EndPlayRecommendAction
        {
            get => endPlayRecommendAction;
            set { if (ReferenceEquals(endPlayRecommendAction, value)) return; endPlayRecommendAction = value; Changed(nameof(EndPlayRecommendAction)); }
        }
        bool isCanceledPlayNextVideo = true;
        public bool IsCanceledPlayNextVideo { get => isCanceledPlayNextVideo; set { if (isCanceledPlayNextVideo == value) return; isCanceledPlayNextVideo = value; Changed(nameof(IsCanceledPlayNextVideo)); } }
        double nextPlayVideoProgressTime;
        public double NextPlayVideoProgressTime { get => nextPlayVideoProgressTime; set { if (nextPlayVideoProgressTime == value) return; nextPlayVideoProgressTime = value; Changed(nameof(NextPlayVideoProgressTime)); } }
        public ICommand ManualPlayNextVideoCommand { get; set; }
        public ICommand CancelAutoPlayNextVideoCommand { get; set; }
        public ICommand TogglePlayPauseCommand { get; set; }
        public ICommand SeekVideoCommand { get; set; }
        public ICommand ToggleMuteCommand { get; set; }
        public ICommand ToggleDisplayCommentCommand { get; set; }
        public ICommand ToggleFullScreenCommand { get; set; }
        public ICommand SetPlaybackRateCommand { get; set; }
        public ICommand SelectSidePaneContentCommand { get; set; }
        public ICommand OpenVideoInfoCommand { get; set; }
        public ICommand ShareCommand { get; set; }
        public ClassicNotifyValue<string> WritingComment { get; } = new ClassicNotifyValue<string> { Value = "" };
        public ClassicNotifyValue<string> CommandString { get; } = new ClassicNotifyValue<string>();
        public ClassicCommentCommands CommandEditerVM { get; } = new ClassicCommentCommands();
        public ICommand CommentSubmitCommand { get; set; }
        public event PropertyChangedEventHandler PropertyChanged;
        protected void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
    public sealed partial class VideoPlayerPage : Page
    {
        public TimeSpan ForwardSeekTime => TimeSpan.FromSeconds(Model.Preferences?.ForwardSeekSeconds ?? 30);
        public TimeSpan PreviewSeekTime => TimeSpan.FromSeconds(-(Model.Preferences?.BackSeekSeconds ?? 10));
        public Canvas CommentCanvas => CommentRederer;
        public ClassicPlayerState Model { get; } = new ClassicPlayerState();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        readonly DispatcherTimer hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        MediaPlayer player;
        readonly DispatcherTimer actionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        readonly NiconicoDiagnostics.Core.PlaybackActionSchedule actions = new NiconicoDiagnostics.Core.PlaybackActionSchedule();
        public void SetSleepTimer(int minutes)
        {
            actions.SetSleep(minutes, DateTimeOffset.UtcNow);
            Model.SleepTimerStatus.Value = minutes > 0 ? minutes + "分後に停止します" : "スリープタイマーは無効です";
        }
        void CancelNext()
        {
            actions.CancelNext();
            Model.IsCanceledPlayNextVideo = true;
            Model.NextPlayVideoProgressTime = 0;
        }
        void TickActions()
        {
            var now = DateTimeOffset.UtcNow;
            if (Model.EndPlayRecommendAction == null) CancelNext();
            Model.NextPlayVideoProgressTime = actions.NextProgress(now) * 10000;
            var action = actions.Tick(now);
            if (action == NiconicoDiagnostics.Core.ScheduledPlaybackAction.Pause)
            {
                Model.SleepTimerIndex.Value = 0;
                CancelNext();
                Model.EndPlayRecommendAction = null;
                player.Pause();
                Model.SleepTimerStatus.Value = "スリープタイマーで停止しました";
            }
            else if (action == NiconicoDiagnostics.Core.ScheduledPlaybackAction.Next)
                Model.ManualPlayNextVideoCommand.Execute(null);
        }
        bool synchronizing, dragging, playerVisible, stopping;
        public event EventHandler<bool> FullScreenChanged;
        public event EventHandler InfoRequested;
        public event EventHandler CloseRequested;
        public Func<string, string[], long, Task> SubmitCommentAsync { get; set; }
        async Task SubmitComment()
        {
            if (Model.IsPlayWithCache.Value)
            {
                await new ContentDialog { Title = "コメント投稿", Content = "キャッシュ再生中はコメントを投稿できません。", CloseButtonText = "閉じる" }.ShowAsync();
                return;
            }
            if (Model.NowSubmittingComment.Value || string.IsNullOrWhiteSpace(Model.WritingComment.Value) || player?.Source == null || !Model.NiconicoSession.IsLoggedIn) return;
            var text = Model.WritingComment.Value;
            var video = Model.VideoId;
            Model.NowSubmittingComment.Value = true;
            CommentSubmitButton.IsEnabled = false;
            try
            {
                if (SubmitCommentAsync == null) return;
                await SubmitCommentAsync(text, Model.CommandEditerVM.Commands, (long)player.PlaybackSession.Position.TotalMilliseconds);
                if (video == Model.VideoId && text == Model.WritingComment.Value) Model.WritingComment.Value = "";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Comment post failed: " + ex.GetType().Name + " HRESULT=0x" + ex.HResult.ToString("X8"));
                var apiError = ex as NiconicoDiagnostics.Core.ApiException;
                if (apiError != null) System.Diagnostics.Debug.WriteLine("Comment post rejected: stage=" + apiError.Operation + " HTTP=" + apiError.Status + " code=" + apiError.ErrorCode + " response=" + apiError.ResponseKind + " sessionAttached=" + apiError.SessionAttached);
                var message = ex is NiconicoDiagnostics.Core.CommentChallengeException ? ex.Message : apiError != null ? "コメントを投稿できませんでした。段階=" + apiError.Operation + " HTTP=" + apiError.Status + " code=" + apiError.ErrorCode :
                    ex is ArgumentException ? ex.Message : "投稿結果を確認できませんでした。再投稿する前にコメントをご確認ください。";
                message = apiError?.CommentRejectionMessage ?? message;
                var result = await new ContentDialog { Title = "コメント投稿", Content = message, PrimaryButtonText = "閉じる", SecondaryButtonText = "公式サイトで確認" }.ShowAsync();
                if (result == ContentDialogResult.Secondary && NiconicoDiagnostics.Core.VideoNavigation.TryGetId(video, out var officialVideoId))
                    await NicoPlayerHohoema.Modern.OfficialWebsite.OpenAsync(new Uri("https://www.nicovideo.jp/watch/" + officialVideoId));
            }
            finally { Model.NowSubmittingComment.Value = false; CommentSubmitButton.IsEnabled = true; ResetHide(); }
        }
        public VideoPlayerPage()
        {
            InitializeComponent();
            Model.CommentSubmitCommand = new ClassicCommand(_ => SubmitComment());
            Model.CommandEditerVM.Changed += () => Model.CommandString.Value = string.Join(" ", Model.CommandEditerVM.Commands);
            Model.CommandString.Value = string.Join(" ", Model.CommandEditerVM.Commands);
            NicoPlayerHohoema.Modern.LoginSessionService.Current.Changed += (s, e) => { Model.NiconicoSession.Refresh(); Model.CommandEditerVM.Refresh(Model.CommandEditerVM.CanChangeAnonymity.Value); };
            DataContext = Model;
            KeyEventHandler inputKey = async (s, e) => { if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; await SubmitComment(); } };
            CommentTextBox.KeyDown += inputKey; CO_CommentTextBox.KeyDown += inputKey;
            CommentTextBox.GotFocus += (s, e) => { Model.NowCommentWriting.Value = true; hide.Stop(); };
            CO_CommentTextBox.GotFocus += (s, e) => { Model.NowCommentWriting.Value = true; hide.Stop(); };
            CommentTextBox.LostFocus += (s, e) => { Model.NowCommentWriting.Value = false; ResetHide(); };
            CO_CommentTextBox.LostFocus += (s, e) => { Model.NowCommentWriting.Value = false; ResetHide(); };
            CommentRederer.SizeChanged += (s, e) => CommentRederer.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
            timer.Tick += (s, e) => Update();
            hide.Tick += (s, e) => { if (Model.NowPlaying.Value && !PlayerSplitView.IsPaneOpen && !dragging && !Model.NowCommentWriting.Value && !Model.NowSubmittingComment.Value) Model.IsDisplayControlUI.Value = false; hide.Stop(); };
            MediaControl.Tapped += (s, e) =>
            {
                var source = e.OriginalSource as DependencyObject;
                while (source != null && source != MediaControl)
                { if (source is ButtonBase || source is Slider || source is TextBox || source is ListViewItem) return; source = VisualTreeHelper.GetParent(source); }
                Model.IsDisplayControlUI.Value = !Model.IsDisplayControlUI.Value; ResetHide();
            };
            Model.IsDisplayControlUI.PropertyChanged += (s, e) => { UIControlLayout.Visibility = Model.IsDisplayControlUI.Value ? Visibility.Visible : Visibility.Collapsed; };
            MediaControl.SizeChanged += (s, e) => FitComments();
            UIControlLayout.PointerPressed += (s, e) => ResetHide();
            SeekBarSlider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((s, e) => { dragging = true; hide.Stop(); }), true);
            SeekBarSlider.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((s, e) => { dragging = false; ResetHide(); }), true);
            SeekBarSlider.PointerCaptureLost += (s, e) => { dragging = false; ResetHide(); };
            Loaded += (s, e) => { playerVisible = true; MobileStatusBar.SetHidden(player?.Source != null); timer.Start(); ResetHide(); AttachFlyouts(this); DisableMissingCommands(this); };
            Unloaded += (s, e) => { playerVisible = false; MobileStatusBar.SetHidden(false); timer.Stop(); hide.Stop(); };
            KeyDown += (s, e) =>
            {
                if (FocusManager.GetFocusedElement() is TextBox) return;
                if (e.Key == Windows.System.VirtualKey.Space) { Model.TogglePlayPauseCommand?.Execute(null); e.Handled = true; }
                else if (e.Key == Windows.System.VirtualKey.Left) { Seek(PreviewSeekTime.TotalSeconds); e.Handled = true; }
                else if (e.Key == Windows.System.VirtualKey.Right) { Seek(ForwardSeekTime.TotalSeconds); e.Handled = true; }
                else if (e.Key == Windows.System.VirtualKey.Escape && Model.IsFullScreen.Value) { Model.IsFullScreen.Value = false; e.Handled = true; }
            };
        }
        internal void Configure(MediaPlayer mediaPlayer, SettingsViewModel preferences)
        {
            player = mediaPlayer; Model.Preferences = preferences; MediaPlayerElement.SetMediaPlayer(player); MediaPlayerElement.AreTransportControlsEnabled = false;
            Model.ChangePlayQualityCommand = new ClassicCommand(value =>
            {
                Model.CurrentDmcQualityVideoContent = value as ClassicQualityChoice;
                return Task.CompletedTask;
            });
            var options = (MenuFlyout)Resources["VideoOptionsFlyout"];
            foreach (var submenu in options.Items.OfType<MenuFlyoutSubItem>().Where(item => item.Text == "画質"))
            {
                submenu.Items.Clear();
                foreach (var quality in Model.VideoQualities)
                    submenu.Items.Add(new MenuFlyoutItem { Text = quality.Value, Command = Model.ChangePlayQualityCommand, CommandParameter = quality });
            }
            Model.RefreshQuality();
            preferences.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(preferences.QualityIndex)) Model.RefreshQuality(); };
            Model.IsCommentDisplayEnable.Value = preferences.CommentsEnabled;
            Model.PlaybackRate.Value = preferences.PlaybackRate;
            Model.SoundVolume.Value = preferences.Volume;
            Model.IsMuted.Value = preferences.Muted;
            player.Volume = preferences.Volume;
            player.IsMuted = preferences.Muted;
            Model.CommentFontScale.Value = preferences.CommentFontScale;
            Model.CommentOpacity.Value = preferences.CommentOpacity;
            Model.CommentDisplayDuration.Value = preferences.CommentDuration;
            Model.CommentDefaultColor.Value = Windows.UI.Colors.White;
            Model.SleepTimerIndex.PropertyChanged += (s, e) =>
            {
                int index = Model.SleepTimerIndex.Value;
                if (index >= 0 && index < 5) SetSleepTimer(new[] { 0, 15, 30, 60, 90 }[index]);
            };
            actionTimer.Tick += (s, e) => TickActions();
            actionTimer.Start();
            player.MediaOpened += async (s, e) => await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                if(stopping)return;
                CancelNext();
                Model.EndPlayRecommendAction = null;
                player.PlaybackSession.PlaybackRate = Model.PlaybackRate.Value;
            });
            Model.ManualPlayNextVideoCommand = new ClassicCommand(_ =>
            {
                CancelNext();
                var next = Model.EndPlayRecommendAction?.NextVideo;
                Model.EndPlayRecommendAction = null;
                next?.PlayCommand?.Execute(null);
                return Task.CompletedTask;
            });
            Model.CancelAutoPlayNextVideoCommand = new ClassicCommand(_ =>
            {
                CancelNext();
                return Task.CompletedTask;
            });
            player.MediaEnded += async (s, e) => await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                if(stopping)return;
                CancelNext();
                if (preferences.RepeatVideo)
                {
                    player.PlaybackSession.Position = TimeSpan.Zero;
                    player.Play();
                    return;
                }
                var next = Model.RelatedContent.NextVideo ?? Model.Videos.FirstOrDefault(item => item.Video.Id != Model.VideoId);
                Model.EndPlayRecommendAction = next == null ? null : new ClassicEndRecommendation { NextVideo = next };
                if (next != null && preferences.AutoPlayNext)
                {
                    Model.IsCanceledPlayNextVideo = false;
                    actions.StartNext(DateTimeOffset.UtcNow);
                }
            });
            Model.TogglePlayPauseCommand = new ClassicCommand(_ => { if (player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing) player.Pause(); else player.Play(); ResetHide(); return Task.CompletedTask; });
            Model.SeekVideoCommand = new ClassicCommand(value => { Seek(value as string == "forward" ? ForwardSeekTime.TotalSeconds : value as string == "back" ? PreviewSeekTime.TotalSeconds : value is TimeSpan ? ((TimeSpan)value).TotalSeconds : 0); return Task.CompletedTask; });
            Model.ToggleMuteCommand = new ClassicCommand(_ => { Model.IsMuted.Value = !Model.IsMuted.Value; return Task.CompletedTask; });
            Model.ToggleDisplayCommentCommand = new ClassicCommand(_ => { Model.IsCommentDisplayEnable.Value = !Model.IsCommentDisplayEnable.Value; return Task.CompletedTask; });
            Model.ToggleFullScreenCommand = new ClassicCommand(_ => { Model.IsFullScreen.Value = !Model.IsFullScreen.Value; return Task.CompletedTask; });
            Model.OpenVideoInfoCommand = new ClassicCommand(_ => { InfoRequested?.Invoke(this, EventArgs.Empty); return Task.CompletedTask; });
            Model.PlayerViewManager.ClosePlayerCommand = new ClassicCommand(_ => { player.Pause(); Model.IsFullScreen.Value = false; CloseRequested?.Invoke(this, EventArgs.Empty); return Task.CompletedTask; });
            Model.SetPlaybackRateCommand = new ClassicCommand(value => { Model.PlaybackRate.Value = value == null ? 1 : System.Convert.ToDouble(value); return Task.CompletedTask; });
            Model.SelectSidePaneContentCommand = new ClassicCommand(value =>
            {
                string kind = value?.ToString();
                bool close = PlayerSplitView.IsPaneOpen && Model.CurrentSidePaneContentType.Value == kind;
                Model.CurrentSidePaneContentType.Value = kind;
                Model.CurrentSidePaneContent.Value = close ? null : new ClassicSidePane { Kind = kind, Player = Model };
                PlayerSplitView.IsPaneOpen = !close; Model.IsDisplayControlUI.Value = true;
                return Task.CompletedTask;
            });
            Model.CommentFontScale.PropertyChanged += (s, e) => preferences.CommentFontScale = Model.CommentFontScale.Value;
            Model.CommentOpacity.PropertyChanged += (s, e) => preferences.CommentOpacity = Model.CommentOpacity.Value;
            Model.CommentDisplayDuration.PropertyChanged += (s, e) => preferences.CommentDuration = Model.CommentDisplayDuration.Value;
            Model.CommentDefaultColor.PropertyChanged += (s, e) =>
            {
                var color = Model.CommentDefaultColor.Value;
                preferences.CommentColor = "#" + color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");
            };
            preferences.PropertyChanged += (s, e) =>
            {
                if ((e.PropertyName == nameof(preferences.AutoPlayNext) && !preferences.AutoPlayNext) || (e.PropertyName == nameof(preferences.RepeatVideo) && preferences.RepeatVideo)) CancelNext();
            };
            Model.IsMuted.PropertyChanged += (s, e) => { player.IsMuted = Model.IsMuted.Value; preferences.Muted = Model.IsMuted.Value; };
            Model.SoundVolume.PropertyChanged += (s, e) => { player.Volume = Math.Max(0, Math.Min(1, Model.SoundVolume.Value)); preferences.Volume = player.Volume; };
            Model.PlaybackRate.PropertyChanged += (s, e) => { preferences.PlaybackRate = Model.PlaybackRate.Value; if (player.PlaybackSession.CanPause) player.PlaybackSession.PlaybackRate = Model.PlaybackRate.Value; };
            Model.IsCommentDisplayEnable.PropertyChanged += (s, e) => preferences.CommentsEnabled = Model.IsCommentDisplayEnable.Value;
            preferences.PropertyChanged += (s, e) => { if (Model.IsCommentDisplayEnable.Value != preferences.CommentsEnabled) Model.IsCommentDisplayEnable.Value = preferences.CommentsEnabled; };
            Model.SliderVideoPosition.PropertyChanged += (s, e) =>
            {
                if (!synchronizing && player.PlaybackSession.CanSeek)
                    player.PlaybackSession.Position = TimeSpan.FromSeconds(Math.Max(0, Math.Min(Model.VideoLength.Value, Model.SliderVideoPosition.Value)));
            };
            Model.IsFullScreen.PropertyChanged += (s, e) =>
            {
                var view = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView();
                if (Model.IsFullScreen.Value) view.TryEnterFullScreenMode(); else view.ExitFullScreenMode();
                FullScreenChanged?.Invoke(this, Model.IsFullScreen.Value); ResetHide();
            };
        }
        public bool ExitFullScreen()
        { if (!Model.IsFullScreen.Value) return false; Model.IsFullScreen.Value = false; return true; }
        void Seek(double delta)
        {
            if (player?.PlaybackSession.CanSeek != true) return;
            player.PlaybackSession.Position = TimeSpan.FromSeconds(Math.Max(0, Math.Min(player.PlaybackSession.NaturalDuration.TotalSeconds, player.PlaybackSession.Position.TotalSeconds + delta)));
            Model.SeekFeedback.Value = delta; Update(); ResetHide();
        }
        void Update()
        {
            if (player == null) return;
            try
            {
                synchronizing = true;
                MobileStatusBar.SetHidden(playerVisible && player.Source != null);
                var session = player.PlaybackSession;
                Model.VideoLength.Value = session.NaturalDuration.TotalSeconds;
                if (!dragging) Model.SliderVideoPosition.Value = session.Position.TotalSeconds;
                Model.NowPlaying.Value = session.PlaybackState == MediaPlaybackState.Playing;
                if (Model.NowPlaying.Value) Model.EndPlayRecommendAction = null;
                Model.NowBuffering.Value = session.PlaybackState == MediaPlaybackState.Buffering || session.PlaybackState == MediaPlaybackState.Opening;
                Model.NowCanSeek.Value = session.CanSeek;
                if (session.NaturalDuration.TotalSeconds > 0 &&
                    session.Position.TotalSeconds < session.NaturalDuration.TotalSeconds - 1)
                    Model.EndPlayRecommendAction = null;
                FitComments();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Classic playback UI update failed: " + ex.GetType().Name); }
            finally { synchronizing = false; }
        }
        void ResetHide() { hide.Stop(); hide.Start(); }
        void FitComments()
        {
            if (player == null || player.PlaybackSession.NaturalVideoWidth == 0 || MediaControl.ActualWidth <= 0 || MediaControl.ActualHeight <= 0) return;
            double scale = Math.Min(MediaControl.ActualWidth / player.PlaybackSession.NaturalVideoWidth, MediaControl.ActualHeight / player.PlaybackSession.NaturalVideoHeight);
            double width = player.PlaybackSession.NaturalVideoWidth * scale;
            double height = player.PlaybackSession.NaturalVideoHeight * scale;
            if (CommentRederer.Width != width) CommentRederer.Width = width;
            if (Model.CommentCanvasHeight.Value != height) Model.CommentCanvasHeight.Value = height;
            if (CommentRederer.HorizontalAlignment != HorizontalAlignment.Center) CommentRederer.HorizontalAlignment = HorizontalAlignment.Center;
            if (CommentRederer.VerticalAlignment != VerticalAlignment.Center) CommentRederer.VerticalAlignment = VerticalAlignment.Center;
        }
        public void AddActions(Func<Task> reload, Func<Task> restart, Func<Task> save)
        {
            var options = (MenuFlyout)Resources["VideoOptionsFlyout"];
            options.Items.Add(new MenuFlyoutSeparator());
            options.Items.Add(new MenuFlyoutItem { Text = "この動画を再読み込み", Command = new ClassicCommand(_ => reload()) });
            options.Items.Add(new MenuFlyoutItem { Text = "最初から再生", Command = new ClassicCommand(_ => restart()) });
            options.Items.Add(new MenuFlyoutItem { Text = "あとで見るに追加", Command = new ClassicCommand(_ => save()) });
        }
        public void SetBackground(bool value)
        {
            if(stopping)return;
            if (value) { timer.Stop(); hide.Stop(); MediaPlayerElement.SetMediaPlayer(null); }
            else { MediaPlayerElement.SetMediaPlayer(player); if (playerVisible) { timer.Start(); ResetHide(); Update(); } }
        }
        public void Shutdown()
        {
            stopping=true;CancelNext();Model.EndPlayRecommendAction=null;
            timer.Stop();hide.Stop();actionTimer.Stop();playerVisible=false;
            MediaPlayerElement.SetMediaPlayer(null);
        }
        public void ShowStatus(TextBlock status)
        {
            var box = new Border { Child = status, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(180, 0, 0, 0)), Padding = new Thickness(8), Margin = new Thickness(12, 48, 12, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, MaxWidth = 450 };
            status.Foreground = new SolidColorBrush(Windows.UI.Colors.White);
            status.RegisterPropertyChangedCallback(TextBlock.TextProperty, (s, p) => box.Visibility = status.Text == "再生中" ? Visibility.Collapsed : Visibility.Visible);
            MediaControl.Children.Add(box);
        }
        public void BindRelated(ObservableCollection<ClassicVideoItem> source, WatchViewModel watch, Func<string, Task> play)
        {
            source.CollectionChanged += (s, e) => { Model.Videos.Clear(); Model.RelatedContent.OtherVideos.Clear(); foreach (var item in source) { Model.Videos.Add(item); Model.RelatedContent.OtherVideos.Add(item); } };
            Model.HohoemaPlaylist.PlayCommand = new ClassicCommand(value => { (value as ClassicVideoItem)?.PlayCommand?.Execute(null); return Task.CompletedTask; });
            Model.RelatedContent.HohoemaPlaylist.PlayCommand = Model.HohoemaPlaylist.PlayCommand;
            Func<NiconicoDiagnostics.Core.VideoSummary, ClassicVideoItem> card = video => video == null || !ClassicSettingsState.AllowsVideo(video) ? null :
                new ClassicVideoItem { Video = video, PlayCommand = new ClassicCommand(_ => play(video.Id)) };
            watch.PropertyChanged += (s, e) => {
                if (e.PropertyName == nameof(watch.NextPart)) Model.RelatedContent.NextVideo = card(watch.NextPart);
                if (e.PropertyName == nameof(watch.JumpVideo)) Model.RelatedContent.JumpVideo = card(watch.JumpVideo);
                if (e.PropertyName == nameof(watch.RelatedLoading)) Model.RelatedContent.RelatedLoading = watch.RelatedLoading;
            };
        }
        static void AttachFlyouts(DependencyObject root)
        {
            var button = root as ButtonBase;
            if (button != null && FlyoutBase.GetAttachedFlyout(button) != null) button.Click += (s, e) => FlyoutBase.ShowAttachedFlyout((FrameworkElement)s);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) AttachFlyouts(VisualTreeHelper.GetChild(root, i));
        }
        static void DisableMissingCommands(DependencyObject root)
        {
            var button = root as ButtonBase;
            if (button?.GetBindingExpression(ButtonBase.CommandProperty) != null && button.Command == null) button.IsEnabled = false;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) DisableMissingCommands(VisualTreeHelper.GetChild(root, i));
        }
    }
    public sealed class ClassicSidePane { public string Kind { get; set; } public ClassicPlayerState Player { get; set; } }
    public sealed partial class CommentCommandEditer : UserControl { public CommentCommandEditer() { InitializeComponent(); } }
    public sealed partial class LivePlayerPage : Page
    {
        public TimeSpan ForwardSeekTime => TimeSpan.FromSeconds(30);
        public TimeSpan PreviewSeekTime => TimeSpan.FromSeconds(-10);
        public LivePlayerPage() { InitializeComponent(); InitializeLive(); }
    }
    public sealed partial class LiveSettingsSidePaneContent : UserControl { public LiveSettingsSidePaneContent() { InitializeComponent(); } }
    public sealed partial class VideoSettingsSidePaneContent : UserControl { public VideoSettingsSidePaneContent() { InitializeComponent(); ClassicSidePaneWiring.Settings(this); } }
    public sealed partial class LiveCommentsSidePaneContent : UserControl { public LiveCommentsSidePaneContent() { InitializeComponent(); } }
    public sealed partial class PlaylistSidePaneContent : UserControl { public PlaylistSidePaneContent() { InitializeComponent(); } }
    public sealed partial class RelatedVideosSidePaneContent : UserControl { public RelatedVideosSidePaneContent() { InitializeComponent(); RequestedTheme = ElementTheme.Dark; DataContextChanged += (s, e) => { var pane = e.NewValue as ClassicSidePane; if (pane != null) DataContext = pane.Player.RelatedContent; }; } }
}

