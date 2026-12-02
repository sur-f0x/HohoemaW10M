using System;
using System.Diagnostics;
using Windows.UI.Xaml;
namespace NicoPlayerHohoema
{
    internal static class StartupTrace
    {
        static int sequence;
        public static void Mark(string phase) => Debug.WriteLine("STARTUP " + (++sequence).ToString("D3") + " " + phase);
        public static T Create<T>(string name, Func<T> create)
        { Mark(name + " begin"); var result = create(); Mark(name + " complete"); return result; }
        public static void Observe(string name, FrameworkElement element)
        {
            bool loaded = false;
            element.Loading += (s, e) => Mark(name + " Loading");
            element.Loaded += (s, e) => { loaded = true; Mark(name + " Loaded"); };
            element.Unloaded += (s, e) => loaded = false;
            EventHandler<object> layout = null;
            layout = (s, e) => { if (!loaded) return; element.LayoutUpdated -= layout; Mark(name + " first loaded layout complete"); };
            element.LayoutUpdated += layout;
        }
    }
}
