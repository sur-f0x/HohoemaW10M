using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
namespace NiconicoDiagnostics.Core
{
    public sealed class PlaybackPosition
    {
        public string Id {get;set;}public double Seconds {get;set;}public DateTimeOffset UpdatedAt {get;set;}
    }
    public sealed class PlaybackPositions
    {
        readonly List<PlaybackPosition> items=new List<PlaybackPosition>();
        public static double ResumeTarget(double seconds,double duration)
        {
            if(double.IsNaN(seconds)||double.IsInfinity(seconds)||double.IsNaN(duration)||double.IsInfinity(duration)||seconds<5||duration<=10||seconds>=duration-10)return 0;
            return seconds;
        }
        public static PlaybackPositions Parse(string json)
        {
            var result=new PlaybackPositions();var entries=string.IsNullOrEmpty(json)?new List<PlaybackPosition>():JsonConvert.DeserializeObject<List<PlaybackPosition>>(json)??new List<PlaybackPosition>();
            foreach(var item in entries.Where(x=>x!=null).OrderByDescending(x=>x.UpdatedAt))
                if(item.Id!=null&&System.Text.RegularExpressions.Regex.IsMatch(item.Id,@"\A(?:sm|so|nm)[0-9]+\z")&&!result.items.Any(x=>x.Id==item.Id)&&item.Seconds>=5&&!double.IsInfinity(item.Seconds)&&result.items.Count<100)result.items.Add(item);
            return result;
        }
        public double Get(string id)=>items.FirstOrDefault(x=>x.Id==id)?.Seconds??0;
        public void Record(string id,double seconds,double duration,DateTimeOffset now)
        {
            if(id==null||!System.Text.RegularExpressions.Regex.IsMatch(id,@"\A(?:sm|so|nm)[0-9]+\z"))throw new ArgumentException("Invalid video ID.");
            items.RemoveAll(x=>x.Id==id);double target=ResumeTarget(seconds,duration);
            if(target>0)items.Insert(0,new PlaybackPosition{Id=id,Seconds=target,UpdatedAt=now});
            if(items.Count>100)items.RemoveRange(100,items.Count-100);
        }
        public string ToJson()=>JsonConvert.SerializeObject(items);
    }
}
