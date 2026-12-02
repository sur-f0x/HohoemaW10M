using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;
using NicoPlayerHohoema.Modern;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Views
{
    public sealed partial class SettingsPage : Page
    {
        public ClassicSettingsState Model { get; } = new ClassicSettingsState();

        public SettingsPage()
        {
            InitializeComponent(); DataContext = Model;
            Loaded += async (s, e) =>
            {
                DisableUnconnected(Content as DependencyObject);
                await Model.LoadLicensesAsync();
            };
        }
        static void DisableUnconnected(DependencyObject root)
        {
            if (root == null) return;
            var element = root as FrameworkElement;
            // Missing adapters are visibly disabled instead of accepting changes
            // that would never affect the application.
            if (element?.DataContext is ClassicSettingsState)
            {
                var control = element as Control;
                DependencyProperty property = element is ToggleSwitch ? ToggleSwitch.IsOnProperty : element is Selector ? Selector.SelectedItemProperty : element is TextBox ? TextBox.TextProperty : null;
                var expression = property == null ? null : element.GetBindingExpression(property);
                string path = expression?.ParentBinding.Path?.Path;
                if (control != null && path != null && !ModelPathSupported(path))
                { control.IsEnabled = false; ToolTipService.SetToolTip(control, "この設定はまだ接続されていません。"); }
                var button = element as ButtonBase;
                if (button != null && button.GetBindingExpression(ButtonBase.CommandProperty) != null && button.Command == null)
                { button.IsEnabled = false; ToolTipService.SetToolTip(button, "この操作はまだ接続されていません。"); }
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) DisableUnconnected(VisualTreeHelper.GetChild(root, i));
        }
        static bool ModelPathSupported(string path) => path == "DefaultCacheQuality.Value" || path == "StartupPageType.Value" || path == "SelectedApplicationTheme.Value" || path == "IsDebugModeEnabled.Value" || path == "NGVideoTitleKeywordEnable.Value" || path == "NGVideoTitleKeywords.Value" || path == "IsDefaultFullScreen.Value";
    }
    public sealed class ClassicLicenseItem
    {
        public string Name { get; set; }
        public Uri Site { get; set; }
    }
    public sealed class ClassicSettingsState
    {
        const string Prefix = "Classic.UI.";
        public string VersionText => AppRelease.Version;
        public string[] ThemeList { get; } = { "システム設定", "ライト", "ダーク" };
        public string[] StartupPageTypeList { get; } = { "ランキング", "検索", "視聴履歴", "あとで見る" };
        public ClassicNotifyValue<string> StartupPageType { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<string> SelectedApplicationTheme { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<bool> IsDebugModeEnabled { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> NGVideoTitleKeywordEnable { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<string> NGVideoTitleKeywords { get; } = new ClassicNotifyValue<string>();
        public string NGVideoTitleKeywordError => null;
        public event EventHandler VideoFilterChanged;
        public static bool AllowsVideo(NiconicoDiagnostics.Core.VideoSummary video)
        {
            var values = ApplicationData.Current.LocalSettings.Values;
            if (!(values[Prefix + "NGTitleEnabled"] is bool) || !(bool)values[Prefix + "NGTitleEnabled"]) return true;
            var words = (values[Prefix + "NGTitleWords"] as string ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return !System.Linq.Enumerable.Any(words, word => !string.IsNullOrWhiteSpace(word) &&
                (video.Title ?? "").IndexOf(word.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
        }
        public ClassicNotifyValue<bool> IsDefaultFullScreen { get; } = new ClassicNotifyValue<bool>();
        public string[] AvairableCacheQualities => OfflineCacheService.Qualities;
        public ClassicNotifyValue<string> DefaultCacheQuality { get; } = new ClassicNotifyValue<string>();
        public bool ThemeChanged => false;
        public bool IsSupportedFeedbackHub => false;
        public System.Collections.ObjectModel.ObservableCollection<ClassicLicenseItem> LisenceItems { get; } =
            new System.Collections.ObjectModel.ObservableCollection<ClassicLicenseItem>();
        bool licensesLoaded, licensesLoading;
        public async Task LoadLicensesAsync()
        {
            if (licensesLoaded || licensesLoading) return;
            licensesLoading = true;
            try
            {
                var file = await StorageFile.GetFileFromApplicationUriAsync(new Uri("ms-appx:///Assets/LibLisencies/_lisence_summary.json"));
                var summary = Newtonsoft.Json.Linq.JObject.Parse(await FileIO.ReadTextAsync(file));
                foreach (var item in summary["items"])
                {
                    Uri site;
                    if (Uri.TryCreate((string)item["site"], UriKind.Absolute, out site) &&
                        (site.Scheme == "https" || site.Scheme == "http"))
                        LisenceItems.Add(new ClassicLicenseItem { Name = (string)item["name"], Site = site });
                }
                licensesLoaded = true;
            }
            catch (Exception ex)
            {
                LisenceItems.Clear();
                System.Diagnostics.Debug.WriteLine("Settings licenses failed: " + ex);
            }
            finally { licensesLoading = false; }
        }
        public Version CurrentVersion => new Version(VersionText);
        public ICommand ShowUpdateNoticeCommand { get; }
        public ICommand ShowErrorFilesFolderCommand { get; }
        public ICommand CopyVersionTextToClipboardCommand { get; }
        public ICommand ToggleFullScreenCommand { get; }
        public ClassicSettingsState()
        {
            DefaultCacheQuality.Value = AvairableCacheQualities[OfflineCacheService.QualityIndex];
            DefaultCacheQuality.PropertyChanged += (s, e) => {
                int index = Array.IndexOf(AvairableCacheQualities, DefaultCacheQuality.Value);
                if (index >= 0) OfflineCacheService.QualityIndex = index;
            };
            var values = ApplicationData.Current.LocalSettings.Values;
            IsDebugModeEnabled.Value = values[Prefix + "Debug"] is bool && (bool)values[Prefix + "Debug"];
            IsDebugModeEnabled.PropertyChanged += (s, e) => values[Prefix + "Debug"] = IsDebugModeEnabled.Value;
            ShowErrorFilesFolderCommand = new ClassicCommand(async _ =>
            {
                var folder = await ApplicationData.Current.LocalFolder.CreateFolderAsync("ErrorLogs", CreationCollisionOption.OpenIfExists);
                if (!await Windows.System.Launcher.LaunchFolderAsync(folder))
                    System.Diagnostics.Debug.WriteLine("Error log folder could not be opened: " + folder.Path);
            });
            ShowUpdateNoticeCommand = new ClassicCommand(async _ =>
            {
                var dialog = new NicoPlayerHohoema.Dialogs.MarkdownTextDialog {
                    Title = AppRelease.Name + " " + VersionText, PrimaryButtonText = "閉じる",
                    Text = "## 1.0\n\nWindows 10 Mobile向けに旧HohoemaのUIと現行ニコニコAPIを統合しました。\n\n動画ストリーミング、同期コメント・投稿、Cookieログイン、ランキング、検索、フォロー新着、マイリスト・あとで見る、キャッシュ、バックグラウンド再生、ライブタイル、生放送視聴に対応しています。\n\n生放送コメントなど未対応の機能と動作確認範囲は、プロジェクトのREADMEをご確認ください。"
                };
                await dialog.ShowAsync();
            });
            IsDefaultFullScreen.Value = values[Prefix + "DefaultFullScreen"] is bool && (bool)values[Prefix + "DefaultFullScreen"];
            IsDefaultFullScreen.PropertyChanged += (s, e) => values[Prefix + "DefaultFullScreen"] = IsDefaultFullScreen.Value;
            NGVideoTitleKeywordEnable.Value = values[Prefix + "NGTitleEnabled"] is bool && (bool)values[Prefix + "NGTitleEnabled"];
            NGVideoTitleKeywords.Value = values[Prefix + "NGTitleWords"] as string ?? "";
            NGVideoTitleKeywordEnable.PropertyChanged += (s, e) =>
            {
                values[Prefix + "NGTitleEnabled"] = NGVideoTitleKeywordEnable.Value;
                VideoFilterChanged?.Invoke(this, EventArgs.Empty);
            };
            NGVideoTitleKeywords.PropertyChanged += (s, e) =>
            {
                values[Prefix + "NGTitleWords"] = NGVideoTitleKeywords.Value;
                VideoFilterChanged?.Invoke(this, EventArgs.Empty);
            };
            StartupPageType.Value = values[Prefix + "Startup"] as string ?? StartupPageTypeList[0];
            SelectedApplicationTheme.Value = values[Prefix + "Theme"] as string ?? ThemeList[0];
            StartupPageType.PropertyChanged += (s, e) => values[Prefix + "Startup"] = StartupPageType.Value;
            SelectedApplicationTheme.PropertyChanged += (s, e) =>
            {
                values[Prefix + "Theme"] = SelectedApplicationTheme.Value;
                ApplyTheme();
            };
            CopyVersionTextToClipboardCommand = new ClassicCommand(_ =>
            {
                var data = new Windows.ApplicationModel.DataTransfer.DataPackage(); data.SetText(AppRelease.Name + " " + VersionText);
                Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data); return Task.CompletedTask;
            });
            ToggleFullScreenCommand = new ClassicCommand(_ =>
            {
                var view = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView();
                if (view.IsFullScreenMode) view.ExitFullScreenMode(); else view.TryEnterFullScreenMode();
                return Task.CompletedTask;
            });
        }
        public static void ApplyTheme(FrameworkElement target = null)
        {
            var root = target ?? Window.Current.Content as FrameworkElement;
            if (root == null) return;
            var theme = ApplicationData.Current.LocalSettings.Values[Prefix + "Theme"] as string;
            root.RequestedTheme = theme == "ライト" ? ElementTheme.Light : theme == "ダーク" ? ElementTheme.Dark : ElementTheme.Default;
        }
    }
}
