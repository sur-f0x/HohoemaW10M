using System;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Windows.Storage;
namespace NicoPlayerHohoema.Modern
{
    sealed class WatchLaterService
    {
        readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        async Task<SavedVideoCollection> Read()
        {
            var file=await ApplicationData.Current.LocalFolder.TryGetItemAsync("watch-later.json") as StorageFile;
            return SavedVideoCollection.Parse(file==null?null:await FileIO.ReadTextAsync(file));
        }
        public async Task<SavedVideoCollection> LoadAsync()
        {await gate.WaitAsync();try{return await Read();}finally{gate.Release();}}
        public async Task<SavedVideoCollection> SetAsync(string id,string title,bool saved)
        {
            await gate.WaitAsync();
            try
            {
                var data=await Read();
                if(saved)data.Add(id,title,System.DateTimeOffset.Now);else data.Remove(id);
                var file=await ApplicationData.Current.LocalFolder.CreateFileAsync("watch-later.tmp",CreationCollisionOption.ReplaceExisting);
                await FileIO.WriteTextAsync(file,data.ToJson());
                await file.RenameAsync("watch-later.json",NameCollisionOption.ReplaceExisting);
                return data;
            }
            finally{gate.Release();}
        }
    }
}


