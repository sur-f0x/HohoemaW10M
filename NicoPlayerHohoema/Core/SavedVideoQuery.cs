using System;
using System.Collections.Generic;
using System.Linq;
namespace NiconicoDiagnostics.Core
{
    public enum SavedVideoSort { Newest, Oldest, Title }
    public static class SavedVideoQuery
    {
        public static IReadOnlyList<SavedVideo> Apply(IEnumerable<SavedVideo> source,string text,SavedVideoSort order)
        {
            if(!Enum.IsDefined(typeof(SavedVideoSort),order))throw new ArgumentException("Invalid sort order.");
            string query=(text??"").Trim();
            var filtered=source.Where(v=>v!=null&&(query.Length==0||(v.Title??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||(v.Id??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0));
            IOrderedEnumerable<SavedVideo> sorted;
            if(order==SavedVideoSort.Title)sorted=filtered.OrderBy(v=>v.Title??v.Id,StringComparer.CurrentCultureIgnoreCase);
            else if(order==SavedVideoSort.Oldest)sorted=filtered.OrderBy(v=>v.AddedAt);
            else sorted=filtered.OrderByDescending(v=>v.AddedAt);
            return sorted.ThenBy(v=>v.Id,StringComparer.Ordinal).ToList();
        }
    }
}
