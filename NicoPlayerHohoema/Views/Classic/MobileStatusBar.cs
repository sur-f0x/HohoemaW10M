using System;
using Windows.Foundation.Metadata;
using Windows.UI.ViewManagement;
namespace NicoPlayerHohoema.Views
{
    internal static class MobileStatusBar
    {
        static bool requested, applied, running;
        public static void SetHidden(bool hidden)
        {
            if (!ApiInformation.IsTypePresent("Windows.UI.ViewManagement.StatusBar")) return;
            requested = hidden;
            if (!running) ApplyAsync();
        }
        static async void ApplyAsync()
        {
            running = true;
            try
            {
                var bar = StatusBar.GetForCurrentView();
                while (applied != requested)
                {
                    bool next = requested;
                    if (next) await bar.HideAsync(); else await bar.ShowAsync();
                    applied = next;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Status bar update failed: " + ex); }
            finally { running = false; }
        }
    }
}
