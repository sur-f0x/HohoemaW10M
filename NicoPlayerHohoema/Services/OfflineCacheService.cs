using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NiconicoDiagnostics.Core;
using Windows.Storage;
using Windows.Web.Http.Filters;
namespace NicoPlayerHohoema.Modern
{
    sealed class OfflineCacheService
    {
        public static OfflineCacheService Current { get; } = new OfflineCacheService();
        readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        CancellationTokenSource download;
        public event EventHandler Changed;
        public string Status { get; private set; } = "動画のメニューからキャッシュを保存できます。";
        public bool IsBusy => download != null;
        public string ActiveId { get; private set; }
        public VideoSummary ActiveVideo { get; private set; }
        public VideoSummary FailedVideo { get; private set; }
        public DateTimeOffset RequestedAt { get; private set; }
        public int ProgressPercent { get; private set; }
        public VideoQualityPreference ActiveQuality { get; private set; }
        public static readonly string[] Qualities = { "最低画質", "480p以下", "720p以下" };
        public static int QualityIndex
        {
            get { var value = ApplicationData.Current.LocalSettings.Values["Cache.Quality"]; return value is int && (int)value >= 0 && (int)value < 3 ? (int)value : 2; }
            set => ApplicationData.Current.LocalSettings.Values["Cache.Quality"] = Math.Max(0, Math.Min(2, value));
        }
        public Task SaveAsync(string id) => SaveAsync(id, (VideoQualityPreference)QualityIndex);
        void Report(string status) { Status = status; Changed?.Invoke(this, EventArgs.Empty); }
        public void Cancel() => download?.Cancel();
        const string FolderToken = "Hohoema.VideoCacheFolder";
        async Task<StorageFolder> InternalRoot() => await ApplicationData.Current.LocalFolder.CreateFolderAsync("VideoCache", CreationCollisionOption.OpenIfExists);
        public async Task<StorageFolder> CurrentFolderAsync()
        {
            var access = Windows.Storage.AccessCache.StorageApplicationPermissions.FutureAccessList;
            if (access.ContainsItem(FolderToken))
                try { return await access.GetFolderAsync(FolderToken); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache folder unavailable: " + ex.GetType().Name); }
            return await InternalRoot();
        }
        async Task<List<StorageFolder>> Roots()
        {
            var selected = await CurrentFolderAsync(); var local = await InternalRoot();
            return string.Equals(selected.Path, local.Path, StringComparison.OrdinalIgnoreCase) ? new List<StorageFolder> { local } : new List<StorageFolder> { selected, local };
        }
        public async Task<bool> ChangeFolderAsync()
        {
            if (IsBusy) { Report("保存中は保存先を変更できません。"); return false; }
            var picker = new Windows.Storage.Pickers.FolderPicker { SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.VideosLibrary };
            picker.FileTypeFilter.Add("*");
            var selected = await picker.PickSingleFolderAsync(); if (selected == null) return false;
            if (!await gate.WaitAsync(0)) { Report("保存中は保存先を変更できません。"); return false; }
            try
            {
                var folder = await selected.CreateFolderAsync("HohoemaCache", CreationCollisionOption.OpenIfExists);
                Windows.Storage.AccessCache.StorageApplicationPermissions.FutureAccessList.AddOrReplace(FolderToken, folder);
                Report("キャッシュの保存先を変更しました。"); return true;
            }
            finally { gate.Release(); }
        }
        async Task<StorageFolder> FindFolderAsync(string id)
        {
            foreach (var root in await Roots())
            {
                var folder = await root.TryGetItemAsync(id) as StorageFolder;
                if (folder != null) return folder;
            }
            return null;
        }
        public async Task<List<OfflineVideo>> ListAsync()
        {
            var result = new List<OfflineVideo>();
            var seen = new HashSet<string>();
            foreach (var root in await Roots())
            foreach (var folder in await root.GetFoldersAsync())
            {
                if (folder.Name.EndsWith(".pending")) continue;
                if (!System.Text.RegularExpressions.Regex.IsMatch(folder.Name, @"\A(?:sm|so|nm)[0-9]+\z") || !seen.Add(folder.Name)) continue;
                var item = await ReadAsync(folder.Name); if (item != null) result.Add(item);
            }
            return result.OrderByDescending(v => v.SavedAt).ToList();
        }
        public async Task<OfflineVideo> ReadAsync(string id)
        {
            OfflineVideo.ValidateId(id);
            var folder = await FindFolderAsync(id);
            if (folder == null) return null;
            try
            {
                var file = await folder.GetFileAsync("metadata.json");
                var item = JsonConvert.DeserializeObject<OfflineVideo>(await FileIO.ReadTextAsync(file));
                if (item?.Video?.Id != id || await folder.TryGetItemAsync("video.mp4") == null) return null;
                return item;
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache metadata unavailable: " + ex.GetType().Name); return null; }
        }
        public async Task<StorageFile> GetFileAsync(string id)
        {
            var folder = await FindFolderAsync(OfflineVideo.ValidateId(id));
            if (folder == null) throw new FileNotFoundException();
            return await folder.GetFileAsync("video.mp4");
        }
        public async Task DeleteAsync(string id)
        {
            OfflineVideo.ValidateId(id);
            await gate.WaitAsync();
            try
            {
                if (FailedVideo?.Id == id) FailedVideo = null;
                var folder = await FindFolderAsync(id);
                if (folder != null) await folder.DeleteAsync(StorageDeleteOption.PermanentDelete);
                Report("キャッシュを削除しました。");
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache delete failed: " + ex.GetType().Name); Report("削除できませんでした。再生中の場合は別の動画に切り替えてからお試しください。"); }
            finally { gate.Release(); }
        }
        public async Task SaveAsync(string id, VideoQualityPreference quality)
        {
            OfflineVideo.ValidateId(id);
            if (!await gate.WaitAsync(0)) { Report("別のキャッシュを保存中です。完了するか中止してから追加してください。"); return; }
            StorageFolder pending = null;
            download = new CancellationTokenSource(); ActiveId = id;
            ActiveVideo = new VideoSummary { Id = id, Title = id }; FailedVideo = null;
            ActiveQuality = quality; RequestedAt = DateTimeOffset.UtcNow; ProgressPercent = 0;
            var token = download.Token;
            try
            {
                if (await ReadAsync(id) != null) { Report("この動画は保存済みです。画質を変える場合は削除してから保存してください。"); return; }
                Report(id + " のキャッシュを準備しています...");
                var root = await CurrentFolderAsync();
                // Interrupted downloads never appear as playable entries.
                foreach (var orphan in await root.GetFoldersAsync())
                    if (System.Text.RegularExpressions.Regex.IsMatch(orphan.Name, @"\A(?:sm|so|nm)[0-9]+\.pending\z")) await orphan.DeleteAsync(StorageDeleteOption.PermanentDelete);
                pending = await root.CreateFolderAsync(id + ".pending", CreationCollisionOption.FailIfExists);
                using (var api = new NiconicoApiClient())
                {
                    var video = await new VideoService(api).GetAsync(id, token);
                    ActiveVideo = new VideoSummary { Id = id, Title = video.Title, Thumbnail = video.Thumbnail, Views = video.Views };
                    Report(video.Title + " のキャッシュを準備しています...");
                    var stream = await new StreamingService(api).CreateAsync(video, quality, token);
                    var entry = new OfflineVideo { Quality = quality, PublicThumbnail = video.Thumbnail, Video = new VideoSummary { Id = id, Title = video.Title, Thumbnail = video.Thumbnail, Views = video.Views },
                        Details = new VideoDetails { Id = id, Title = video.Title, Owner = video.Owner }, SavedAt = DateTimeOffset.UtcNow };
                    try { entry.Details = await new VideoDetailsService(api).GetAsync(video, token); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache details unavailable: " + ex.GetType().Name); }
                    try { entry.Comments = (await new CommentService(api).GetAsync(video, token)).ToList(); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache comments unavailable: " + ex.GetType().Name); }
                    try { entry.Related = (await new VideoDetailsService(api).GetRelatedAsync(video, token)).ToList(); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache related unavailable: " + ex.GetType().Name); }
                    try
                    {
                        var navigation = new VideoRelatedService(api);
                        entry.Navigation = await navigation.GetAsync(video, token);
                        var jump = VideoRelatedService.JumpId(entry.Comments, id);
                        if (jump != null) entry.Navigation.JumpVideo = await navigation.GetSummaryAsync(jump, token);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache navigation unavailable: " + ex.GetType().Name); }
                    // A missing thumbnail must not prevent saving the movie.
                    try
                    {
                        Uri thumbnail;
                        if (Uri.TryCreate(video.Thumbnail, UriKind.Absolute, out thumbnail) && thumbnail.Scheme == "https")
                            using (var imageHttp = new System.Net.Http.HttpClient())
                            using (var image = await imageHttp.GetAsync(thumbnail, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, token))
                            {
                                image.EnsureSuccessStatusCode();
                                using (var input = await image.Content.ReadAsStreamAsync())
                                using (var output = await (await (await ApplicationData.Current.LocalFolder.CreateFolderAsync("CacheThumbnails", CreationCollisionOption.OpenIfExists)).CreateFileAsync(id + ".jpg", CreationCollisionOption.ReplaceExisting)).OpenStreamForWriteAsync())
                                {
                                    var buffer = new byte[16384]; int size, total = 0;
                                    while ((size = await input.ReadAsync(buffer, 0, buffer.Length, token)) > 0)
                                    {
                                        total += size; if (total > 2 * 1024 * 1024) throw new NotSupportedException("Thumbnail limit exceeded.");
                                        await output.WriteAsync(buffer, 0, size, token);
                                    }
                                }
                                entry.Video.Thumbnail = "ms-appdata:///local/CacheThumbnails/" + id + ".jpg";
                            }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache thumbnail unavailable: " + ex.GetType().Name); }
                    var filter = new HttpBaseProtocolFilter();
                    foreach (Cookie cookie in NiconicoCookieSession.Shared.Cookies.GetCookies(stream.ContentUri))
                        filter.CookieManager.SetCookie(new Windows.Web.Http.HttpCookie(cookie.Name, cookie.Domain, cookie.Path) { Value = cookie.Value, Secure = cookie.Secure, HttpOnly = cookie.HttpOnly });
                    using (var http = new Windows.Web.Http.HttpClient(filter))
                    {
                        int lastPercent = -1;
                        await ManagedHlsPlayback.DownloadAsync(http, stream.ContentUri, pending, (done, count) => {
                            int percent = done * 100 / count;
                            ProgressPercent = percent;
                            if (percent != lastPercent) { lastPercent = percent; Report(video.Title + " を保存中 " + percent + "%"); }
                        }, token);
                    }
                    token.ThrowIfCancellationRequested();
                    entry.Bytes = (long)(await (await pending.GetFileAsync("video.mp4")).GetBasicPropertiesAsync()).Size;
                    var metadata = await pending.CreateFileAsync("metadata.json");
                    await FileIO.WriteTextAsync(metadata, JsonConvert.SerializeObject(entry));
                    await pending.RenameAsync(id, NameCollisionOption.FailIfExists); pending = null;
                    Report("キャッシュの保存が完了しました。");
                }
            }
            catch (OperationCanceledException) { Report("キャッシュの保存を中止しました。"); }
            catch (Exception ex) { FailedVideo = ActiveVideo; System.Diagnostics.Debug.WriteLine("Cache save failed: " + ex.GetType().Name + " HRESULT=0x" + ex.HResult.ToString("X8")); Report("保存できませんでした。通信状態と空き容量を確認してください。"); }
            finally
            {
                try { if (pending != null) await pending.DeleteAsync(StorageDeleteOption.PermanentDelete); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Cache partial cleanup failed: " + ex.GetType().Name); }
                download.Dispose(); download = null; ActiveId = null; ActiveVideo = null; gate.Release(); Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
