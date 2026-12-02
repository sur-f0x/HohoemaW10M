using System;
using NiconicoDiagnostics.Core;
using NicoPlayerHohoema.Modern;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views
{
    public sealed partial class ClassicSavedVideosPage : Page
    {
        readonly WatchLaterViewModel model;
        readonly Func<string, System.Threading.Tasks.Task> play;
        public ClassicSavedVideosPage(WatchLaterViewModel model, Func<string, System.Threading.Tasks.Task> play)
        {
            InitializeComponent();
            this.model = model;
            this.play = play;
            DataContext = model;
            Loaded += async (s, e) => await model.LoadAsync();
        }
        async void VideoClicked(object sender, ItemClickEventArgs e)
        {
            try { await play(((SavedVideo)e.ClickedItem).Id); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Saved playback failed: " + ex); }
        }
        async void RemoveClicked(object sender, RoutedEventArgs e) { await model.RemoveAsync(((Button)sender).Tag as SavedVideo); }
        async void ReloadClicked(object sender, RoutedEventArgs e) { await model.LoadAsync(); }
    }
}
