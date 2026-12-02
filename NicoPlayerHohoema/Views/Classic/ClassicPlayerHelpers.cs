using System;
using System.Reflection;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Modern
{
    public sealed class ClassicPlayerConverter : IValueConverter
    {
        public string Mode { get; set; }
        public object Convert(object value, Type type, object parameter, string language)
        {
            if (Mode == "Transparent") { var color = value is Color ? (Color)value : Colors.Transparent; return Color.FromArgb(0, color.R, color.G, color.B); }
            if (Mode == "Opacity") return value is bool && (bool)value ? 1.0 : 0.4;
            double number; if (value is TimeSpan) number = ((TimeSpan)value).TotalSeconds;
            else if (!double.TryParse(value?.ToString(), out number)) number = 0;
            if (Mode == "Volume") return Math.Round(number * 100).ToString();
            if (Mode == "Number") return number.ToString("N0");
            var time = TimeSpan.FromSeconds(Math.Abs(number));
            return (number < 0 ? "-" : "") + ((int)time.TotalMinutes).ToString() + ":" + time.Seconds.ToString("00");
        }
        public object ConvertBack(object value, Type type, object parameter, string language) => throw new NotSupportedException();
    }
}
namespace NicoPlayerHohoema.Views.Converters
{
    public sealed class StringToUriConverter : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, string language) { Uri uri; return Uri.TryCreate(value as string, UriKind.Absolute, out uri) ? uri : null; }
        public object ConvertBack(object value, Type type, object parameter, string language) => value?.ToString();
    }
}
namespace NicoPlayerHohoema.Views.TemplateSelector
{
    public sealed class PlayerSidePaneContentTemplateSelecter : DataTemplateSelector
    {
        public DataTemplate Empty { get; set; } public DataTemplate Playlist { get; set; } public DataTemplate Comments { get; set; } public DataTemplate Settings { get; set; } public DataTemplate RelatedVideos { get; set; }
        protected override DataTemplate SelectTemplateCore(object item, DependencyObject container)
        { var pane = item as ClassicSidePane; return pane?.Kind == "RelatedVideos" ? RelatedVideos : pane?.Kind == "Playlist" ? Playlist : pane?.Kind == "Setting" ? Settings : pane?.Kind == "Comments" ? Comments : Empty; }
    }
}
namespace NicoPlayerHohoema.Views.StateTrigger
{
    public sealed class IsSupportCompactOverlayTrigger : StateTriggerBase
    {
        public IsSupportCompactOverlayTrigger() { SetActive(ApplicationView.GetForCurrentView().IsViewModeSupported(ApplicationViewMode.CompactOverlay)); }
    }
    public sealed class CompactOverlayViewModeTrigger : StateTriggerBase
    {
        public CompactOverlayViewModeTrigger() { var view = ApplicationView.GetForCurrentView(); view.VisibleBoundsChanged += (s, e) => SetActive(view.ViewMode == ApplicationViewMode.CompactOverlay); SetActive(view.ViewMode == ApplicationViewMode.CompactOverlay); }
    }
    public sealed class WindowActiveTrigger : StateTriggerBase
    {
        public bool Inverted { get; set; }
        public WindowActiveTrigger() { Window.Current.Activated += (s, e) => SetActive((e.WindowActivationState != Windows.UI.Core.CoreWindowActivationState.Deactivated) != Inverted); }
    }
}
namespace NicoPlayerHohoema.Views.Controls
{
    // UI-only replacement for the original reactive animation helper.
    public sealed class TransientContainer : ContentControl
    {
        readonly DispatcherTimer timer = new DispatcherTimer();
        public TimeSpan DisplayDuration { get; set; } = TimeSpan.FromSeconds(2.5);
        public bool IsAutoHideEnabled { get; set; } = true;
        public TransientContainer()
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Visibility = Visibility.Collapsed;
            RegisterPropertyChangedCallback(ContentProperty, (s, p) =>
            {
                timer.Stop(); Visibility = Content == null ? Visibility.Collapsed : Visibility.Visible;
                if (Content != null && IsAutoHideEnabled) { timer.Interval = DisplayDuration; timer.Start(); }
            });
            timer.Tick += (s, e) => { timer.Stop(); Visibility = Visibility.Collapsed; };
            Unloaded += (s, e) => timer.Stop();
        }
    }
}
