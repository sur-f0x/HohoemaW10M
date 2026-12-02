using System;
using System.IO;
using System.Linq;
using NiconicoDiagnostics.Core;
using Xunit;
public class FragmentedMp4Tests
{
    static byte[] Box(string type,params byte[][] children)
    {
        byte[] payload=children.SelectMany(x=>x).ToArray();int n=payload.Length+8;
        return new[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n}.Concat(System.Text.Encoding.ASCII.GetBytes(type)).Concat(payload).ToArray();
    }
    [Fact] public void RemapsFragmentTrackAndSequenceWithoutChangingSampleBytesOrOffsets()
    {
        byte[] tfhd=new byte[8];tfhd[1]=2;tfhd[7]=7;
        byte[] source=Box("moof",Box("mfhd",new byte[8]),Box("traf",Box("tfhd",tfhd))).Concat(Box("mdat",new byte[]{1,2,3,4})).ToArray();
        byte[] output=FragmentedMp4Muxer.Fragment(source,2,41);
        Assert.Equal(source.Length,output.Length);
        Assert.Equal(41u,FragmentedMp4Muxer.Read32(output,20));
        Assert.Equal(2u,FragmentedMp4Muxer.Read32(output,44));
        Assert.Equal(new byte[]{1,2,3,4},output.Skip(output.Length-4));
    }
    [Fact] public void RejectsAbsoluteOffsetsInsteadOfEmittingCorruptMp4()
    {
        var header=new byte[16];header[3]=1;
        byte[] source=Box("moof",Box("traf",Box("tfhd",header))).Concat(Box("mdat",new byte[0])).ToArray();
        Assert.Throws<NotSupportedException>(()=>FragmentedMp4Muxer.Fragment(source,1,1));
    }
    [Fact] public void RejectsTruncatedBox()
    { Assert.Throws<NotSupportedException>(()=>FragmentedMp4Muxer.Boxes(new byte[]{0,0,0,20,109,100,97,116})); }
}
