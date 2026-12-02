using System.IO;
using Part = NiconicoDiagnostics.Core.HlsPart;
using Track = NiconicoDiagnostics.Core.HlsMediaPlaylist;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Windows.Storage;
using Windows.Web.Http;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Core;
namespace NicoPlayerHohoema.Modern
{
    // New managed VOD pipeline. No FFmpeg and no local HLS playlists.
    sealed class ManagedHlsPlayback
    {


        readonly HttpClient http; readonly CancellationToken cancellation;
        readonly HashSet<string> lengthlessHosts = new HashSet<string>();
        readonly Dictionary<string,byte[]> keys=new Dictionary<string,byte[]>(); long total; bool streaming;
        ManagedHlsPlayback(HttpClient http,CancellationToken token) { this.http=http;cancellation=token; }
        internal ManagedHlsPlayback(HttpClient http,CancellationToken token,bool live) : this(http,token) { streaming=live; }
        internal Task<string> ReadTextAsync(Uri uri)=>Text(uri);
        internal Task<byte[]> DecodePartAsync(Part part)=>Decode(part);
        async Task<byte[]> Get(Uri uri)
        {
            if(uri.Scheme!="https") throw new NotSupportedException("HTTPS required.");
            using(var r=await http.GetAsync(uri).AsTask(cancellation))
            {
                if(!r.IsSuccessStatusCode) throw new ApiException((int)r.StatusCode);
                var buffer=await r.Content.ReadAsBufferAsync().AsTask(cancellation);
                total+=buffer.Length;
                if(buffer.Length>20*1024*1024||(!streaming && total>128*1024*1024)) throw new NotSupportedException("Diagnostic download limit exceeded.");
                byte[] data;CryptographicBuffer.CopyToByteArray(buffer,out data);return data;
            }
        }
        async Task<string> Text(Uri uri) {return System.Text.Encoding.UTF8.GetString(await Get(uri));}
        static Dictionary<string,string> Attributes(string line) => HlsMediaPlaylist.Attributes(line);
        async Task<Track> Parse(Uri uri) => HlsMediaPlaylist.Parse(await Text(uri), uri, streaming);
        async Task<byte[]> Decode(Part part)
        {
            byte[] data=await Get(part.Uri);
            if(part.Key==null)return data;
            byte[] key;
            if(!keys.TryGetValue(part.Key.AbsoluteUri,out key)){key=await Get(part.Key);if(key.Length!=16)throw new FormatException("Invalid AES-128 key size.");if(keys.Count>=16)keys.Remove(keys.Keys.First());keys.Add(part.Key.AbsoluteUri,key);}
            var algorithm=SymmetricKeyAlgorithmProvider.OpenAlgorithm(SymmetricAlgorithmNames.AesCbcPkcs7);
            var cryptoKey=algorithm.CreateSymmetricKey(CryptographicBuffer.CreateFromByteArray(key));
            var decoded=CryptographicEngine.Decrypt(cryptoKey,CryptographicBuffer.CreateFromByteArray(data),CryptographicBuffer.CreateFromByteArray(part.IV));
            byte[] output;CryptographicBuffer.CopyToByteArray(decoded,out output);return output;
        }
        async Task<long> PlainLength(Part part, CancellationToken token)
        {
            lock (lengthlessHosts)
                if (lengthlessHosts.Contains(part.Uri.Host)) return FragmentStreamLayout.UnknownSlotLength;
            // Headers-only probes also work on CDNs that ignore Range requests.
            foreach (var method in new[] { "HEAD", "GET" })
            {
                using (var request = new HttpRequestMessage(new HttpMethod(method), part.Uri))
                {
                    request.Headers.TryAppendWithoutValidation("Accept-Encoding", "identity");
                    if (method == "GET") request.Headers.TryAppendWithoutValidation("Range", "bytes=0-0");
                    using (var response = await http.SendRequestAsync(request, HttpCompletionOption.ResponseHeadersRead).AsTask(token))
                    {
                        int status = (int)response.StatusCode;
                        long? contentLength = response.Content != null && response.Content.Headers.ContentLength.HasValue ?
                            (long?)checked((long)response.Content.Headers.ContentLength.Value) : null;
                        var range = response.Content?.Headers.ContentRange;
                        long? rangeLength = range != null && range.Length.HasValue ?
                            (long?)checked((long)range.Length.Value) : null;
                        var length = FragmentStreamLayout.ResponseLength(status, contentLength, rangeLength);
                        if (length.HasValue && length.Value > 0)
                            return FragmentStreamLayout.Reserve(length.Value, part.Key != null);
                        System.Diagnostics.Debug.WriteLine("Streaming length probe: method=" + method + " HTTP=" + status + " length unavailable");
                        if (method == "GET" && !response.IsSuccessStatusCode && status != 416)
                            throw new ApiException(status);
                    }
                }
            }
            lock (lengthlessHosts) lengthlessHosts.Add(part.Uri.Host);
            System.Diagnostics.Debug.WriteLine("Streaming length unknown: using sparse MP4 fragment slots.");
            return FragmentStreamLayout.UnknownSlotLength;
        }
        public static async Task<LazyMediaStream> OpenStreamingAsync(HttpClient http,Uri master,CancellationToken token)
        {
            var engine=new ManagedHlsPlayback(http,token) { streaming = true };
            try
            {
            string text=await engine.Text(master);ManifestInfo.Parse(text);
            Uri audio=null,video=null;bool next=false;
            foreach(string raw in text.Split('\n'))
            {
                string line=raw.Trim();
                if(line.StartsWith("#EXT-X-SESSION-KEY"))throw new NotSupportedException("Session encryption unsupported.");
                if(line.StartsWith("#EXT-X-MEDIA:")){var a=Attributes(line);if(a["TYPE"]=="AUDIO"&&a.ContainsKey("URI")&&audio==null)audio=new Uri(master,a["URI"]);}
                if(next&&line.Length>0&&line[0]!='#'){video=new Uri(master,line);next=false;}
                if(line.StartsWith("#EXT-X-STREAM-INF:")&&video==null)next=true;
            }
            if(audio==null||video==null)throw new NotSupportedException("Separate tracks required.");
            var vt=await engine.Parse(video);var at=await engine.Parse(audio);
            byte[] init=FragmentedMp4Muxer.Initialization(await engine.Decode(vt.Init),await engine.Decode(at.Init));
            var parts=new List<Tuple<Part,uint>>();
            for(int i=0;i<Math.Max(vt.Parts.Count,at.Parts.Count);i++)
            {if(i<vt.Parts.Count)parts.Add(Tuple.Create(vt.Parts[i],1u));if(i<at.Parts.Count)parts.Add(Tuple.Create(at.Parts[i],2u));}
            var lengths=new List<long>{(long)init.Length};
            // Warm the keys once before serving media fragments.
            foreach(var part in parts.Select(p=>p.Item1).Where(p=>p.Key!=null).GroupBy(p=>p.Key.AbsoluteUri).Select(g=>g.First()))
                if(!engine.keys.ContainsKey(part.Key.AbsoluteUri))
                {var key=await engine.Get(part.Key);if(key.Length!=16)throw new FormatException("Invalid AES key.");engine.keys.Add(part.Key.AbsoluteUri,key);}
            var indexTimer=System.Diagnostics.Stopwatch.StartNew();int indexed=0;
            var indexedLengths=await BoundedAsync.MapAsync(parts.Count,4,async (i,ct)=>
            {
                long size=await engine.PlainLength(parts[i].Item1,ct);
                int completed=Interlocked.Increment(ref indexed);
                if(completed%20==0)System.Diagnostics.Debug.WriteLine("Streaming index: completed="+completed+"/"+parts.Count+" concurrency=4");
                return size;
            },token);
            lengths.AddRange(indexedLengths);
            System.Diagnostics.Debug.WriteLine("Streaming index ready: milliseconds="+indexTimer.ElapsedMilliseconds+" fragments="+parts.Count+" concurrency=4");
            if(text.Contains("#EXT-X-INDEPENDENT-SEGMENTS"))
            {
                var sizes=new List<long>();var durations=new List<double>();int entry=1;
                for(int i=0;i<Math.Max(vt.Parts.Count,at.Parts.Count);i++)
                {
                    long size=0;
                    if(i<vt.Parts.Count)size+=lengths[entry++];
                    if(i<at.Parts.Count)size+=lengths[entry++];
                    sizes.Add(size);durations.Add(i<vt.Parts.Count?vt.Parts[i].Duration:at.Parts[i].Duration);
                }
                init=FragmentedMp4Muxer.AddSeekIndex(init,sizes.ToArray(),durations.ToArray());lengths[0]=init.Length;
                System.Diagnostics.Debug.WriteLine("MP4 seek index added: references="+sizes.Count+" durationSeconds="+durations.Sum());
            }
            else System.Diagnostics.Debug.WriteLine("MP4 seek index unavailable: HLS independent segment flag absent.");
            System.Diagnostics.Debug.WriteLine("Streaming ready: full video NOT downloaded; fragments="+parts.Count);
            return LazyMediaStream.CreateSparse(lengths.ToArray(),async index=>
            {
                if(index==0)return new MediaStreamFragment(init);
                var part=parts[index-1];
                System.Diagnostics.Debug.WriteLine("Streaming fetch: fragment="+index);
                byte[] decoded=await engine.Decode(part.Item1);
                byte[] fragment = FragmentedMp4Muxer.Fragment(decoded, part.Item2, (uint)index, true);
                if (lengths[index] == FragmentStreamLayout.UnknownSlotLength)
                    return FragmentStreamLayout.FillUnknownSlot(fragment);
                return new MediaStreamFragment(part.Item1.Key == null ? fragment : FragmentStreamLayout.FillEncryptedSlot(fragment, lengths[index]));
            },()=>{foreach(var key in engine.keys.Values)Array.Clear(key,0,key.Length);engine.keys.Clear();});
            }
            catch { foreach(var key in engine.keys.Values)Array.Clear(key,0,key.Length);engine.keys.Clear();throw; }
        }
        public static async Task<StorageFile> PrepareAsync(HttpClient http,Uri master,CancellationToken token)
        {
            var engine=new ManagedHlsPlayback(http,token);
            StorageFile file=null;
            try
            {
                string text=await engine.Text(master);ManifestInfo.Parse(text);
                Uri audio=null,video=null;bool next=false;
                foreach(string raw in text.Split('\n'))
                {
                    string line=raw.Trim();
                    if(line.StartsWith("#EXT-X-SESSION-KEY"))throw new NotSupportedException("Session encryption is unsupported.");
                    if(line.StartsWith("#EXT-X-MEDIA:")){var a=Attributes(line);if(a["TYPE"]=="AUDIO"&&a.ContainsKey("URI")&&audio==null)audio=new Uri(master,a["URI"]);}
                    if(next&&line.Length>0&&line[0]!='#'){video=new Uri(master,line);next=false;}
                    if(line.StartsWith("#EXT-X-STREAM-INF:")&&video==null)next=true;
                }
                if(audio==null||video==null)throw new NotSupportedException("Separate audio/video playlists required.");
                var vt=await engine.Parse(video);var at=await engine.Parse(audio);
                byte[] init=FragmentedMp4Muxer.Initialization(await engine.Decode(vt.Init),await engine.Decode(at.Init));
                file=await ApplicationData.Current.TemporaryFolder.CreateFileAsync("managed-playback.mp4",CreationCollisionOption.ReplaceExisting);
                using(var output=await file.OpenStreamForWriteAsync())
                {
                    await output.WriteAsync(init,0,init.Length,token);uint sequence=1;
                    for(int i=0;i<Math.Max(vt.Parts.Count,at.Parts.Count);i++)
                    {
                        foreach(var pair in new[]{Tuple.Create(vt,1u),Tuple.Create(at,2u)})
                            if(i<pair.Item1.Parts.Count)
                            {
                                byte[] fragment=FragmentedMp4Muxer.Fragment(await engine.Decode(pair.Item1.Parts[i]),pair.Item2,sequence++);
                                await output.WriteAsync(fragment,0,fragment.Length,token);
                            }
                        if(i%10==0)System.Diagnostics.Debug.WriteLine("Managed HLS: completed segment pair="+i);
                    }
                }
                System.Diagnostics.Debug.WriteLine("Managed HLS: native MP4 prepared; playback NOT verified.");return file;
            }
            catch {if(file!=null)await file.DeleteAsync(StorageDeleteOption.PermanentDelete);throw;}
            finally {foreach(var key in engine.keys.Values)Array.Clear(key,0,key.Length);engine.keys.Clear();}
        }
        // Compact, seekable MP4 for offline use. Only one decoded fragment is
        // resident at a time; no sparse slots and no saved HLS keys/URLs.
        public static async Task DownloadAsync(HttpClient http, Uri master, StorageFolder folder,
            Action<int, int> progress, CancellationToken token)
        {
            var engine = new ManagedHlsPlayback(http, token) { streaming = true };
            StorageFile fragments = null, outputFile = null;
            try
            {
                string text = await engine.Text(master); ManifestInfo.Parse(text);
                Uri audio = null, video = null; bool next = false;
                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("#EXT-X-SESSION-KEY")) throw new NotSupportedException("Session encryption unsupported.");
                    if (line.StartsWith("#EXT-X-MEDIA:")) { var a = Attributes(line); if (a["TYPE"] == "AUDIO" && a.ContainsKey("URI") && audio == null) audio = new Uri(master, a["URI"]); }
                    if (next && line.Length > 0 && line[0] != '#') { video = new Uri(master, line); next = false; }
                    if (line.StartsWith("#EXT-X-STREAM-INF:") && video == null) next = true;
                }
                if (audio == null || video == null) throw new NotSupportedException("Separate tracks required.");
                var vt = await engine.Parse(video); var at = await engine.Parse(audio);
                byte[] init = FragmentedMp4Muxer.Initialization(await engine.Decode(vt.Init), await engine.Decode(at.Init));
                int count = Math.Max(vt.Parts.Count, at.Parts.Count);
                var durations = Enumerable.Range(0, count).Select(i => i < vt.Parts.Count ? vt.Parts[i].Duration : at.Parts[i].Duration).ToArray();
                fragments = await folder.CreateFileAsync("fragments.tmp", CreationCollisionOption.ReplaceExisting);
                outputFile = await folder.CreateFileAsync("video.mp4", CreationCollisionOption.ReplaceExisting);
                using (var scratchRandom = await fragments.OpenAsync(FileAccessMode.ReadWrite))
                using (var scratch = scratchRandom.AsStream())
                using (var output = await outputFile.OpenStreamForWriteAsync())
                    await OfflineMp4Writer.WriteAsync(init, durations, text.Contains("#EXT-X-INDEPENDENT-SEGMENTS"), async (i, ct) => {
                        var group = new List<OfflineFragment>();
                        if (i < vt.Parts.Count) group.Add(new OfflineFragment { Data = await engine.Decode(vt.Parts[i]), TrackId = 1 });
                        if (i < at.Parts.Count) group.Add(new OfflineFragment { Data = await engine.Decode(at.Parts[i]), TrackId = 2 });
                        return group;
                    }, scratch, output, progress, token);
            }
            catch { if (outputFile != null) await outputFile.DeleteAsync(); throw; }
            finally
            {
                if (fragments != null) await fragments.DeleteAsync();
                foreach (var key in engine.keys.Values) Array.Clear(key, 0, key.Length);
                engine.keys.Clear();
            }
        }
    }
}










