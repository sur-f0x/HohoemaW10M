using System;
using System.Threading.Tasks;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;
using Windows.UI.Core;
namespace NicoPlayerHohoema.Modern
{
    // Keep the player's automatic SMTC lifecycle. Mobile's music shell uses
    // Title/Artist, including for the audio of a video playing in the background.
    sealed class SystemPlaybackControls
    {
        readonly MediaPlayer player;
        readonly CoreDispatcher dispatcher;
        readonly Func<Task> next;
        string title, owner, thumbnail;
        bool closed;
        public SystemPlaybackControls(MediaPlayer player, CoreDispatcher dispatcher, Func<Task> next)
        {
            this.player = player; this.dispatcher = dispatcher; this.next = next;
            player.AudioCategory = MediaPlayerAudioCategory.Media;
            player.CommandManager.IsEnabled = true;
            player.CommandManager.PreviousBehavior.EnablingRule = MediaCommandEnablingRule.Never;
            player.CommandManager.NextBehavior.EnablingRule = MediaCommandEnablingRule.Never;
            player.CommandManager.NextReceived += NextReceived;
            player.MediaOpened += (s, e) => {
                var controls = player.SystemMediaTransportControls;
                System.Diagnostics.Debug.WriteLine("SMTC MediaOpened: automatic=" + player.CommandManager.IsEnabled + " enabled=" + controls.IsEnabled + " play=" + controls.IsPlayEnabled + " pause=" + controls.IsPauseEnabled);
            };
        }
        public void SetNextAvailable(bool available) { if(!closed)player.CommandManager.NextBehavior.EnablingRule = available ? MediaCommandEnablingRule.Always : MediaCommandEnablingRule.Never; }
        public void Shutdown()
        {
            if(closed)return;closed=true;
            player.CommandManager.NextReceived-=NextReceived;
            player.CommandManager.IsEnabled=false;
            var controls=player.SystemMediaTransportControls;
            controls.PlaybackStatus=MediaPlaybackStatus.Closed;
            controls.IsEnabled=false;
            controls.DisplayUpdater.ClearAll();controls.DisplayUpdater.Update();
        }
        public void Clear()
        {
            title = owner = thumbnail = null;
            SetNextAvailable(false);
            // Source removal lets CommandManager withdraw the old session.
        }
        public void SetVideo(string title, string owner, string thumbnail = null)
        {
            if(closed)return;
            this.title = title; this.owner = owner;
            if (thumbnail != null) this.thumbnail = thumbnail;
            var item = player.Source as MediaPlaybackItem;
            if (item != null) ApplyMetadata(item);
        }
        public void SetSource(MediaSource source)
        {
            if(closed){source?.Dispose();return;}
            var item = new MediaPlaybackItem(source);
            ApplyMetadata(item);
            player.Source = item;
        }
        void ApplyMetadata(MediaPlaybackItem item)
        {
            var display = item.GetDisplayProperties();
            display.Type = MediaPlaybackType.Music;
            display.MusicProperties.Title = title ?? "";
            display.MusicProperties.Artist = owner ?? "";
            Uri image;
            if (Uri.TryCreate(thumbnail, UriKind.Absolute, out image) && (image.Scheme == "https" || image.Scheme == "ms-appdata"))
                display.Thumbnail = RandomAccessStreamReference.CreateFromUri(image);
            item.ApplyDisplayProperties(display);
            System.Diagnostics.Debug.WriteLine("SMTC metadata applied: type=Music ownerPresent=" + !string.IsNullOrWhiteSpace(owner));
        }
        async void NextReceived(MediaPlaybackCommandManager sender, MediaPlaybackCommandManagerNextReceivedEventArgs args)
        {
            args.Handled = true;
            var deferral = args.GetDeferral();
            try
            {
                await dispatcher.RunAsync(CoreDispatcherPriority.Normal, async () => {
                    try { if(!closed)await next(); }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("System next failed: " + ex.GetType().Name); }
                    finally { deferral.Complete(); }
                });
            }
            catch (Exception ex) { deferral.Complete(); System.Diagnostics.Debug.WriteLine("System next dispatch failed: " + ex.GetType().Name); }
        }
    }
}
