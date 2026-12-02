using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
namespace NicoPlayerHohoema.Modern
{
    public sealed class SearchViewModel:INotifyPropertyChanged,IDisposable
    {
        readonly NiconicoApiClient api=new NiconicoApiClient();CancellationTokenSource request;int page;
        public ObservableCollection<VideoSummary> Results {get;}=new ObservableCollection<VideoSummary>();
        string activeKeyword="";string keyword="",status="キーワードで検索、または動画IDを指定してください。";bool busy,hasNext;
        public string Keyword {get=>keyword;set{keyword=value;Changed(nameof(Keyword));}}
        public string Status {get=>status;private set{status=value;Changed(nameof(Status));}}
        public bool IsBusy {get=>busy;private set{busy=value;Changed(nameof(IsBusy));}}
        public bool HasNext {get=>hasNext;private set{hasNext=value;Changed(nameof(HasNext));}}
        int modeIndex,sortIndex,tagVersion;
        VideoSearchMode activeMode;VideoSearchOrder activeOrder;
        Task running=Task.CompletedTask;
        public int ModeIndex {get=>modeIndex;set{if(value<0||value>1)return;modeIndex=value;Changed(nameof(ModeIndex));}}
        public int SortIndex {get=>sortIndex;set{if(value<0||value>3)return;sortIndex=value;Changed(nameof(SortIndex));}}
        public async Task SearchTagAsync(string tag)
        {
            int version=++tagVersion;request?.Cancel();await running;
            if(version!=tagVersion)return;
            Keyword=tag;ModeIndex=1;await SearchAsync();
        }
        public Task SearchAsync(bool more=false)
        {
            if(IsBusy)return Task.CompletedTask;
            return running=RunSearchAsync(more);
        }
        public event PropertyChangedEventHandler PropertyChanged;
        void Changed(string name)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
        async Task RunSearchAsync(bool more=false)
        {
            if(IsBusy)return;
            if(string.IsNullOrWhiteSpace(Keyword)){Status="キーワードを入力してください。";return;}
            request?.Cancel();request?.Dispose();request=new CancellationTokenSource();
            IsBusy=true;
            if(!more){activeKeyword=Keyword.Trim();activeMode=(VideoSearchMode)ModeIndex;activeOrder=(VideoSearchOrder)SortIndex;page=0;Results.Clear();HasNext=false;}
            try
            {
                var result=await new SearchService(api).SearchAsync(activeKeyword,activeMode,activeOrder,page+1,request.Token);
                foreach(var video in result.Items)Results.Add(video);
                page++;HasNext=result.HasNext;Status=result.TotalCount.ToString("N0")+"件中 "+Results.Count+"件を表示";
            }
            catch(OperationCanceledException){}
            catch(Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Search failed: "+ex.GetType().Name+(ex is ApiException?" HTTP="+((ApiException)ex).Status:""));
                Status="検索できませんでした。出力ログを確認し、再試行してください。";
            }
            finally {IsBusy=false;}
        }
        public void Dispose(){request?.Cancel();request?.Dispose();api.Dispose();}
    }
}



