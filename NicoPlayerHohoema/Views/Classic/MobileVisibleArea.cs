using System;
using NiconicoDiagnostics.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views
{
    // The shell template consumes Padding around the whole original layout.
    sealed class MobileVisibleArea
    {
        readonly Control shell;
        readonly ApplicationView view;
        readonly Window window;
        public MobileVisibleArea(Control shell)
        {
            this.shell = shell;
            if (Windows.System.Profile.AnalyticsInfo.VersionInfo.DeviceFamily != "Windows.Mobile") return;
            view = ApplicationView.GetForCurrentView(); window = Window.Current;
            if (!view.SetDesiredBoundsMode(ApplicationViewBoundsMode.UseCoreWindow)) return;
            view.VisibleBoundsChanged += (s, e) => Update();
            window.SizeChanged += (s, e) => Update();
            shell.Loaded += (s, e) => Update();
            Update();
        }
        void Update()
        {
            try
            {
                var bounds = window.Bounds; var visible = view.VisibleBounds;
                var inset = ViewInsets.Calculate(bounds.X, bounds.Y, bounds.Width, bounds.Height, visible.X, visible.Y, visible.Width, visible.Height);
                var padding = new Thickness(inset.Left, inset.Top, inset.Right, inset.Bottom);
                if (shell.Padding != padding) shell.Padding = padding;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Mobile visible area failed: " + ex.GetType().Name); }
        }
    }
}
