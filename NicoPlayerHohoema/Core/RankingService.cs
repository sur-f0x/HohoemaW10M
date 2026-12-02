using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace NiconicoDiagnostics.Core
{
    public sealed class RankingGenre { public string Key { get; set; } public string Label { get; set; } }
    public sealed class RankingService
    {
        readonly NiconicoApiClient api;
        public RankingService(NiconicoApiClient api) { this.api = api; }
        // NiconicoToolkit RankingGenreConstants (develop, 2026-11-27).
        static readonly string[] Keys = { "e9uj2uks", "4eet3ca4", "zc49b03a", "dshv5do5", "wnm2mhv0", "8kjl94d9", "wq76qdin", "1ya6bnqd", "6yuf530c", "6r5jr8nd", "v6wdx6p5", "lq8d5918", "k1libcse", "24aa8fkw", "3d8zlls9", "n46kcz9u", "lzicx0y6", "p1acxuoz", "6mkdo4xd", "oxzi6bje", "4w3p65pf", "ne72lua2", "ramuboyn" };
        static readonly string[] Labels = { "総合", "ゲーム", "アニメ", "ボカロ", "音声合成実況・解説・劇場", "エンタメ", "音楽", "歌ってみた", "踊ってみた", "演奏してみた", "解説・講座", "料理", "旅行・アウトドア", "自然", "乗り物", "技術・工作", "社会・政治・時事", "MMD", "VTuber", "ラジオ", "スポーツ", "動物", "その他" };
        static readonly Dictionary<string, string> Legacy = new Dictionary<string, string> {
            {"all","e9uj2uks"},{"game","4eet3ca4"},{"anime","zc49b03a"},{"music_sound","wq76qdin"},{"music","wq76qdin"},
            {"entertainment","8kjl94d9"},{"dance","6yuf530c"},{"animal","ne72lua2"},{"nature","24aa8fkw"},{"cooking","lq8d5918"},
            {"traveling_outdoor","k1libcse"},{"vehicle","3d8zlls9"},{"sports","4w3p65pf"},{"society_politics_news","lzicx0y6"},
            {"technology_craft","n46kcz9u"},{"commentary_lecture","v6wdx6p5"},{"radio","oxzi6bje"},{"other","ramuboyn"},{"mmd","p1acxuoz"},{"vtuber","6mkdo4xd"}
        };
        public static string NormalizeGenre(string key) { string id; return key != null && Legacy.TryGetValue(key, out id) ? id : key; }
        public Task<IReadOnlyList<RankingGenre>> GetGenresAsync(CancellationToken token = default(CancellationToken))
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<RankingGenre>>(Keys.Select((key, i) => new RankingGenre { Key = key, Label = Labels[i] }).ToArray());
        }
        public async Task<VideoSearchPage> GetAsync(string genre, string term = "24h", int page = 1, CancellationToken token = default(CancellationToken))
        {
            genre = NormalizeGenre(genre);
            if (!Keys.Contains(genre)) throw new ArgumentException("Invalid ranking genre.");
            if (!new[] { "hour", "24h", "week", "month", "total" }.Contains(term)) throw new ArgumentException("Invalid ranking term.");
            if (page < 1 || page > 10) throw new ArgumentOutOfRangeException(nameof(page));
            var json = await api.SendAsync(HttpMethod.Get, "https://www.nicovideo.jp/ranking/genre/" + genre + "?tag=all&term=" + term + "&page=" + page + "&responseType=json", null, null, token).ConfigureAwait(false);
            var response = json.SelectToken("data.response") as JObject;
            var data = response?["$getTeibanRanking"]?["data"] as JObject;
            if (data == null) throw new FormatException("Missing current ranking results.");
            var result = SearchService.Parse(new JObject { ["data"] = data });
            result.HasNext = page < 10 && ((bool?)data["hasNext"] ?? false);
            result.TotalCount = (long?)response.SelectToken("page.pagination.totalCount") ?? result.Items.Count;
            return result;
        }
    }
}
