using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace NiconicoDiagnostics.Core
{
    // fMP4 to compressed samples for MediaStreamSource. No decoder/transcoder:
    // AVC length prefixes become Annex B; AAC-LC receives an ADTS header.
    public sealed class EncodedLiveTrack
    {
        public uint Id,TimeScale,DefaultDuration,DefaultSize,DefaultFlags;
        public bool Video;
        public uint Width,Height,Rate,Channels;
        public int NalLength,FrequencyIndex;
        public byte[] ParameterSets;
    }
    public sealed class EncodedLiveSample
    {
        public byte[] Data;
        public TimeSpan DecodeTime,PresentationTime,Duration;
        public bool KeyFrame;
    }
    public static class FragmentedSampleReader
    {
        sealed class Box { public int Start,End;public string Type;public int Body=>Start+8; }
        static uint U32(byte[] data,int p,int end){if(p<0||p>end-4)throw new FormatException("Truncated live MP4 field.");return FragmentedMp4Muxer.Read32(data,p);}
        static uint U16(byte[] data,int p,int end){if(p<0||p>end-2)throw new FormatException("Truncated live MP4 field.");return (uint)(data[p]<<8|data[p+1]);}
        static ulong U64(byte[] data,int p,int end)=>((ulong)U32(data,p,end)<<32)|U32(data,p+4,end);
        static List<Box> Boxes(byte[] data,int start,int end)
        {
            var list=new List<Box>();
            while(start<end){uint size=U32(data,start,end);if(size<8||size>end-start)throw new FormatException("Invalid live MP4 box.");list.Add(new Box{Start=start,End=start+(int)size,Type=System.Text.Encoding.ASCII.GetString(data,start+4,4)});start+=(int)size;}
            return list;
        }
        static Box Find(IEnumerable<Box> boxes,string name){var value=boxes.FirstOrDefault(x=>x.Type==name);if(value==null)throw new FormatException("Missing live MP4 "+name+".");return value;}
        static List<Box> Children(byte[] b,Box box)=>Boxes(b,box.Body,box.End);
        public static List<EncodedLiveTrack> Tracks(byte[] init)
        {
            var moov=Find(Boxes(init,0,init.Length),"moov");var children=Children(init,moov);var result=new List<EncodedLiveTrack>();
            foreach(var trak in children.Where(x=>x.Type=="trak")){
                var tc=Children(init,trak);var tkhd=Find(tc,"tkhd");var mdia=Find(tc,"mdia");var mc=Children(init,mdia);var mdhd=Find(mc,"mdhd");var hdlr=Find(mc,"hdlr");
                string handler=System.Text.Encoding.ASCII.GetString(init,hdlr.Start+16,4);if(handler!="vide"&&handler!="soun")continue;
                var track=new EncodedLiveTrack{Id=U32(init,tkhd.Start+(init[tkhd.Body]==1?28:20),tkhd.End),TimeScale=U32(init,mdhd.Start+(init[mdhd.Body]==1?28:20),mdhd.End),Video=handler=="vide"};
                if(track.TimeScale==0)throw new FormatException("Invalid live MP4 time scale.");
                var minf=Find(mc,"minf");var stbl=Find(Children(init,minf),"stbl");var stsd=Find(Children(init,stbl),"stsd");var entries=Boxes(init,stsd.Start+16,stsd.End);
                if(entries.Count!=1)throw new NotSupportedException("Multiple live sample descriptions unsupported.");var entry=entries[0];
                if(track.Video){
                    if(entry.Type!="avc1"&&entry.Type!="avc3")throw new NotSupportedException("Live AVC required.");
                    track.Width=U16(init,entry.Start+32,entry.End);track.Height=U16(init,entry.Start+34,entry.End);
                    var config=Find(Boxes(init,entry.Start+86,entry.End),"avcC");
                    if(config.End-config.Body<7)throw new FormatException("Invalid AVC configuration.");
                    track.NalLength=(init[config.Body+4]&3)+1;int p=config.Body+6,count=init[config.Body+5]&31;
                    using(var sets=new MemoryStream()){
                        for(int group=0;group<2;group++){
                            if(group==1){if(p>=config.End)throw new FormatException("Missing PPS.");count=init[p++];}
                            for(int i=0;i<count;i++){int length=(int)U16(init,p,config.End);p+=2;if(length<1||p>config.End-length)throw new FormatException("Invalid AVC parameter set.");sets.Write(new byte[]{0,0,0,1},0,4);sets.Write(init,p,length);p+=length;}
                        }
                        track.ParameterSets=sets.ToArray();
                    }
                }else{
                    if(entry.Type!="mp4a")throw new NotSupportedException("Live AAC required.");
                    track.Channels=U16(init,entry.Start+24,entry.End);track.Rate=U32(init,entry.Start+32,entry.End)>>16;
                    var esds=Find(Boxes(init,entry.Start+36,entry.End),"esds");var config=AudioConfig(init,esds.Start+12,esds.End);
                    if(config==null||config.Length<2||(config[0]>>3)!=2)throw new NotSupportedException("Live AAC-LC required.");
                    int index=((config[0]&7)<<1)|(config[1]>>7);int channels=(config[1]>>3)&15;
                    uint[] rates={96000,88200,64000,48000,44100,32000,24000,22050,16000,12000,11025,8000,7350};
                    if(index>=rates.Length||channels<1||channels>7)throw new NotSupportedException("Unsupported live AAC configuration.");
                    track.FrequencyIndex=index;track.Rate=rates[index];track.Channels=(uint)channels;
                }
                result.Add(track);
            }
            var mvex=children.FirstOrDefault(x=>x.Type=="mvex");
            if(mvex!=null)foreach(var trex in Children(init,mvex).Where(x=>x.Type=="trex")){
                uint id=U32(init,trex.Start+12,trex.End);var track=result.FirstOrDefault(x=>x.Id==id);if(track==null)continue;
                track.DefaultDuration=U32(init,trex.Start+20,trex.End);track.DefaultSize=U32(init,trex.Start+24,trex.End);track.DefaultFlags=U32(init,trex.Start+28,trex.End);
            }
            return result;
        }
        static byte[] AudioConfig(byte[] data,int p,int end,int depth=0)
        {
            if(depth>4)throw new FormatException("Invalid AAC descriptors.");
            while(p<end){int tag=data[p++],length=0,n=0;byte b;
                do{if(p>=end||n++>=4)throw new FormatException("Invalid AAC descriptor length.");b=data[p++];length=checked((length<<7)|(b&127));}while((b&128)!=0);
                if(length>end-p)throw new FormatException("Truncated AAC descriptor.");int next=p+length;
                if(tag==5){var config=new byte[length];Buffer.BlockCopy(data,p,config,0,length);return config;}
                if(tag==3){if(p+3>next)throw new FormatException("Invalid ES descriptor.");int flags=data[p+2];p+=3;if((flags&128)!=0)p+=2;if((flags&64)!=0){if(p>=next)throw new FormatException();p+=1+data[p];}if((flags&32)!=0)p+=2;var config=AudioConfig(data,p,next,depth+1);if(config!=null)return config;}
                if(tag==4){var config=AudioConfig(data,p+13,next,depth+1);if(config!=null)return config;}
                p=next;
            }
            return null;
        }
        public static List<EncodedLiveSample> Samples(byte[] fragment,EncodedLiveTrack track)
        {
            var top=Boxes(fragment,0,fragment.Length);var result=new List<EncodedLiveSample>();
            foreach(var moof in top.Where(x=>x.Type=="moof")){
                var mdat=top.FirstOrDefault(x=>x.Type=="mdat"&&x.Start>=moof.End);if(mdat==null)throw new FormatException("Missing live media data.");
                foreach(var traf in Children(fragment,moof).Where(x=>x.Type=="traf")){
                    var children=Children(fragment,traf);var tfhd=Find(children,"tfhd");if(U32(fragment,tfhd.Start+12,tfhd.End)!=track.Id)continue;
                    uint flags=U32(fragment,tfhd.Start+8,tfhd.End)&0xffffff;int pos=tfhd.Start+16;long baseOffset=moof.Start;
                    if((flags&1)!=0){baseOffset=checked((long)U64(fragment,pos,tfhd.End));pos+=8;}
                    if((flags&2)!=0)pos+=4;
                    uint duration=track.DefaultDuration,size=track.DefaultSize,sampleFlags=track.DefaultFlags;
                    if((flags&8)!=0){duration=U32(fragment,pos,tfhd.End);pos+=4;}
                    if((flags&16)!=0){size=U32(fragment,pos,tfhd.End);pos+=4;}
                    if((flags&32)!=0){sampleFlags=U32(fragment,pos,tfhd.End);pos+=4;}
                    var tfdt=Find(children,"tfdt");long decode=checked((long)(fragment[tfdt.Body]==1?U64(fragment,tfdt.Start+12,tfdt.End):U32(fragment,tfdt.Start+12,tfdt.End)));
                    long offset=mdat.Body;
                    foreach(var trun in children.Where(x=>x.Type=="trun")){
                        uint bits=U32(fragment,trun.Start+8,trun.End)&0xffffff,count=U32(fragment,trun.Start+12,trun.End);pos=trun.Start+16;
                        if(count>8192||result.Count+count>8192)throw new NotSupportedException("Too many live samples.");
                        if((bits&1)!=0){offset=checked(baseOffset+(int)U32(fragment,pos,trun.End));pos+=4;}
                        uint firstFlags=sampleFlags;if((bits&4)!=0){firstFlags=U32(fragment,pos,trun.End);pos+=4;}
                        for(uint i=0;i<count;i++){
                            uint d=duration,s=size,f=i==0?firstFlags:sampleFlags;long cto=0;
                            if((bits&256)!=0){d=U32(fragment,pos,trun.End);pos+=4;}
                            if((bits&512)!=0){s=U32(fragment,pos,trun.End);pos+=4;}
                            if((bits&1024)!=0){f=U32(fragment,pos,trun.End);pos+=4;}
                            if((bits&2048)!=0){uint raw=U32(fragment,pos,trun.End);cto=fragment[trun.Body]==1?(long)(int)raw:raw;pos+=4;}
                            if(d==0||s==0||s>20*1024*1024||offset<mdat.Body||offset>mdat.End-s)throw new FormatException("Invalid live sample bounds.");
                            bool key=(f&0x10000)==0;
                            result.Add(new EncodedLiveSample{Data=Packet(fragment,(int)offset,(int)s,track,key),DecodeTime=Time(decode,track.TimeScale),PresentationTime=Time(checked(decode+cto),track.TimeScale),Duration=Time(d,track.TimeScale),KeyFrame=key});
                            offset+=s;decode=checked(decode+d);
                        }
                    }
                }
            }
            return result;
        }
        static TimeSpan Time(long value,uint scale)=>TimeSpan.FromTicks(checked((long)(value*(10000000.0/scale))));
        static byte[] Packet(byte[] data,int offset,int size,EncodedLiveTrack track,bool key)
        {
            if(!track.Video){
                int length=size+7;if(length>8191)throw new NotSupportedException("AAC frame too large.");
                var packet=new byte[length];packet[0]=255;packet[1]=241;packet[2]=(byte)(64u|((uint)track.FrequencyIndex<<2)|(track.Channels>>2));packet[3]=(byte)(((track.Channels&3)<<6)|(uint)(length>>11));packet[4]=(byte)(length>>3);packet[5]=(byte)(((length&7)<<5)|31);packet[6]=252;Buffer.BlockCopy(data,offset,packet,7,size);return packet;
            }
            using(var stream=new MemoryStream()){
                if(key&&track.ParameterSets!=null)stream.Write(track.ParameterSets,0,track.ParameterSets.Length);
                int end=offset+size;
                while(offset<end){if(track.NalLength<1||track.NalLength>4||offset>end-track.NalLength)throw new FormatException("Invalid AVC NAL prefix.");uint length=0;for(int i=0;i<track.NalLength;i++)length=(length<<8)|data[offset++];if(length==0||length>end-offset)throw new FormatException("Invalid AVC NAL length.");stream.Write(new byte[]{0,0,0,1},0,4);stream.Write(data,offset,(int)length);offset+=(int)length;}
                return stream.ToArray();
            }
        }
    }
}
