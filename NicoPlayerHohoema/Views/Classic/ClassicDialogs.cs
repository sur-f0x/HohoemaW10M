using System;
using System.Collections;
using System.Collections.Generic;
using System.Windows.Input;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Dialogs
{
    public sealed partial class MultiChoiceDialog : ContentDialog
    {
        public IEnumerable Items { get; set; }
        public string DisplayMemberPath { get; set; } = "";
        public IList<object> SelectedItems => Choices.SelectedItems;
        public IList<object> InitialSelection { get; } = new List<object>();
        public MultiChoiceDialog()
        {
            InitializeComponent();
            Loaded += (s, e) => { Choices.ItemsSource = Items; Choices.DisplayMemberPath = DisplayMemberPath; foreach (var item in InitialSelection) if (!Choices.SelectedItems.Contains(item)) Choices.SelectedItems.Add(item); };
        }
    }
    public sealed partial class MarkdownTextDialog : ContentDialog
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(MarkdownTextDialog), new PropertyMetadata(""));
        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
        public MarkdownTextDialog() { InitializeComponent(); }
    }
    public sealed partial class NiconicoLoginDialog : ContentDialog
    {
        public NiconicoLoginDialog()
        {
            InitializeComponent(); IsPrimaryButtonEnabled = false;
            MailTextBox.IsEnabled = false; PasswordBox.IsEnabled = false; IsRememberPasswordToggle.IsEnabled = false;
            WarningTextBlock.Text = "この認証画面のログイン処理は未接続です。";
        }
    }
    public sealed partial class NiconicoTwoFactorAuthDialog : ContentDialog
    {
        public Views.ClassicNotifyValue<bool> NowLoading { get; } = new Views.ClassicNotifyValue<bool>();
        public NiconicoTwoFactorAuthDialog() { InitializeComponent(); IsPrimaryButtonEnabled = false; }
    }
    public sealed class ClassicTextInputState
    {
        public string Title {get;set;}
        public string PlaceholderText {get;set;}
        public Views.ClassicNotifyValue<string> Text {get;}=new Views.ClassicNotifyValue<string>();
        public Views.ClassicNotifyValue<bool> IsValid {get;}=new Views.ClassicNotifyValue<bool>();
    }
    public sealed partial class TextInputDialog : ContentDialog
    {
        public ClassicTextInputState Model {get;}=new ClassicTextInputState();
        public TextInputDialog() { InitializeComponent();DataContext=Model; }
        public void Configure(string title,string text){Model.Title=title;Model.Text.Value=text;Model.IsValid.Value=true;DataContext=null;DataContext=Model;}
    }
    public sealed class ContentSelectContainerTemplateSelector : DataTemplateSelector
    {
        public DataTemplate List { get; set; } public DataTemplate InputText { get; set; }
        protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) => item is string ? InputText : List;
    }
    static class ClassicUnconnectedDialog
    {
        public static void Attach(ContentDialog dialog) { dialog.IsPrimaryButtonEnabled = false; dialog.Loaded += (s, e) => Disable(dialog.Content as DependencyObject); }
        static void Disable(DependencyObject root)
        {
            if (root == null) return;
            if (root is Control) ((Control)root).IsEnabled = false;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) Disable(VisualTreeHelper.GetChild(root, i));
        }
    }
}
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicIntroductionCommand : ICommand
    {
        public string Target { get; set; }
        public bool CanExecute(object value) => Window.Current.Content is MenuNavigatePageBase;
        public void Execute(object value) => (Window.Current.Content as MenuNavigatePageBase)?.Navigate(Target);
        public event EventHandler CanExecuteChanged { add { } remove { } }
    }
}
