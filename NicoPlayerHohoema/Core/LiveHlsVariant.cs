using System;
using System.Collections.Generic;
using System.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class LiveHlsVariant
    {
        public Uri Video,Audio;
        public static LiveHlsVariant Select(string text,Uri uri)
        {
            var audio=new Dictionary<string,Uri>();var variants=new List<Tuple<Uri,int,long,string>>();Dictionary<string,string> pending=null;
            foreach(var raw in text.Split('\n')){
                string line=raw.Trim();
                if(line.StartsWith("#EXT-X-MEDIA:")){
                    var a=HlsMediaPlaylist.Attributes(line);string type,group,value;
                    if(a.TryGetValue("TYPE",out type)&&type=="AUDIO"&&a.TryGetValue("GROUP-ID",out group)&&a.TryGetValue("URI",out value)&&(!audio.ContainsKey(group)||(a.ContainsKey("DEFAULT")&&a["DEFAULT"]=="YES")))audio[group]=new Uri(uri,value);
                }else if(line.StartsWith("#EXT-X-STREAM-INF:"))pending=HlsMediaPlaylist.Attributes(line);
                else if(pending!=null&&line.Length>0&&line[0]!='#'){
                    string codecs,resolution,bandwidth,group;int height=0;long rate=0;
                    pending.TryGetValue("CODECS",out codecs);pending.TryGetValue("RESOLUTION",out resolution);pending.TryGetValue("BANDWIDTH",out bandwidth);pending.TryGetValue("AUDIO",out group);
                    if(resolution!=null)int.TryParse(resolution.Split('x').Last(),out height);long.TryParse(bandwidth,out rate);
                    if(codecs==null||codecs.IndexOf("avc1",StringComparison.OrdinalIgnoreCase)>=0||codecs.IndexOf("avc3",StringComparison.OrdinalIgnoreCase)>=0)variants.Add(Tuple.Create(new Uri(uri,line),height,rate,group));
                    pending=null;
                }
            }
            if(variants.Count==0){if(text.Contains("#EXT-X-STREAM-INF"))throw new NotSupportedException("No AVC live variant available.");return new LiveHlsVariant{Video=uri,Audio=uri};}
            var selected=variants.Where(x=>x.Item2<=720&&x.Item3<=3000000).OrderByDescending(x=>x.Item2).ThenByDescending(x=>x.Item3).FirstOrDefault()??variants.OrderBy(x=>x.Item3).First();
            Uri audioUri=null;if(selected.Item4!=null)audio.TryGetValue(selected.Item4,out audioUri);
            return new LiveHlsVariant{Video=selected.Item1,Audio=audioUri??selected.Item1};
        }
    }
}
