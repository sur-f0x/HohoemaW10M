using System;
using System.Reflection;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Views
{
    public static class ClassicUnconnectedPage
    {
        public static void Attach(Page page)
        {
            var original = page.Content as FrameworkElement;
            page.Content = null;
            var root = new Grid(); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition());
            var notice = new TextBlock { Text = "旧レイアウトを復元中です。この画面のデータ取得・操作は未接続です。", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 8, 12, 8), FontSize = 13 };
            root.Children.Add(notice);
            if (original != null) { Grid.SetRow(original, 1); root.Children.Add(original); }
            page.Content = root;
            page.Loaded += (s, e) => DisableActions(original);
        }
        static void DisableActions(DependencyObject root)
        {
            if (root == null) return;
            if (root is ButtonBase) ((ButtonBase)root).IsEnabled = false;
            if (root is TextBox && !((TextBox)root).IsReadOnly) ((TextBox)root).IsReadOnly = true;
            if (root is ToggleSwitch) ((ToggleSwitch)root).IsEnabled = false;
            if (root is ComboBox) ((ComboBox)root).IsEnabled = false;
            if (root is WebView) ((WebView)root).IsHitTestVisible = false;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) DisableActions(VisualTreeHelper.GetChild(root, i));
        }
    }
    public sealed class FollowTypeToSymbolIconConverter : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, string language) => value?.ToString() == "User" ? Symbol.Contact : value?.ToString() == "Channel" ? Symbol.Video : Symbol.List;
        public object ConvertBack(object value, Type type, object parameter, string language) => throw new NotSupportedException();
    }
}
namespace NicoPlayerHohoema.Views.TemplateSelector
{
    public sealed class ContentTemplateSelector : DataTemplateSelector
    {
        public DataTemplate ContentTemplate { get; set; } public DataTemplate DefaultTemplate { get; set; }
        protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) => item == null ? DefaultTemplate : ContentTemplate;
    }
}
namespace NicoPlayerHohoema.Views.StateTrigger
{
    public sealed class PointerFocusTrigger : StateTriggerBase
    {
        public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(nameof(Target), typeof(UIElement), typeof(PointerFocusTrigger), new PropertyMetadata(null, Changed));
        public UIElement Target { get => (UIElement)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
        static void Changed(DependencyObject value, DependencyPropertyChangedEventArgs args)
        {
            var trigger = (PointerFocusTrigger)value; var previous = args.OldValue as UIElement; var next = args.NewValue as UIElement;
            if (previous != null) { previous.PointerEntered -= trigger.Enter; previous.PointerExited -= trigger.Exit; }
            if (next != null) { next.PointerEntered += trigger.Enter; next.PointerExited += trigger.Exit; }
        }
        void Enter(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs args) => SetActive(true);
        void Exit(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs args) => SetActive(false);
    }
}
namespace NicoPlayerHohoema.Modern
{
    public sealed class ClassicCollectionEmptyConverter : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, string language)
        {
            var values = value as System.Collections.IEnumerable; if (values == null) return true;
            var iterator = values.GetEnumerator(); try { return !iterator.MoveNext(); } finally { (iterator as IDisposable)?.Dispose(); }
        }
        public object ConvertBack(object value, Type type, object parameter, string language) => throw new NotSupportedException();
    }
    public sealed class ClassicIdentityConverter : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, string language) => value;
        public object ConvertBack(object value, Type type, object parameter, string language) => value;
    }
    public sealed class ClassicDateConverter : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, string language) { DateTimeOffset date; return DateTimeOffset.TryParse(value?.ToString(), out date) ? date.ToLocalTime().ToString("yyyy/MM/dd HH:mm") : ""; }
        public object ConvertBack(object value, Type type, object parameter, string language) => throw new NotSupportedException();
    }
}
