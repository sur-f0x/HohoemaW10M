using System;
using System.Collections.ObjectModel;
using System.Reflection;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Markup;
namespace NicoPlayerHohoema.Views.TemplateSelector
{
    [ContentProperty(Name = "Template")]
    public sealed class ValueDataTemplate : DependencyObject { public object Value { get; set; } public DataTemplate Template { get; set; } }
    [ContentProperty(Name = "Templates")]
    public sealed class ValueDataTemplateSelector : DataTemplateSelector
    {
        public string PropertyName { get; set; }
        public string FieldName { get; set; }
        public bool ForceCompereWithString { get; set; }
        public DataTemplate Default { get; set; }
        public Collection<ValueDataTemplate> Templates { get; } = new Collection<ValueDataTemplate>();
        protected override DataTemplate SelectTemplateCore(object item, DependencyObject container)
        {
            var value = item;
            if (item != null && PropertyName != null) value = item.GetType().GetRuntimeProperty(PropertyName)?.GetValue(item);
            if (item != null && FieldName != null) value = item.GetType().GetRuntimeField(FieldName)?.GetValue(item);
            foreach (var entry in Templates) if (entry.Value?.ToString() == value?.ToString()) return entry.Template;
            return Default;
        }
    }
    public sealed class MenuSubPageTemplateSelector : DataTemplateSelector
    {
        public DataTemplate Video { get; set; } public DataTemplate Live { get; set; } public DataTemplate Empty { get; set; }
        protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) => item is ClassicShellMenu ? Video : Empty;
    }
}
namespace NicoPlayerHohoema.Views.StateTrigger
{
    public sealed class FocusTrigger : StateTriggerBase
    {
        public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(nameof(Target), typeof(UIElement), typeof(FocusTrigger), new PropertyMetadata(null, Changed));
        public UIElement Target { get => (UIElement)GetValue(TargetProperty); set => SetValue(TargetProperty, value); }
        static void Changed(DependencyObject value, DependencyPropertyChangedEventArgs args)
        {
            var trigger = (FocusTrigger)value;
            var previous = args.OldValue as UIElement; var next = args.NewValue as UIElement;
            if (previous != null) { previous.GotFocus -= trigger.GotFocus; previous.LostFocus -= trigger.LostFocus; }
            if (next != null) { next.GotFocus += trigger.GotFocus; next.LostFocus += trigger.LostFocus; }
        }
        void GotFocus(object sender, RoutedEventArgs args) => SetActive(true);
        void LostFocus(object sender, RoutedEventArgs args) => SetActive(false);
    }
}
