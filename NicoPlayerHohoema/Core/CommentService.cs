using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class VideoComment
    {
        public long Number { get; set; }
        public long PositionMilliseconds { get; set; }
        public string Body { get; set; }
        public string UserId { get; set; }
        public string[] Commands { get; set; }
        public bool IsOwner { get; set; }
    }
    public sealed class CommentService
    {
        readonly NiconicoApiClient api;
        public CommentService(NiconicoApiClient api){this.api=api;}
        public async Task<IReadOnlyList<VideoComment>> GetAsync(VideoInfo video,CancellationToken token=default(CancellationToken))
        {
            var data=video.Data.SelectToken("comment.nvComment") as JObject;
            if(data==null) return new List<VideoComment>();
            Uri server;
            if(!Uri.TryCreate((string)data["server"],UriKind.Absolute,out server)||server.Scheme!="https"||
                !(server.Host=="nicovideo.jp"||server.Host.EndsWith(".nicovideo.jp",StringComparison.OrdinalIgnoreCase)))
                throw new FormatException("Untrusted comment server.");
            var body=new JObject { ["threadKey"]=data["threadKey"], ["params"]=data["params"], ["additionals"]=new JObject() };
            var response=await api.SendAsync(HttpMethod.Post,server.AbsoluteUri.TrimEnd('/')+"/v1/threads",body,null,token).ConfigureAwait(false);
            return Parse(response);
        }
        public static IReadOnlyList<VideoComment> Parse(JObject response)
        {
            var result=new List<VideoComment>();
            var threads=response.SelectToken("data.threads") as JArray;
            if(threads==null)return result;
            foreach(var thread in threads)
            {
                var comments=thread["comments"] as JArray;if(comments==null)continue;
                foreach(var c in comments)
                {
                    var commands=c["commands"] as JArray;
                    result.Add(new VideoComment {Number=(long?)c["no"]??0,PositionMilliseconds=Math.Max(0,(long?)c["vposMs"]??0),
                        Body=(string)c["body"]??"",UserId=(string)c["userId"],IsOwner=(string)thread["fork"]=="owner",Commands=commands==null?new string[0]:commands.Select(x=>(string)x).ToArray()});
                }
            }
            return result.OrderBy(c=>c.PositionMilliseconds).ToList();
        }
    }
}
