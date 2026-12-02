using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json;
using Windows.Storage;
namespace NicoPlayerHohoema.Modern
{
    sealed class HistoryService
    {
        readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        readonly SemaphoreSlim thumbnailGate = new SemaphoreSlim(1, 1);
        public async Task<IReadOnlyList<VideoSummary>> LoadAsync()
        {
            await gate.WaitAsync();
            try { return await Read(); }
            finally { gate.Release(); }
        }
        async Task<List<VideoSummary>> Read()
        {
            var file = await ApplicationData.Current.LocalFolder.TryGetItemAsync("watch-history.json") as StorageFile;
            if (file == null) return new List<VideoSummary>();
            try
            {
                return (JsonConvert.DeserializeObject<List<VideoSummary>>(await FileIO.ReadTextAsync(file)) ??
                    new List<VideoSummary>()).Where(video => video != null).ToList();
            }
            catch (JsonException)
            {
                System.Diagnostics.Debug.WriteLine("History invalid; ignored.");
                return new List<VideoSummary>();
            }
        }
        // Callers hold gate. Only public video metadata is serialized.
        async Task WriteAsync(IEnumerable<VideoSummary> history)
        {
            var safe = history.Take(50).Select(video => new {
                video.Id, video.Title, video.Views, video.Comments, video.Thumbnail
            });
            var file = await ApplicationData.Current.LocalFolder.CreateFileAsync("watch-history.tmp", CreationCollisionOption.ReplaceExisting);
            await FileIO.WriteTextAsync(file, JsonConvert.SerializeObject(safe));
            await file.RenameAsync("watch-history.json", NameCollisionOption.ReplaceExisting);
        }
        public async Task RecordAsync(VideoInfo video)
        {
            await gate.WaitAsync();
            try
            {
                var history = await Read();
                history.RemoveAll(item => item.Id == video.Id);
                history.Insert(0, new VideoSummary {
                    Id = video.Id, Title = video.Title, Views = video.Views, Thumbnail = video.Thumbnail
                });
                await WriteAsync(history);
            }
            finally { gate.Release(); }
        }
        public async Task<bool> RestoreMissingThumbnailsAsync()
        {
            await thumbnailGate.WaitAsync();
            try
            {
                var snapshot = await LoadAsync();
                var missing = snapshot.Where(video => string.IsNullOrEmpty(video.Thumbnail)).Select(video => video.Id).ToArray();
                if (missing.Length == 0) return false;
                IReadOnlyDictionary<string, string> thumbnails;
                using (var api = new NiconicoApiClient())
                    thumbnails = await new VideoThumbnailService(api).GetAsync(missing);
                await gate.WaitAsync();
                try
                {
                    // Merge into the current file so an in-flight lookup cannot
                    // resurrect a deleted item or replace a newer playback entry.
                    var history = await Read();
                    bool changed = false;
                    foreach (var video in history.Where(item => string.IsNullOrEmpty(item.Thumbnail)))
                    {
                        string thumbnail;
                        if (video.Id != null && thumbnails.TryGetValue(video.Id, out thumbnail))
                        {
                            video.Thumbnail = thumbnail;
                            changed = true;
                        }
                    }
                    if (changed) await WriteAsync(history);
                    return changed;
                }
                finally { gate.Release(); }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("History thumbnail restore failed: " + ex.GetType().Name);
                return false;
            }
            finally { thumbnailGate.Release(); }
        }
        public async Task RemoveAsync(string id)
        {
            await gate.WaitAsync();
            try
            {
                var history = await Read();
                history.RemoveAll(video => video.Id == id);
                await WriteAsync(history);
            }
            finally { gate.Release(); }
        }
        public async Task ClearAsync()
        {
            await gate.WaitAsync();
            try
            {
                var file = await ApplicationData.Current.LocalFolder.TryGetItemAsync("watch-history.json");
                if (file != null) await file.DeleteAsync(StorageDeleteOption.PermanentDelete);
            }
            finally { gate.Release(); }
        }
    }
}
