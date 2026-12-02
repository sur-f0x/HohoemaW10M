using System;
using System.IO;
using System.Linq;
using System.Text;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json.Linq;
using Xunit;
public class LiveCompatibilityTests
{
    static byte[] Join(params byte[][] bytes)=>bytes.SelectMany(x=>x).ToArray();
    static void Put(byte[] b,int p,uint x){for(int i=3;i>=0;i--){b[p+i]=(byte)x;x>>=8;}}
    static byte[] U32(uint x){var b=new byte[4];Put(b,0,x);return b;}
    static byte[] Box(string name,params byte[][] body){var data=Join(new byte[4],Encoding.ASCII.GetBytes(name),Join(body));Put(data,0,(uint)data.Length);return data;}
    static byte[] Init()
    {
        var tkhd=new byte[24];Put(tkhd,12,7);
        var mdhd=new byte[24];Put(mdhd,12,1000);
        var hdlr=new byte[20];Buffer.BlockCopy(Encoding.ASCII.GetBytes("vide"),0,hdlr,8,4);
        var entry=new byte[78];entry[24]=2;entry[25]=128;entry[26]=1;entry[27]=104;
        var avcc=new byte[]{1,66,0,30,255,225,0,2,103,66,1,0,2,104,128};
        var sampleEntry=Box("avc1",entry,Box("avcC",avcc));
        var stsd=Box("stsd",U32(0),U32(1),sampleEntry);
        var trex=new byte[24];Put(trex,4,7);Put(trex,12,40);
        return Box("moov",Box("trak",Box("tkhd",tkhd),Box("mdia",Box("mdhd",mdhd),Box("hdlr",hdlr),Box("minf",Box("stbl",stsd)))),Box("mvex",Box("trex",trex)));
    }
    static byte[] Fragment(byte[] raw,uint sampleSize=0,uint flags=0,int composition=-5)
    {
        var tfhd=Box("tfhd",U32(0x20000),U32(7));
        var tfdt=Box("tfdt",U32(0x1000000),U32(0),U32(100));
        var trun=Box("trun",U32(0x1000f01),U32(1),U32(0),U32(40),U32(sampleSize==0?(uint)raw.Length:sampleSize),U32(flags),U32(unchecked((uint)composition)));
        var moof=Box("moof",Box("traf",tfhd,tfdt,trun));
        Put(trun,16,(uint)(moof.Length+8));moof=Box("moof",Box("traf",tfhd,tfdt,trun));
        return Join(moof,Box("mdat",raw));
    }
    [Fact] public void ExtractsAvcTrackAndPrependsSpsPpsToAnnexBKeyFrame()
    {
        var track=Assert.Single(FragmentedSampleReader.Tracks(Init()));
        Assert.True(track.Video);Assert.Equal(7u,track.Id);Assert.Equal(640u,track.Width);Assert.Equal(360u,track.Height);Assert.Equal(1000u,track.TimeScale);
        var sample=Assert.Single(FragmentedSampleReader.Samples(Fragment(new byte[]{0,0,0,2,101,136}),track));
        Assert.True(sample.KeyFrame);Assert.Equal(TimeSpan.FromMilliseconds(100),sample.DecodeTime);Assert.Equal(TimeSpan.FromMilliseconds(95),sample.PresentationTime);Assert.Equal(TimeSpan.FromMilliseconds(40),sample.Duration);
        Assert.Equal(new byte[]{0,0,0,1,103,66,0,0,0,1,104,128,0,0,0,1,101,136},sample.Data);
    }
    [Fact] public void NonKeyFrameDoesNotRepeatParameterSets()
    {
        var track=Assert.Single(FragmentedSampleReader.Tracks(Init()));
        var sample=Assert.Single(FragmentedSampleReader.Samples(Fragment(new byte[]{0,0,0,2,65,136},flags:0x10000,composition:10),track));
        Assert.False(sample.KeyFrame);Assert.Equal(6,sample.Data.Length);Assert.Equal(TimeSpan.FromMilliseconds(110),sample.PresentationTime);
    }
    [Fact] public void BadSampleSizeAndNalLengthsAreRejected()
    {
        var track=Assert.Single(FragmentedSampleReader.Tracks(Init()));
        Assert.Throws<FormatException>(()=>FragmentedSampleReader.Samples(Fragment(new byte[]{0,0,0,2,101,136},999),track));
        Assert.Throws<FormatException>(()=>FragmentedSampleReader.Samples(Fragment(new byte[]{0,0,0,9,101,136}),track));
        Assert.Throws<FormatException>(()=>FragmentedSampleReader.Tracks(new byte[]{0,0,0,100,109,111,111,118}));
    }
    [Fact] public void AacSamplesReceiveBoundedAdtsFrames()
    {
        var track=new EncodedLiveTrack{Id=7,TimeScale=48000,Rate=48000,Channels=2,FrequencyIndex=3};
        var sample=Assert.Single(FragmentedSampleReader.Samples(Fragment(new byte[]{1,2,3}),track));
        Assert.Equal(new byte[]{255,241,76,128,1,95,252,1,2,3},sample.Data);
    }
    [Fact] public void MovingLivePlaylistDoesNotRequireEndlistAndRetainsSequenceIv()
    {
        string text="#EXTM3U\n#EXT-X-MEDIA-SEQUENCE:4294967297\n#EXT-X-KEY:METHOD=AES-128,URI=\"key\",IV=0x01\n#EXT-X-MAP:URI=\"init.mp4\"\n#EXTINF:3,\npart.m4s\n";
        var track=HlsMediaPlaylist.ParseLive(text,new Uri("https://example.test/live.m3u8"));
        Assert.Equal(4294967297ul,track.Parts[0].Sequence);Assert.Equal(1,track.Parts[0].IV[15]);
        Assert.Throws<NotSupportedException>(()=>HlsMediaPlaylist.Parse(text,new Uri("https://example.test/live.m3u8"),true));
    }
    [Fact] public void SelectsAvcVariantAndMatchingAudioWithinMobileLimit()
    {
        string text="#EXTM3U\n#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID=\"a\",URI=\"audio.m3u8\"\n#EXT-X-STREAM-INF:BANDWIDTH=1000000,RESOLUTION=854x480,CODECS=\"avc1.4d001f,mp4a.40.2\",AUDIO=\"a\"\nv480.m3u8\n#EXT-X-STREAM-INF:BANDWIDTH=2000000,RESOLUTION=1280x720,CODECS=\"avc1.4d001f\",AUDIO=\"a\"\nv720.m3u8\n#EXT-X-STREAM-INF:BANDWIDTH=5000000,RESOLUTION=1920x1080,CODECS=\"avc1.4d0028\"\nv1080.m3u8\n#EXT-X-STREAM-INF:BANDWIDTH=1000000,RESOLUTION=1280x720,CODECS=\"hvc1.1\"\nhevc.m3u8";
        var result=LiveHlsVariant.Select(text,new Uri("https://example.test/master.m3u8"));Assert.EndsWith("v720.m3u8",result.Video.AbsoluteUri);Assert.EndsWith("audio.m3u8",result.Audio.AbsoluteUri);
    }
    [Fact] public void DeliveryCookiesKeepPathScopesAndCannotOverwriteLogin()
    {
        var cookies=LiveDeliveryCookie.Parse(JObject.Parse("{'data':{'cookies':[{'name':'CloudFront-Policy','value':'a','domain':'nicovideo.jp','path':'/one/'},{'name':'CloudFront-Policy','value':'b','domain':'.nicovideo.jp','path':'/two/'},{'name':'user_session','value':'ignored','domain':'nicovideo.jp','path':'/'}]}}"));
        Assert.Equal(2,cookies.Count);Assert.Equal("/one/",cookies[0].Path);Assert.Equal("/two/",cookies[1].Path);
        Assert.Throws<FormatException>(()=>LiveDeliveryCookie.Parse(JObject.Parse("{'data':{'cookies':[{'name':'session','value':'a','domain':'evil.test','path':'/'}]}}")));
    }
}
