using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
namespace NicoPlayerHohoema.Views
{
    // One explicit condition avoids competing inverse/multi-trigger priorities.
    public sealed class PlayerRotationTrigger : StateTriggerBase
    {
        public static readonly DependencyProperty EnabledProperty=DependencyProperty.Register(nameof(Enabled),typeof(bool),typeof(PlayerRotationTrigger),new PropertyMetadata(false,Changed));
        public static readonly DependencyProperty SmallWindowProperty=DependencyProperty.Register(nameof(SmallWindow),typeof(bool),typeof(PlayerRotationTrigger),new PropertyMetadata(false,Changed));
        public static readonly DependencyProperty ForControlProperty=DependencyProperty.Register(nameof(ForControl),typeof(bool),typeof(PlayerRotationTrigger),new PropertyMetadata(false,Changed));
        public bool Enabled {get=>(bool)GetValue(EnabledProperty);set=>SetValue(EnabledProperty,value);}
        public bool SmallWindow {get=>(bool)GetValue(SmallWindowProperty);set=>SetValue(SmallWindowProperty,value);}
        public bool ForControl {get=>(bool)GetValue(ForControlProperty);set=>SetValue(ForControlProperty,value);}
        readonly Window window;
        public PlayerRotationTrigger(){window=Window.Current;if(window!=null){window.SizeChanged+=(s,e)=>Update();Update();}}
        static void Changed(DependencyObject target,DependencyPropertyChangedEventArgs args)=>((PlayerRotationTrigger)target).Update();
        void Update()
        {
            if(window==null){SetActive(false);return;}
            bool portrait=window.Bounds.Height>window.Bounds.Width;
            bool touch=UIViewSettings.GetForCurrentView().UserInteractionMode==UserInteractionMode.Touch;
            SetActive(touch&&(ForControl?(Enabled||portrait):(Enabled&&portrait&&!SmallWindow)));
        }
    }
}
