using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Security.Cryptography;
using Windows.Web.Http;
namespace NicoPlayerHohoema.Modern
{
    sealed class ManagedLiveHls : IDisposable
    {
        sealed class Pump
        {
            readonly ManagedHlsPlayback reader;readonly Uri uri;readonly bool video;readonly CancellationToken token;
            readonly SemaphoreSlim gate=new SemaphoreSlim(1,1);
            readonly Queue<EncodedLiveSample> samples=new Queue<EncodedLiveSample>();
            HlsMediaPlaylist playlist;string manifest;Uri init;ulong last;bool started;
            public EncodedLiveTrack Track {get;private set;}
            public EncodedLiveSample First=>samples.Count==0?null:samples.Peek();
            public Pump(HttpClient http,Uri uri,bool video,CancellationToken token){reader=new ManagedHlsPlayback(http,token,true);this.uri=uri;this.video=video;this.token=token;}
            public async Task InitializeAsync()
            {
                manifest=await reader.ReadTextAsync(uri);playlist=HlsMediaPlaylist.ParseLive(manifest,uri);init=playlist.Init.Uri;
                Track=FragmentedSampleReader.Tracks(await reader.DecodePartAsync(playlist.Init)).FirstOrDefault(t=>t.Video==video);
                if(Track==null)return;
                // Begin a few segments behind the moving edge, never buffer the program.
                var part=playlist.Parts[Math.Max(0,playlist.Parts.Count-3)];await FillAsync(part);
            }
            async Task FillAsync(HlsPart part)
            {
                var decoded=await reader.DecodePartAsync(part);
                var list=FragmentedSampleReader.Samples(decoded,Track);
                long bytes=list.Sum(x=>(long)x.Data.Length);if(bytes>24*1024*1024)throw new NotSupportedException("Live sample buffer limit exceeded.");
                foreach(var sample in list)samples.Enqueue(sample);
                last=part.Sequence;started=true;
            }
            public async Task<EncodedLiveSample> NextAsync()
            {
                await gate.WaitAsync(token);
                try{
                    while(samples.Count==0){
                        token.ThrowIfCancellationRequested();
                        var part=playlist.Parts.FirstOrDefault(x=>!started||x.Sequence>last);
                        if(part!=null){await FillAsync(part);continue;}
                        if(manifest.Contains("#EXT-X-ENDLIST"))return null;
                        await Task.Delay(TimeSpan.FromMilliseconds(500),token);
                        manifest=await reader.ReadTextAsync(uri);playlist=HlsMediaPlaylist.ParseLive(manifest,uri);
                        if(playlist.Init.Uri!=init)throw new NotSupportedException("Live codec initialization changed; reconnect required.");
                    }
                    return samples.Dequeue();
                }finally{gate.Release();}
            }
        }
        readonly CancellationTokenSource lifetime;
        readonly Pump video,audio;
        readonly TimeSpan origin;
        public MediaStreamSource Stream {get;}
        ManagedLiveHls(Pump video,Pump audio,CancellationTokenSource lifetime)
        {
            this.video=video;this.audio=audio;this.lifetime=lifetime;
            var first=new[]{video?.First,audio?.First}.Where(x=>x!=null).ToArray();if(first.Length==0)throw new FormatException("Empty live fragment.");origin=first.Min(x=>x.DecodeTime);
            VideoStreamDescriptor vd=null;AudioStreamDescriptor ad=null;
            if(video!=null){var p=VideoEncodingProperties.CreateH264();p.Width=video.Track.Width;p.Height=video.Track.Height;p.FrameRate.Numerator=(uint)Math.Round(1000/video.First.Duration.TotalSeconds);p.FrameRate.Denominator=1000;p.PixelAspectRatio.Numerator=1;p.PixelAspectRatio.Denominator=1;vd=new VideoStreamDescriptor(p);}
            if(audio!=null){var p=AudioEncodingProperties.CreateAacAdts(audio.Track.Rate,audio.Track.Channels,128000);ad=new AudioStreamDescriptor(p);}
            Stream=vd!=null&&ad!=null?new MediaStreamSource(vd,ad):vd!=null?new MediaStreamSource(vd):new MediaStreamSource(ad);
            Stream.CanSeek=false;Stream.BufferTime=TimeSpan.FromSeconds(2);
            Stream.Starting+=(s,e)=>e.Request.SetActualStartPosition(TimeSpan.Zero);
            Stream.SampleRequested+=Requested;
            Stream.Closed+=(s,e)=>Dispose();
        }
        public static async Task<ManagedLiveHls> OpenAsync(HttpClient http,Uri uri,CancellationToken token)
        {
            var lifetime=CancellationTokenSource.CreateLinkedTokenSource(token);
            try{
                var reader=new ManagedHlsPlayback(http,lifetime.Token,true);var text=await reader.ReadTextAsync(uri);var variant=LiveHlsVariant.Select(text,uri);
                var video=new Pump(http,variant.Video,true,lifetime.Token);var audio=new Pump(http,variant.Audio,false,lifetime.Token);
                await Task.WhenAll(video.InitializeAsync(),audio.InitializeAsync());
                if(video.Track==null)video=null;if(audio.Track==null)audio=null;
                return new ManagedLiveHls(video,audio,lifetime);
            }catch{lifetime.Cancel();lifetime.Dispose();throw;}
        }
        async void Requested(MediaStreamSource sender,MediaStreamSourceSampleRequestedEventArgs args)
        {
            var request=args.Request;var deferral=request.GetDeferral();
            try{
                var pump=request.StreamDescriptor is VideoStreamDescriptor?video:audio;
                var sample=await pump.NextAsync();
                lifetime.Token.ThrowIfCancellationRequested();
                if(sample==null){request.Sample=null;return;}
                var pts=sample.PresentationTime-origin;var dts=sample.DecodeTime-origin;
                if(pts<TimeSpan.Zero||dts<TimeSpan.Zero)throw new FormatException("Live timeline moved backwards.");
                var output=MediaStreamSample.CreateFromBuffer(CryptographicBuffer.CreateFromByteArray(sample.Data),pts);
                output.DecodeTimestamp=dts;output.Duration=sample.Duration;output.KeyFrame=sample.KeyFrame;request.Sample=output;
            }catch(OperationCanceledException){request.Sample=null;}
            catch(Exception ex){System.Diagnostics.Debug.WriteLine("Managed live sample failed: "+ex.GetType().Name);sender.NotifyError(MediaStreamSourceErrorStatus.Other);}
            finally{deferral.Complete();}
        }
        bool disposed;
        public void Dispose(){if(disposed)return;disposed=true;lifetime.Cancel();Stream.SampleRequested-=Requested;}
    }
}
