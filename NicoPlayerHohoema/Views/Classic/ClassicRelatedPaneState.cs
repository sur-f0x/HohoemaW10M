using System.Collections.ObjectModel;
using System.ComponentModel;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicRelatedPaneState : INotifyPropertyChanged
    {
        public ClassicRelatedPaneState()
        {
            OtherVideos.CollectionChanged += (s, e) => Changed(nameof(OtherVideos));
            Videos.CollectionChanged += (s, e) => Changed(nameof(Videos));
        }
        ClassicVideoItem jump, next;
        bool loading;
        public ClassicVideoItem JumpVideo { get => jump; set { jump = value; Changed(nameof(JumpVideo)); } }
        public ClassicVideoItem NextVideo { get => next; set { next = value; Changed(nameof(NextVideo)); } }
        public ClassicVideoItem CurrentVideo { get; set; }
        public ObservableCollection<ClassicVideoItem> OtherVideos { get; } = new ObservableCollection<ClassicVideoItem>();
        public ObservableCollection<ClassicVideoItem> Videos { get; } = new ObservableCollection<ClassicVideoItem>();
        public object[] Mylists { get; } = new object[0];
        public ClassicPageCommands PageManager { get; } = new ClassicPageCommands();
        public ClassicPlaylistCommands HohoemaPlaylist { get; } = new ClassicPlaylistCommands();
        public bool RelatedLoading { get => loading; set { loading = value; Changed(nameof(RelatedLoading)); } }
        public event PropertyChangedEventHandler PropertyChanged;
        void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
