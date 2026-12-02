using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
namespace NicoPlayerHohoema.Modern
{
    public sealed class WatchLaterViewModel:INotifyPropertyChanged
    {
        readonly WatchLaterService service=new WatchLaterService();string currentId,currentTitle,status="この端末だけに保存します。";bool busy,loaded;
        readonly System.Collections.Generic.List<SavedVideo> allItems=new System.Collections.Generic.List<SavedVideo>();
        string filterText="";int sortIndex;
        public string FilterText {get=>filterText;set{filterText=value;Changed(nameof(FilterText));RefreshVisible();}}
        public int SortIndex {get=>sortIndex;set{if(value<0||value>2)return;sortIndex=value;Changed(nameof(SortIndex));RefreshVisible();}}
        void RefreshVisible()
        {
            Items.Clear();foreach(var item in SavedVideoQuery.Apply(allItems,FilterText,(SavedVideoSort)SortIndex))Items.Add(item);
            Status=allItems.Count==0?"保存した動画はありません。":Items.Count==0?"一致する動画はありません（保存 "+allItems.Count+"件）。":Items.Count+"件表示 / 保存 "+allItems.Count+"件";
        }
        public ObservableCollection<SavedVideo> Items {get;}=new ObservableCollection<SavedVideo>();
        public string Status {get=>status;private set{status=value;Changed(nameof(Status));}}
        public bool CanToggle=>loaded&&!busy&&currentId!=null;
        public bool CanEdit=>loaded&&!busy;
        public bool CanReload=>!busy;
        public string ToggleLabel=>allItems.Any(x=>x.Id==currentId)?"あとで見るから解除":"あとで見るに保存";
        public event PropertyChangedEventHandler PropertyChanged;
        void Changed(string name)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
        void Notify(){Changed(nameof(CanReload));Changed(nameof(CanToggle));Changed(nameof(CanEdit));Changed(nameof(ToggleLabel));}
        public void SetCurrent(VideoInfo video){currentId=video?.Id;currentTitle=video?.Title;Notify();}
        void Apply(SavedVideoCollection collection)
        {allItems.Clear();allItems.AddRange(collection.Items);RefreshVisible();Notify();}
        public async Task LoadAsync()
        {
            if(busy)return;busy=true;Notify();
            try{Apply(await service.LoadAsync());loaded=true;}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Watch later load failed: "+ex.GetType().Name);Status="保存一覧を読み込めませんでした。再読み込みしてください。";}
            finally{busy=false;Notify();}
        }
        public async Task ToggleCurrentAsync()
        {
            if(!CanToggle)return;
            string id=currentId,title=currentTitle;bool saved=!allItems.Any(x=>x.Id==id);
            await SetAsync(id,title,saved);
        }
        public async Task RemoveAsync(SavedVideo item)
        {if(CanEdit&&item!=null)await SetAsync(item.Id,item.Title,false);}
        public async Task<bool> SaveVideoAsync(VideoSummary video)
        {
            if(video==null||busy)return false;
            if (LoginSessionService.Current.Identity != null)
            {
                busy = true; Notify(); int revision = LoginSessionService.Current.Revision;
                try
                {
                    using (var api = new NiconicoApiClient())
                        await new AccountMylistService(api).AddAsync(new AccountMylist { IsWatchLater = true }, video.Id, System.Threading.CancellationToken.None);
                    if (revision != LoginSessionService.Current.Revision) return false;
                    Status = "アカウントの「あとで見る」に登録しました。"; return true;
                }
                catch (Exception ex) { Status = Views.AccountMylistActions.Failure("あとで見るの登録", ex); return false; }
                finally { busy = false; Notify(); }
            }
            if(!loaded)await LoadAsync();
            if(!loaded||busy)return false;
            return await SetAsync(video.Id,video.Title,true);
        }
        public async Task SaveCurrentAsync()
        {
            if (currentId != null) await SaveVideoAsync(new VideoSummary { Id = currentId, Title = currentTitle });
        }
        async Task<bool> SetAsync(string id,string title,bool saved)
        {
            busy=true;Notify();
            try{Apply(await service.SetAsync(id,title,saved));return true;}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Watch later save failed: "+ex.GetType().Name);Status=allItems.Count>=200&&saved?"保存上限は200件です。不要な動画を解除してください。":"変更を保存できませんでした。出力ログを確認してください。";return false;}
            finally{busy=false;Notify();}
        }
    }
}




