using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace NiconicoDiagnostics.Core
{
    // ISO BMFF fragmented MP4 remux: compressed samples are copied without decoding.
    public static class FragmentedMp4Muxer
    {
        public static uint Read32(byte[] b, int p) => ((uint)b[p] << 24) | ((uint)b[p+1] << 16) | ((uint)b[p+2] << 8) | b[p+3];
        static void Put32(byte[] b, int p, uint v) { for(int i=3;i>=0;i--) { b[p+i]=(byte)v; v >>= 8; } }
        public static List<byte[]> Boxes(byte[] data)
        {
            var list = new List<byte[]>(); int p=0;
            while(p<data.Length)
            {
                if(data.Length-p<8) throw new FormatException("Truncated MP4 box.");
                uint size=Read32(data,p);
                if(size<8 || size>int.MaxValue || size>data.Length-p) throw new NotSupportedException("Unsupported MP4 box size.");
                var box=new byte[(int)size]; Buffer.BlockCopy(data,p,box,0,box.Length); list.Add(box); p+=box.Length;
            }
            return list;
        }
        public static string Type(byte[] box) => System.Text.Encoding.ASCII.GetString(box,4,4);
        static List<byte[]> Children(byte[] box) { var b=new byte[box.Length-8]; Buffer.BlockCopy(box,8,b,0,b.Length); return Boxes(b); }
        static byte[] Box(string type,IEnumerable<byte[]> children)
        {
            using(var ms=new MemoryStream()) { ms.Write(new byte[4],0,4); var tag=System.Text.Encoding.ASCII.GetBytes(type); ms.Write(tag,0,4); foreach(var c in children) ms.Write(c,0,c.Length); var b=ms.ToArray(); Put32(b,0,(uint)b.Length); return b; }
        }
        static byte[] RemapTrack(byte[] track,uint id)
        {
            var parts=Children(track); var header=parts.Single(x=>Type(x)=="tkhd");
            Put32(header,header[8]==1?28:20,id); return Box("trak",parts);
        }
        public static byte[] Initialization(byte[] video,byte[] audio)
        {
            var vb=Boxes(video); var ab=Boxes(audio);
            var vc=Children(vb.Single(x=>Type(x)=="moov")); var ac=Children(ab.Single(x=>Type(x)=="moov"));
            var vt=vc.Single(x=>Type(x)=="trak"); var at=ac.Single(x=>Type(x)=="trak");
            var trex=new List<byte[]>();
            foreach(var pair in new[]{Tuple.Create(vc,1u),Tuple.Create(ac,2u)})
            {
                var ext=pair.Item1.Single(x=>Type(x)=="mvex");
                var entry=Children(ext).Single(x=>Type(x)=="trex"); Put32(entry,12,pair.Item2); trex.Add(entry);
            }
            var result=vc.Where(x=>Type(x)!="trak" && Type(x)!="mvex").ToList();
            var mvhd=result.Single(x=>Type(x)=="mvhd"); Put32(mvhd,mvhd.Length-4,3);
            result.Add(RemapTrack(vt,1)); result.Add(RemapTrack(at,2)); result.Add(Box("mvex",trex));
            return Join(vb.First(x=>Type(x)=="ftyp"),Box("moov",result));
        }
        public static byte[] AddSeekIndex(byte[] initialization,long[] groupSizes,double[] groupSeconds)
        {
            if(groupSizes.Length!=groupSeconds.Length||groupSizes.Length==0||groupSizes.Length>ushort.MaxValue)throw new ArgumentException("Invalid seek index.");
            var top=Boxes(initialization);var moov=top.Single(x=>Type(x)=="moov");var children=Children(moov);
            var mvhd=children.Single(x=>Type(x)=="mvhd");int scaleOffset=mvhd[8]==1?28:20;
            uint scale=Read32(mvhd,scaleOffset);double duration=groupSeconds.Sum();
            Action<byte[],int,double> setDuration=(box,offset,seconds)=>
            {
                ulong ticks=checked((ulong)Math.Round(seconds));
                if(box[8]==1){Put32(box,offset,(uint)(ticks>>32));Put32(box,offset+4,(uint)ticks);}
                else {if(ticks>uint.MaxValue)throw new NotSupportedException("Duration overflow.");Put32(box,offset,(uint)ticks);}
            };
            setDuration(mvhd,scaleOffset+4,duration*scale);
            for(int i=0;i<children.Count;i++) if(Type(children[i])=="trak")
            {
                var track=Children(children[i]);var tkhd=track.Single(x=>Type(x)=="tkhd");setDuration(tkhd,tkhd[8]==1?36:28,duration*scale);
                for(int j=0;j<track.Count;j++)if(Type(track[j])=="mdia")
                {
                    var media=Children(track[j]);var mdhd=media.Single(x=>Type(x)=="mdhd");int off=mdhd[8]==1?28:20;
                    setDuration(mdhd,off+4,duration*Read32(mdhd,off));track[j]=Box("mdia",media);
                }
                children[i]=Box("trak",track);
            }
            top[top.IndexOf(moov)]=Box("moov",children);
            var payload=new byte[24+12*groupSizes.Length];
            Put32(payload,4,1);Put32(payload,8,1000); // video track, millisecond timescale; first_offset=0
            payload[22]=(byte)(groupSizes.Length>>8);payload[23]=(byte)groupSizes.Length;
            double elapsed=0;uint previous=0;
            for(int i=0;i<groupSizes.Length;i++)
            {
                if(groupSizes[i]<=0||groupSizes[i]>0x7fffffff||groupSeconds[i]<=0)throw new ArgumentException("Invalid seek reference.");
                int off=24+i*12;Put32(payload,off,(uint)groupSizes[i]);
                elapsed+=groupSeconds[i]*1000;uint end=checked((uint)Math.Round(elapsed));Put32(payload,off+4,end-previous);previous=end;
                Put32(payload,off+8,0x90000000); // independent HLS segment, SAP type 1
            }
            top.Add(Box("sidx",new[]{payload}));return Join(top.ToArray());
        }        static byte[] Join(params byte[][] bytes) { using(var ms=new MemoryStream()) {foreach(var b in bytes) ms.Write(b,0,b.Length);return ms.ToArray();} }
        public static byte[] Fragment(byte[] data,uint trackId,uint sequence,bool preserveSize = false)
        {
            // Keep each moof/mdat byte size unchanged so relative data offsets remain valid.
            var boxes=Boxes(data); var moof=boxes.Single(x=>Type(x)=="moof"); int p=8;
            while(p<moof.Length)
            {
                int size=(int)Read32(moof,p); string type=System.Text.Encoding.ASCII.GetString(moof,p+4,4);
                if(type=="mfhd") Put32(moof,p+12,sequence);
                if(type=="traf")
                {
                    int q=p+8;
                    while(q<p+size)
                    {
                        int n=(int)Read32(moof,q); if(n<8||q+n>p+size) throw new FormatException("Invalid fragment.");
                        string t=System.Text.Encoding.ASCII.GetString(moof,q+4,4);
                        if(t=="tfhd") { if((moof[q+11]&1)!=0) throw new NotSupportedException("Absolute fragment offsets are unsupported."); Put32(moof,q+12,trackId); }
                        q+=n;
                    }
                }
                if(size<8||p+size>moof.Length) throw new FormatException("Invalid movie fragment."); p+=size;
            }
            if (preserveSize)
            {
                foreach(var box in boxes)
                    if(Type(box)=="sidx" || Type(box)=="styp") Buffer.BlockCopy(System.Text.Encoding.ASCII.GetBytes("free"),0,box,4,4);
                return Join(boxes.ToArray());
            }
            // Drop per-track indexes; they describe original track offsets and sizes.
            return Join(boxes.Where(x=>Type(x)!="sidx" && Type(x)!="styp").ToArray());
        }
    }
}



