using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
namespace NicoPlayerHohoema.Modern
{
    public sealed class HomeViewModel:INotifyPropertyChanged
    {
        readonly NiconicoApiClient api=new NiconicoApiClient();readonly HistoryService history;
        readonly CancellationTokenSource cancellation=new CancellationTokenSource();int page;
        string status="ランキングを読み込みます。";bool busy,hasNext;
        RankingGenre selectedGenre;public RankingGenre SelectedGenre {get=>selectedGenre;set{selectedGenre=value;Changed(nameof(SelectedGenre));}}
        public string Term {get;set;}="24h";
        public ObservableCollection<RankingGenre> Genres {get;}=new ObservableCollection<RankingGenre>();
        public ObservableCollection<VideoSummary> Ranking {get;}=new ObservableCollection<VideoSummary>();
        public ObservableCollection<VideoSummary> Recent {get;}=new ObservableCollection<VideoSummary>();
        public string Status {get=>status;private set{status=value;Changed(nameof(Status));}}
        public bool IsBusy {get=>busy;private set{busy=value;Changed(nameof(IsBusy));}}
        public bool HasNext {get=>hasNext;private set{hasNext=value;Changed(nameof(HasNext));}}
        string activeGenre,activeTerm;
        internal HomeViewModel(HistoryService history){this.history=history;}
        public event PropertyChangedEventHandler PropertyChanged;
        void Changed(string name)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
        int historyVersion;
        public async Task RefreshHistoryAsync()
        {
            int version = ++historyVersion;
            var items = await history.LoadAsync();
            if (version != historyVersion) return;
            Recent.Clear();
            foreach (var video in items) Recent.Add(video);
            if (System.Linq.Enumerable.Any(items, video => string.IsNullOrEmpty(video.Thumbnail)))
            {
                await history.RestoreMissingThumbnailsAsync();
                items = await history.LoadAsync();
                if (version != historyVersion) return;
                Recent.Clear();
                foreach (var video in items) Recent.Add(video);
            }
        }
        public async Task LoadGenresAsync()
        {
            if(Genres.Count>0)return;
            var genres=await new RankingService(api).GetGenresAsync(cancellation.Token);
            foreach(var genre in genres)Genres.Add(genre);
            if(Genres.Count>0)SelectedGenre=Genres[0];
        }
        public async Task LoadAsync(bool more=false)
        {
            if(IsBusy)return;IsBusy=true;
            try
            {
                if(Genres.Count==0)await LoadGenresAsync();
                if(!more){activeGenre=SelectedGenre.Key;activeTerm=Term;page=0;Ranking.Clear();HasNext=false;}
                System.Diagnostics.Debug.WriteLine("Ranking HTTP request begin");
                var result=await new RankingService(api).GetAsync(activeGenre,activeTerm,page+1,cancellation.Token);
                System.Diagnostics.Debug.WriteLine("Ranking HTTP response parsed: "+result.Items.Count);
                foreach(var v in result.Items)Ranking.Add(v);page++;HasNext=result.HasNext;Status=Ranking.Count+"件を表示";
            }
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Ranking failed: "+ex);Status="ランキングを取得できませんでした。再読み込みしてください。";}
            finally{IsBusy=false;}
        }
        public async Task RemoveHistoryAsync(string id)
        {
            await history.RemoveAsync(id);
            await RefreshHistoryAsync();
        }
        public async Task ClearHistoryAsync(){await history.ClearAsync();Recent.Clear();}
    }
}


