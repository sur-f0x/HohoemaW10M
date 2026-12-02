using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
namespace NiconicoDiagnostics.Core
{
    public sealed class SearchHistoryCollection
    {
        readonly List<string> items = new List<string>();
        public IReadOnlyList<string> Items => items.AsReadOnly();
        public static SearchHistoryCollection Parse(string json)
        {
            var history = new SearchHistoryCollection();
            try
            {
                var saved = string.IsNullOrEmpty(json) ? new List<string>() : JsonConvert.DeserializeObject<List<string>>(json);
                foreach (var text in saved ?? new List<string>())
                {
                    string value = text?.Trim();
                    if (!string.IsNullOrEmpty(value) && !history.items.Contains(value)) history.items.Add(value);
                }
                history.Trim();
            }
            catch (JsonException) { history.items.Clear(); }
            return history;
        }
        public void Add(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return;
            query = query.Trim();
            items.Remove(query);
            items.Insert(0, query);
            Trim();
        }
        void Trim()
        {
            // Stay below LocalSettings' per-value storage limit, including UTF-16.
            while (items.Count > 20 || (items.Count > 0 && ToJson().Length > 3000))
                items.RemoveAt(items.Count - 1);
        }
        public void Remove(string query) { items.Remove(query); }
        public void Clear() { items.Clear(); }
        public string ToJson() => JsonConvert.SerializeObject(items);
    }
}
