using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
namespace NiconicoDiagnostics.Core
{
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class SavedVideo
    {
        [JsonProperty] public string Id {get;set;}
        [JsonProperty] public string Title {get;set;}
        [JsonProperty] public DateTimeOffset AddedAt {get;set;}
        public string AddedLabel=>AddedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm")+" に保存";
    }
    public sealed class SavedVideoCollection
    {
        readonly List<SavedVideo> items=new List<SavedVideo>();
        public IReadOnlyList<SavedVideo> Items=>items;
        static bool Valid(string id)=>id!=null&&System.Text.RegularExpressions.Regex.IsMatch(id,@"\A(?:sm|so|nm)[0-9]+\z");
        public static SavedVideoCollection Parse(string json)
        {
            var result=new SavedVideoCollection();
            var input=string.IsNullOrEmpty(json)?new List<SavedVideo>():JsonConvert.DeserializeObject<List<SavedVideo>>(json)??new List<SavedVideo>();
            var ids=new HashSet<string>();
            foreach(var item in input)
                if(item!=null&&Valid(item.Id)&&ids.Add(item.Id)&&result.items.Count<200)
                {item.Title=string.IsNullOrEmpty(item.Title)?item.Id:item.Title;result.items.Add(item);}
            return result;
        }
        public bool Contains(string id)=>items.Any(x=>x.Id==id);
        public void Add(string id,string title,DateTimeOffset addedAt)
        {
            if(!Valid(id))throw new ArgumentException("Invalid video ID.");
            var existing=items.FirstOrDefault(x=>x.Id==id);
            if(existing!=null){existing.Title=title??id;return;}
            if(items.Count>=200)throw new InvalidOperationException("Saved video limit reached.");
            items.Insert(0,new SavedVideo{Id=id,Title=title??id,AddedAt=addedAt});
        }
        public void Remove(string id)=>items.RemoveAll(x=>x.Id==id);
        public string ToJson()=>JsonConvert.SerializeObject(items);
    }
}
