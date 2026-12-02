using System;
using System.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class SeekIndexTests
{
    static byte[] Box(string type,params byte[][] data)
    {
        byte[] payload=data.SelectMany(x=>x).ToArray();int n=payload.Length+8;
        return new[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n}.Concat(System.Text.Encoding.ASCII.GetBytes(type)).Concat(payload).ToArray();
    }
    static byte[] Header()
    {
        var h=new byte[32];h[14]=3;h[15]=232;return h; // timescale 1000 at box offset 20
    }
    [Fact] public void IndexPointsToInterleavedGroupsAndPopulatesDuration()
    {
        byte[] init=Box("ftyp",new byte[8]).Concat(Box("moov",Box("mvhd",Header()),Box("trak",Box("tkhd",new byte[40]),Box("mdia",Box("mdhd",Header()))))).ToArray();
        byte[] result=FragmentedMp4Muxer.AddSeekIndex(init,new long[]{300,450},new double[]{6,4.25});
        var boxes=FragmentedMp4Muxer.Boxes(result);var sidx=boxes.Last();
        Assert.Equal("sidx",FragmentedMp4Muxer.Type(sidx));
        Assert.Equal(1000u,FragmentedMp4Muxer.Read32(sidx,16));
        Assert.Equal(0u,FragmentedMp4Muxer.Read32(sidx,24)); // first_offset: media starts immediately after index
        Assert.Equal(2,sidx[31]);
        Assert.Equal(300u,FragmentedMp4Muxer.Read32(sidx,32));
        Assert.Equal(6000u,FragmentedMp4Muxer.Read32(sidx,36));
        Assert.Equal(450u,FragmentedMp4Muxer.Read32(sidx,44));
        Assert.Equal(4250u,FragmentedMp4Muxer.Read32(sidx,48));
        byte[] mvhd=FragmentedMp4Muxer.Boxes(boxes[1].Skip(8).ToArray())[0];
        Assert.Equal(10250u,FragmentedMp4Muxer.Read32(mvhd,24));
    }
    [Fact] public void RejectsUnrepresentableReferenceSize()
    {
        byte[] init=Box("moov",Box("mvhd",Header()));
        Assert.Throws<ArgumentException>(()=>FragmentedMp4Muxer.AddSeekIndex(init,new long[]{0x80000000},new double[]{6}));
    }
    [Fact] public void IndexSupports588LongVodGroupsAndLargeVirtualOffsets()
    {
        byte[] init=Box("ftyp",new byte[8]).Concat(Box("moov",Box("mvhd",Header()),Box("trak",Box("tkhd",new byte[40]),Box("mdia",Box("mdhd",Header()))))).ToArray();
        var result=FragmentedMp4Muxer.AddSeekIndex(init,Enumerable.Repeat(2*FragmentStreamLayout.UnknownSlotLength,588).ToArray(),Enumerable.Repeat(6.0,588).ToArray());
        var index=FragmentedMp4Muxer.Boxes(result).Last();
        Assert.Equal(588,index[30]*256+index[31]);
        Assert.Equal((uint)(2*FragmentStreamLayout.UnknownSlotLength),FragmentedMp4Muxer.Read32(index,32));
    }
}
