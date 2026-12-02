using System;
using System.Threading.Tasks;
namespace NicoPlayerHohoema.Modern
{
    static class OfficialWebsite
    {
        public static async Task<bool> OpenAsync(Uri uri) => await Windows.System.Launcher.LaunchUriAsync(uri,
            new Windows.System.LauncherOptions { IgnoreAppUriHandlers = true });
    }
}
