using System;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Windows.Storage;
namespace NicoPlayerHohoema.Modern
{
    sealed class PlaybackPositionService
    {
        readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
        async Task<PlaybackPositions> Read()
        {var file=await ApplicationData.Current.LocalFolder.TryGetItemAsync("playback-positions.json") as StorageFile;return PlaybackPositions.Parse(file==null?null:await FileIO.ReadTextAsync(file));}
        public async Task<double> GetAsync(string id)
        {await gate.WaitAsync();try{return (await Read()).Get(id);}finally{gate.Release();}}
        public async Task SaveAsync(string id,double position,double duration)
        {
            await gate.WaitAsync();
            try
            {
                var data=await Read();data.Record(id,position,duration,DateTimeOffset.Now);
                var file=await ApplicationData.Current.LocalFolder.CreateFileAsync("playback-positions.tmp",CreationCollisionOption.ReplaceExisting);
                await FileIO.WriteTextAsync(file,data.ToJson());await file.RenameAsync("playback-positions.json",NameCollisionOption.ReplaceExisting);
            }
            finally{gate.Release();}
        }
    }
}

