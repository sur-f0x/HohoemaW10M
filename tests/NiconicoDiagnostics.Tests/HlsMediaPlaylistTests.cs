using System;
using System.Linq;
using System.Text;
using NiconicoDiagnostics.Core;
using Xunit;
public class HlsMediaPlaylistTests
{
    static string Vod(int segments)
    {
        var text = new StringBuilder("#EXTM3U\n#EXT-X-VERSION:6\n#EXT-X-TARGETDURATION:6\n#EXT-X-PLAYLIST-TYPE:VOD\n#EXT-X-MEDIA-SEQUENCE:10\n#EXT-X-KEY:METHOD=AES-128,URI=\"key\",IV=0x1\n#EXT-X-MAP:URI=\"init.mp4\"\n#EXT-X-KEY:METHOD=AES-128,URI=\"key\"\n");
        for(int i=0;i<segments;i++)text.Append("#EXTINF:6,\nsegment").Append(i).Append(".m4s\n");
        return text.Append("#EXT-X-ENDLIST\n").ToString();
    }
    [Fact] public void StreamsLongVodWith588SegmentsWithoutOldDiagnosticLimit()
    {
        var result=HlsMediaPlaylist.Parse(Vod(588),new Uri("https://example.com/video/index.m3u8"),true);
        Assert.Equal(588,result.Parts.Count);Assert.Equal(3528,result.Parts.Sum(p=>p.Duration));
        Assert.Equal("https://example.com/video/init.mp4",result.Init.Uri.AbsoluteUri);
        Assert.Equal(1,result.Init.IV[15]);
        Assert.Equal(597, result.Parts[587].IV[14]*256+result.Parts[587].IV[15]);
        Assert.Throws<NotSupportedException>(()=>HlsMediaPlaylist.Parse(Vod(588),new Uri("https://example.com/index.m3u8"),false));
    }
    [Fact] public void KeepsMetadataAndEncryptionSafetyBounds()
    {
        Assert.Throws<NotSupportedException>(()=>HlsMediaPlaylist.Parse(Vod(8193),new Uri("https://example.com/index.m3u8"),true));
        Assert.Throws<NotSupportedException>(()=>HlsMediaPlaylist.Parse(Vod(1).Replace("METHOD=AES-128","METHOD=SAMPLE-AES"),new Uri("https://example.com/index.m3u8"),true));
    }
    [Fact] public void DiscontinuitySequenceIsNotMistakenForActualDiscontinuity()
    {
        var uri=new Uri("https://example.com/index.m3u8");
        Assert.Single(HlsMediaPlaylist.Parse(Vod(1).Replace("#EXT-X-VERSION:6","#EXT-X-VERSION:6\n#EXT-X-DISCONTINUITY-SEQUENCE:0"),uri,true).Parts);
        Assert.Throws<NotSupportedException>(()=>HlsMediaPlaylist.Parse(Vod(1).Replace("#EXTINF:6,","#EXT-X-DISCONTINUITY\n#EXTINF:6,"),uri,true));
    }
}
