using System;
using System.Reflection;
using System.Windows.Input;
using NicoPlayerHohoema.Modern;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicQualityChoice
    {
        public string Value { get; set; }
        public int Index { get; set; }
        public bool IsAvairable => true;
        public bool Available => true;
        public override string ToString() => Value;
    }
    public sealed class ClassicPlayerSettingsState
    {
        public ClassicQualityChoice[] VideoPlayingQualityList => player.VideoQualities;
        public ClassicNotifyValue<ClassicQualityChoice> VideoPlayingQuality { get; } = new ClassicNotifyValue<ClassicQualityChoice>();
        public double[] VideoPlaybackRateList => player.PlaybackRateList;
        public ClassicNotifyValue<double> VideoPlaybackRate => player.PlaybackRate;
        public ClassicNotifyValue<double> CommentOpacity => player.CommentOpacity;
        public ClassicNotifyValue<double> CommentFontScale => player.CommentFontScale;
        public ClassicNotifyValue<double> CommentDisplayDuration => player.CommentDisplayDuration;
        public ClassicNotifyValue<Color> CommentColor => player.CommentDefaultColor;
        public Color[] CommentColorList { get; } = { Colors.White, Colors.Red, Colors.Yellow, Colors.Lime, Colors.Cyan, Colors.Blue, Colors.Black };
        public SettingsViewModel Playback => player.Preferences;
        public ICommand SetPlaybackRateCommand => player.SetPlaybackRateCommand;
        public string[] PlaylistEndActionList { get; } = { "停止", "この動画を繰り返す" };
        public ClassicNotifyValue<string> PlaylistEndAction { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<bool> AutoMoveNextVideoOnPlaylistEmpty { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> NGCommentKeywordEnable { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<string> NGCommentKeywords { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<string> NGCommentKeywordError { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<bool> CommentGlassMowerEnable { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<double> ForwardSeekSeconds { get; } = new ClassicNotifyValue<double>();
        public ClassicNotifyValue<double> BackSeekSeconds { get; } = new ClassicNotifyValue<double>();
        public ClassicNotifyValue<int> SleepTimerIndex => player.SleepTimerIndex;
        public ClassicNotifyValue<string> SleepTimerStatus => player.SleepTimerStatus;
        readonly ClassicPlayerState player;
        public ClassicPlayerSettingsState(ClassicPlayerState player)
        {
            this.player = player;
            PlaylistEndAction.Value = PlaylistEndActionList[player.Preferences.RepeatVideo ? 1 : 0];
            AutoMoveNextVideoOnPlaylistEmpty.Value = player.Preferences.AutoPlayNext;
            NGCommentKeywordEnable.Value = player.Preferences.NGCommentEnabled;
            NGCommentKeywords.Value = player.Preferences.NGCommentPatterns;
            CommentGlassMowerEnable.Value = player.Preferences.GrassMower;
            ForwardSeekSeconds.Value = player.Preferences.ForwardSeekSeconds;
            BackSeekSeconds.Value = player.Preferences.BackSeekSeconds;
            PlaylistEndAction.PropertyChanged += (s, e) => player.Preferences.RepeatVideo = PlaylistEndAction.Value == PlaylistEndActionList[1];
            AutoMoveNextVideoOnPlaylistEmpty.PropertyChanged += (s, e) => player.Preferences.AutoPlayNext = AutoMoveNextVideoOnPlaylistEmpty.Value;
            NGCommentKeywordEnable.PropertyChanged += (s, e) => player.Preferences.NGCommentEnabled = NGCommentKeywordEnable.Value;
            NGCommentKeywords.PropertyChanged += (s, e) =>
            {
                var filter = new NiconicoDiagnostics.Core.CommentFilter();
                filter.Configure(true, NGCommentKeywords.Value, false);
                NGCommentKeywordError.Value = filter.Error;
                player.Preferences.NGCommentPatterns = NGCommentKeywords.Value;
            };
            CommentGlassMowerEnable.PropertyChanged += (s, e) => player.Preferences.GrassMower = CommentGlassMowerEnable.Value;
            ForwardSeekSeconds.PropertyChanged += (s, e) => player.Preferences.ForwardSeekSeconds = ForwardSeekSeconds.Value;
            BackSeekSeconds.PropertyChanged += (s, e) => player.Preferences.BackSeekSeconds = BackSeekSeconds.Value;
            VideoPlayingQuality.Value = VideoPlayingQualityList[player.Preferences.QualityIndex];
            VideoPlayingQuality.PropertyChanged += (s, e) => { if (VideoPlayingQuality.Value != null) player.Preferences.QualityIndex = VideoPlayingQuality.Value.Index; };
        }
    }
    public static class ClassicSidePaneWiring
    {
        public static void Settings(UserControl view)
        {
            view.DataContextChanged += (s, e) => { var pane = e.NewValue as ClassicSidePane; if (pane != null) view.DataContext = new ClassicPlayerSettingsState(pane.Player); };
            view.Loaded += (s, e) => DisableMissing(view);
        }
        static void DisableMissing(DependencyObject root)
        {
            var element = root as FrameworkElement;
            DependencyProperty property = element is ToggleSwitch ? ToggleSwitch.IsOnProperty : element is ComboBox ? Selector.SelectedItemProperty : element is Slider ? RangeBase.ValueProperty : element is TextBox ? TextBox.TextProperty : element is WinRTXamlToolkit.Controls.NumericUpDown ? WinRTXamlToolkit.Controls.NumericUpDown.ValueProperty : null;
            if (element != null && property != null)
            {
                var binding = element.GetBindingExpression(property);
                string path = binding?.ParentBinding.Path?.Path;
                if (path != null && !HasPath(element.DataContext, path)) { ((Control)element).IsEnabled = false; ToolTipService.SetToolTip(element, "この設定は未接続です。"); }
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) DisableMissing(VisualTreeHelper.GetChild(root, i));
        }
        static bool HasPath(object item, string path)
        {
            foreach (var part in path.Split('.'))
            { if (item == null) return false; var property = item.GetType().GetRuntimeProperty(part); if (property == null) return false; item = property.GetValue(item); }
            return true;
        }
    }
}
